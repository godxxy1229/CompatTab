using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace CompatTab
{
    internal enum SetupState { NotInstalled, Installed, OlderInstalled, NewerInstalled, NeedsRepair, OtherLocation, Unavailable }

    internal sealed class SetupException : Exception
    {
        internal readonly SetupCode Code;
        internal readonly string Detail;
        internal readonly bool FileConflict;

        internal SetupException(SetupCode code, string detail = null, Exception inner = null, bool fileConflict = false)
            : base(detail ?? code.ToString(), inner)
        {
            Code = code;
            Detail = detail;
            FileConflict = fileConflict;
        }
    }

    internal sealed class SetupStatus
    {
        internal SetupState State;
        internal Version InstalledVersion;
        internal string RegisteredPath;
        internal bool HasOwnItems, HasIeMode;
        internal bool DefaultIe11 { get { return State == SetupState.NotInstalled || HasIeMode; } }
    }

    internal sealed class SetupResult
    {
        internal object KeptIeMode;     // IE mode values that this setup did not create.
        internal bool KeptFolder;       // The folder holds files that do not belong to CompatTab.
    }

    // One native messaging host and the program it starts. Windows selects the IE mode by program file name,
    // so every IE profile has its own copy of CompatTab.exe and its own host.
    internal sealed class SetupHost
    {
        internal readonly string Name, Key, AppName, AppPath, ManifestPath;
        internal readonly int IeMode;

        internal SetupHost(string folder, string name, string appName, int ieMode)
        {
            Name = name;
            Key = Installer.HostsKey + name;
            AppName = appName;
            AppPath = Path.Combine(folder, appName);
            ManifestPath = Path.Combine(folder, name + ".json");
            IeMode = ieMode;
        }
    }

    // Everything the installer reads from or writes to. Tests supply their own folders, registry hive and lock.
    internal sealed class SetupTarget
    {
        internal const string PayloadName = "CompatTab.exe";

        internal RegistryKey Root;
        internal string Folder, WorkRoot, Publisher, LockName;
        internal byte[] SetupImage;
        internal Func<Stream> OpenPayload;

        internal static SetupTarget ForCurrentUser()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) throw new DirectoryNotFoundException("LocalApplicationData");
            string temp = Path.Combine(local, "Temp");
            Assembly self = Assembly.GetExecutingAssembly();
            string user;
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) user = identity.User.Value;
            return new SetupTarget
            {
                Root = Registry.CurrentUser,
                Folder = Path.Combine(local, @"Programs\CompatTab"),
                // Shared by all versions, so that two setups of one user never work at the same time.
                LockName = @"Global\CompatTab.Setup." + user,
                // Prefer the volume of the installation. A running setup can be renamed there but not copied away.
                WorkRoot = Directory.Exists(temp) ? temp : Path.GetTempPath(),
                // Read now because removal can move this file while the window stays open.
                SetupImage = File.ReadAllBytes(self.Location),
                // Set by AssemblyCompany. Windows omits the publisher when it is empty.
                Publisher = (FileVersionInfo.GetVersionInfo(self.Location).CompanyName ?? "").Trim(),
                OpenPayload = () => self.GetManifestResourceStream(PayloadName)
            };
        }
    }

    internal sealed class Installer
    {
        internal const string AppName = "CompatTab.exe", SetupName = "CompatTab-Setup.exe";
        internal const string HostsKey = @"Software\Google\Chrome\NativeMessagingHosts\";
        internal const string HostKey = HostsKey + ReleaseInfo.Host;
        internal const string IeModeKey = @"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION";
        internal const string AppsKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CompatTab";
        // Stored beside the host registration. Present only when this setup created the IE mode value.
        internal const string IeModeMark = "EmulationCreatedBySetup";
        internal const int Ie11 = 11001;

        static readonly string[] AppsValues =
        {
            "DisplayName", "DisplayVersion", "Publisher", "DisplayIcon", "InstallLocation", "UninstallString",
            "QuietUninstallString", "ModifyPath", "NoRepair", "EstimatedSize"
        };

        readonly SetupTarget target;
        readonly SetupHost main;                // The original host. Its IE mode follows the check box.
        internal readonly SetupHost[] Profiles; // One host for each IE mode. Its mode is always set.
        internal readonly string AppPath, SetupPath, ManifestPath;

        internal Installer(SetupTarget target)
        {
            this.target = target;
            main = new SetupHost(target.Folder, ReleaseInfo.Host, AppName, Ie11);
            Profiles = ModeProfiles.Modes.Select(mode => new SetupHost(target.Folder,
                ModeProfiles.HostName(mode), ModeProfiles.FileName(mode), ModeProfiles.Emulation(mode))).ToArray();
            AppPath = main.AppPath;
            SetupPath = Path.Combine(target.Folder, SetupName);
            ManifestPath = main.ManifestPath;
        }

        internal string Folder { get { return target.Folder; } }
        internal static Version CurrentVersion { get { return ParseVersion(ReleaseInfo.Version); } }
        IEnumerable<SetupHost> Hosts { get { return new[] { main }.Concat(Profiles); } }

        // Every file name that this setup writes.
        internal static IEnumerable<string> FileNames
        {
            get
            {
                return new[] { SetupName, AppName, ReleaseInfo.Host + ".json" }.Concat(
                    ModeProfiles.Modes.SelectMany(mode => new[] { ModeProfiles.FileName(mode), ModeProfiles.HostName(mode) + ".json" }));
            }
        }

        internal SetupStatus GetStatus()
        {
            SetupHost elsewhere = Hosts.FirstOrDefault(IsRegisteredElsewhere);
            bool listed = Read(AppsKey, "UninstallString") != null;
            bool app = File.Exists(AppPath), setup = File.Exists(SetupPath), manifest = File.Exists(ManifestPath);

            var status = new SetupStatus
            {
                RegisteredPath = Read((elsewhere ?? main).Key, "") as string,
                InstalledVersion = app ? ReadInstalledVersion() : null,
                HasOwnItems = app || setup || manifest || listed ||
                    Hosts.Any(IsRegisteredHere) || Profiles.Any(profile => FindOwnFiles(profile).Count > 0),
                HasIeMode = Read(IeModeKey, AppName) != null
            };
            Version installed = status.InstalledVersion;
            if (installed != null && installed > CurrentVersion) status.State = SetupState.NewerInstalled;
            else if (elsewhere != null) status.State = SetupState.OtherLocation;
            else if (IsRegisteredHere(main) && app && setup && manifest && listed && installed != null)
            {
                // Versions before 1.2.0 have no IE profiles. An update adds them.
                status.State = installed < CurrentVersion ? SetupState.OlderInstalled :
                    HasContent(ManifestPath, CreateManifest(main), false) && AreProfilesComplete()
                        ? SetupState.Installed : SetupState.NeedsRepair;
            }
            else status.State = Hosts.Any(IsRegistered) || status.HasOwnItems ? SetupState.NeedsRepair : SetupState.NotInstalled;
            return status;
        }

        // An untouched option follows the current installation, even if another setup
        // changed it after this window opened. Explicit choices and CLI flags take priority.
        internal SetupResult Install(bool? useIe11)
        {
            return RunExclusively(() =>
            {
                byte[] app = ReadPayload();
                SetupStatus status = GetStatus();
                RequireNotNewer(status);
                if (status.State == SetupState.OtherLocation)
                    throw new SetupException(SetupCode.OtherLocation, status.RegisteredPath);
                RequireNoForeignFiles();
                RequireAppClosed(Hosts.Select(host => host.AppPath));

                var result = new SetupResult();
                Apply(change =>
                {
                    change.CreateFolder(target.Folder);
                    // The profiles come first. A new default host then never runs without them.
                    foreach (SetupHost profile in Profiles)
                    {
                        // The manifest identifies the program as ours if Windows stops before registration.
                        change.WriteFile(profile.ManifestPath, CreateManifest(profile));
                        change.WriteFile(profile.AppPath, app);
                        SetIeMode(change, profile, true);
                        change.SetValue(profile.Key, "", profile.ManifestPath, RegistryValueKind.String);
                    }
                    change.WriteFile(AppPath, app);
                    change.WriteFile(SetupPath, target.SetupImage);
                    change.WriteFile(ManifestPath, CreateManifest(main));
                    SetIeMode(change, main, useIe11 ?? status.DefaultIe11);
                    result.KeptIeMode = FindKeptIeMode();
                    AddToWindowsApps(change, app.Length * (1 + Profiles.Length) + target.SetupImage.Length);
                    // Last, so Chrome only sees the host after everything else is in place.
                    change.SetValue(HostKey, "", ManifestPath, RegistryValueKind.String);
                });
                return result;
            });
        }

        internal SetupResult Uninstall()
        {
            return RunExclusively(() =>
            {
                var result = new SetupResult();
                SetupStatus status = GetStatus();
                if (status.State == SetupState.NotInstalled) return result;
                RequireNotNewer(status);
                if (status.State == SetupState.OtherLocation && !status.HasOwnItems)
                    throw new SetupException(SetupCode.OtherLocation, status.RegisteredPath);
                // Look before the first change, because the registration is part of the evidence.
                List<string> profileFiles = Profiles.SelectMany(FindOwnFiles).ToList();
                List<SetupHost> registrations = Hosts.Where(host => !IsRegisteredElsewhere(host)).ToList();
                RequireAppClosed(new[] { AppPath }.Concat(Profiles.Select(profile => profile.AppPath).Where(profileFiles.Contains)));

                Apply(change =>
                {
                    // A registration that belongs to another folder keeps its IE mode as well.
                    foreach (SetupHost host in registrations)
                    {
                        change.DeleteValue(host.Key, "");
                        SetIeMode(change, host, false);
                        change.DeleteKeyIfEmpty(host.Key);
                    }
                    foreach (string name in AppsValues) change.DeleteValue(AppsKey, name);
                    change.DeleteKeyIfEmpty(AppsKey);
                    foreach (string path in profileFiles) change.RemoveFile(path);
                    change.RemoveFile(ManifestPath);
                    change.RemoveFile(AppPath);
                    change.RemoveFile(SetupPath);
                });
                result.KeptFolder = !RemoveEmptyFolder();
                return result;
            });
        }

        byte[] ReadPayload()
        {
            using (Stream input = target.OpenPayload())
            {
                if (input == null) throw new SetupException(SetupCode.PackageDamaged);
                using (var copy = new MemoryStream())
                {
                    input.CopyTo(copy);
                    byte[] data = copy.ToArray();
                    if (data.Length < 512 || data[0] != 'M' || data[1] != 'Z')
                        throw new SetupException(SetupCode.PackageDamaged);
                    return data;
                }
            }
        }

        static byte[] CreateManifest(SetupHost host)
        {
            string json = new JavaScriptSerializer().Serialize(new
            {
                name = host.Name,
                description = "CompatTab native host",
                path = host.AppPath,
                type = "stdio",
                allowed_origins = new[] { ReleaseInfo.Origin }
            });
            return new UTF8Encoding(false).GetBytes(json);
        }

        bool IsRegistered(SetupHost host)
        {
            object value = Read(host.Key, "");
            return value != null && !value.Equals("");
        }

        bool IsRegisteredHere(SetupHost host)
        {
            return string.Equals(Read(host.Key, "") as string, host.ManifestPath, StringComparison.OrdinalIgnoreCase);
        }

        bool IsRegisteredElsewhere(SetupHost host)
        {
            return IsRegistered(host) && !IsRegisteredHere(host) && !IsMissing(Read(host.Key, "") as string);
        }

        // A profile must run the same program as the default host, or a page could behave differently in it.
        bool AreProfilesComplete()
        {
            byte[] app = null;
            try { app = File.ReadAllBytes(AppPath); }
            catch (IOException) { }                     // In use. The files exist, so do not ask for a repair.
            catch (UnauthorizedAccessException) { }
            return Profiles.All(profile => IsRegisteredHere(profile) && Read(IeModeKey, profile.AppName) != null &&
                File.Exists(profile.AppPath) && (app == null || HasContent(profile.AppPath, app, true)) &&
                HasContent(profile.ManifestPath, CreateManifest(profile), true));
        }

        // Lists the program before the manifest, so that an interrupted removal can still be recognized.
        // Any other file with the name of a profile belongs to someone else.
        List<string> FindOwnFiles(SetupHost profile)
        {
            var files = new List<string>();
            bool own = IsRegisteredHere(profile) || HasContent(profile.ManifestPath, CreateManifest(profile), false);
            if (File.Exists(profile.AppPath) && (own || IsPayload(profile.AppPath))) files.Add(profile.AppPath);
            if (File.Exists(profile.ManifestPath) && own) files.Add(profile.ManifestPath);
            return files;
        }

        bool IsPayload(string path)
        {
            try { return HasContent(path, ReadPayload(), false); }
            catch (SetupException) { return false; }
        }

        static bool HasContent(string path, byte[] data, bool whenUnreadable)
        {
            try { return SetupTransaction.HasContent(path, data); }
            catch (IOException) { return whenUnreadable; }
            catch (UnauthorizedAccessException) { return whenUnreadable; }
        }

        void RequireNoForeignFiles()
        {
            foreach (SetupHost profile in Profiles)
            {
                List<string> own = FindOwnFiles(profile);
                foreach (string path in new[] { profile.AppPath, profile.ManifestPath })
                    if (File.Exists(path) && !own.Contains(path))
                        throw new SetupException(SetupCode.Failed, path, fileConflict:true);
            }
        }

        void AddToWindowsApps(SetupTransaction change, int bytes)
        {
            string setup = "\"" + SetupPath + "\"";
            change.SetValue(AppsKey, "DisplayName", "CompatTab", RegistryValueKind.String);
            change.SetValue(AppsKey, "DisplayVersion", ReleaseInfo.Version, RegistryValueKind.String);
            if (string.IsNullOrEmpty(target.Publisher)) change.DeleteValue(AppsKey, "Publisher");
            else change.SetValue(AppsKey, "Publisher", target.Publisher, RegistryValueKind.String);
            change.SetValue(AppsKey, "DisplayIcon", AppPath, RegistryValueKind.String);
            change.SetValue(AppsKey, "InstallLocation", target.Folder, RegistryValueKind.String);
            change.SetValue(AppsKey, "UninstallString", setup + " --uninstall-ui", RegistryValueKind.String);
            change.SetValue(AppsKey, "QuietUninstallString", setup + " --uninstall", RegistryValueKind.String);
            change.SetValue(AppsKey, "ModifyPath", setup, RegistryValueKind.String);
            change.SetValue(AppsKey, "NoRepair", 1, RegistryValueKind.DWord);
            change.SetValue(AppsKey, "EstimatedSize", Math.Max(1, bytes / 1024), RegistryValueKind.DWord);
        }

        void SetIeMode(SetupTransaction change, SetupHost host, bool use)
        {
            if (use && Read(IeModeKey, host.AppName) == null)
            {
                change.SetValue(host.Key, IeModeMark, 1, RegistryValueKind.DWord);
                change.SetValue(IeModeKey, host.AppName, host.IeMode, RegistryValueKind.DWord);
            }
            else if (!use || !OwnsIeMode(host))
            {
                if (OwnsIeMode(host)) change.DeleteValue(IeModeKey, host.AppName);
                change.DeleteValue(host.Key, IeModeMark);
            }
        }

        bool OwnsIeMode(SetupHost host)
        {
            return Equals(Read(host.Key, IeModeMark), 1) && Equals(Read(IeModeKey, host.AppName), host.IeMode);
        }

        // The value of the default host, or a list with file names once a profile runs in a mode other than its own.
        object FindKeptIeMode()
        {
            object value = OwnsIeMode(main) ? null : Read(IeModeKey, AppName);
            List<SetupHost> changed = Profiles.Where(profile => !Equals(Read(IeModeKey, profile.AppName), profile.IeMode)).ToList();
            if (changed.Count == 0) return value;
            if (value != null) changed.Insert(0, main);
            return string.Join(", ", changed.Select(host => host.AppName + ": " + Read(IeModeKey, host.AppName)));
        }

        static void RequireNotNewer(SetupStatus status)
        {
            if (status.State == SetupState.NewerInstalled)
                throw new SetupException(SetupCode.NewerInstalled, status.InstalledVersion.ToString(3));
        }

        // Never closes CompatTab itself, because a page may hold unsaved work.
        static void RequireAppClosed(IEnumerable<string> paths)
        {
            List<string> apps = paths.ToList();
            for (int attempt = 0; apps.Any(IsInUse); attempt++)
            {
                // The host needs a moment to exit after its tab closes, and a virus scan can hold the file briefly.
                if (attempt == 5) throw new SetupException(SetupCode.AppRunning);
                Thread.Sleep(250);
            }
        }

        static bool IsInUse(string path)
        {
            if (!File.Exists(path)) return false;
            foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
                using (process)
                {
                    try
                    {
                        if (string.Equals(process.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch (System.ComponentModel.Win32Exception) { }    // Another user's process.
                    catch (InvalidOperationException) { }               // It has just exited.
                    catch (NullReferenceException) { }                  // It is starting or exiting. Windows lists no module then.
                }
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false;
            }
            catch (UnauthorizedAccessException) { return false; }       // Read-only file. It can still be replaced.
            catch (IOException error)
            {
                if (SetupTransaction.IsInUse(error)) return true;
                throw;
            }
        }

        Version ReadInstalledVersion()
        {
            Version version = ParseVersion(Read(AppsKey, "DisplayVersion") as string);
            if (version != null) return version;
            try { version = ParseVersion(FileVersionInfo.GetVersionInfo(AppPath).FileVersion); }
            catch (IOException) { }
            // The compiler writes 0.0.0.0 when a program has no version.
            return version == null || version == new Version(0, 0, 0, 0) ? null : version;
        }

        static Version ParseVersion(string value)
        {
            Version parsed;
            if (!Version.TryParse(value, out parsed)) return null;
            return new Version(parsed.Major, parsed.Minor, Math.Max(parsed.Build, 0), Math.Max(parsed.Revision, 0));
        }

        static bool IsMissing(string path)
        {
            // An unplugged drive also hides the file, so the drive itself must be available.
            // File.Exists can return false for an existing path beyond the legacy Win32 limit.
            if (String.IsNullOrWhiteSpace(path) || path.Length >= 260) return false;
            try { return path != null && !File.Exists(path) && Directory.Exists(Path.GetPathRoot(path)); }
            catch (ArgumentException) { return false; }
            catch (PathTooLongException) { return false; }
        }

        // Returns false when files that do not belong to CompatTab remain.
        bool RemoveEmptyFolder()
        {
            for (int attempt = 0; Directory.Exists(target.Folder) && attempt < 4; attempt++)
            {
                try
                {
                    if (Directory.EnumerateFileSystemEntries(target.Folder).Any()) return false;
                    Directory.Delete(target.Folder);
                }
                catch (IOException) { Thread.Sleep(100); }
                catch (UnauthorizedAccessException) { break; }
            }
            return true;
        }

        object Read(string path, string name) { return SetupTransaction.Read(target.Root, path, name); }

        void Apply(Action<SetupTransaction> change)
        {
            var transaction = new SetupTransaction(target.Root, target.WorkRoot);
            try { change(transaction); }
            catch (Exception error)
            {
                bool restored = transaction.Rollback();
                throw new SetupException(restored ? SetupCode.Failed : SetupCode.RollbackIncomplete, error.Message, error);
            }
            transaction.Commit();
        }

        SetupResult RunExclusively(Func<SetupResult> action)
        {
            Mutex mutex = null;
            bool owned = false;
            try
            {
                try
                {
                    mutex = new Mutex(false, target.LockName);
                    owned = mutex.WaitOne(0);
                }
                catch (AbandonedMutexException) { owned = true; }
                catch (UnauthorizedAccessException) { }     // Held by an elevated setup of the same user.
                if (!owned) throw new SetupException(SetupCode.SetupBusy);

                // A process keeps its current folder open, which would block removing it.
                Directory.SetCurrentDirectory(Environment.SystemDirectory);
                return action();
            }
            catch (SetupException) { throw; }
            catch (Exception error) { throw new SetupException(SetupCode.Failed, error.Message, error); }
            finally
            {
                if (owned) mutex.ReleaseMutex();
                if (mutex != null) mutex.Dispose();
            }
        }
    }
}
