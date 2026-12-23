using System;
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
    internal enum SetupState { NotInstalled, Installed, OlderInstalled, NewerInstalled, NeedsRepair, OtherLocation }

    internal sealed class SetupException : Exception
    {
        internal readonly SetupCode Code;
        internal readonly string Detail;

        internal SetupException(SetupCode code, string detail = null, Exception inner = null)
            : base(detail ?? code.ToString(), inner)
        {
            Code = code;
            Detail = detail;
        }
    }

    internal sealed class SetupStatus
    {
        internal SetupState State;
        internal Version InstalledVersion;
        internal string RegisteredPath;
        internal bool HasOwnItems, HasIeMode;
    }

    internal sealed class SetupResult
    {
        internal object KeptIeMode;     // An IE mode value that this setup did not create.
        internal bool KeptFolder;       // The folder holds files that do not belong to CompatTab.
    }

    // Everything the installer reads from or writes to. Tests supply their own folders and registry hive.
    internal sealed class SetupTarget
    {
        internal const string PayloadName = "CompatTab.exe";

        internal RegistryKey Root;
        internal string Folder, WorkRoot, Publisher;
        internal byte[] SetupImage;
        internal Func<Stream> OpenPayload;

        internal static SetupTarget ForCurrentUser()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) throw new DirectoryNotFoundException("LocalApplicationData");
            string temp = Path.Combine(local, "Temp");
            Assembly self = Assembly.GetExecutingAssembly();
            return new SetupTarget
            {
                Root = Registry.CurrentUser,
                Folder = Path.Combine(local, @"Programs\CompatTab"),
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
        internal const string HostKey = @"Software\Google\Chrome\NativeMessagingHosts\" + ReleaseInfo.Host;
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
        internal readonly string AppPath, SetupPath, ManifestPath;

        internal Installer(SetupTarget target)
        {
            this.target = target;
            AppPath = Path.Combine(target.Folder, AppName);
            SetupPath = Path.Combine(target.Folder, SetupName);
            ManifestPath = Path.Combine(target.Folder, ReleaseInfo.Host + ".json");
        }

        internal string Folder { get { return target.Folder; } }
        internal static Version CurrentVersion { get { return ParseVersion(ReleaseInfo.Version); } }

        internal SetupStatus GetStatus()
        {
            object registered = Read(HostKey, "");
            string path = registered as string;
            bool isRegistered = registered != null && !registered.Equals("");
            bool here = isRegistered && string.Equals(path, ManifestPath, StringComparison.OrdinalIgnoreCase);
            bool listed = Read(AppsKey, "UninstallString") != null;
            bool app = File.Exists(AppPath), setup = File.Exists(SetupPath), manifest = File.Exists(ManifestPath);

            var status = new SetupStatus
            {
                RegisteredPath = path,
                InstalledVersion = app ? ReadInstalledVersion() : null,
                HasOwnItems = app || setup || manifest || listed,
                HasIeMode = Read(IeModeKey, AppName) != null
            };
            Version installed = status.InstalledVersion;
            if (installed != null && installed > CurrentVersion) status.State = SetupState.NewerInstalled;
            else if (isRegistered && !here && !IsMissing(path)) status.State = SetupState.OtherLocation;
            else if (here && app && setup && manifest && listed && installed != null)
                status.State = installed < CurrentVersion ? SetupState.OlderInstalled : SetupState.Installed;
            else status.State = isRegistered || status.HasOwnItems ? SetupState.NeedsRepair : SetupState.NotInstalled;
            return status;
        }

        internal SetupResult Install(bool useIe11)
        {
            return RunExclusively(() =>
            {
                byte[] app = ReadPayload();
                SetupStatus status = GetStatus();
                RequireNotNewer(status);
                if (status.State == SetupState.OtherLocation)
                    throw new SetupException(SetupCode.OtherLocation, status.RegisteredPath);
                RequireAppClosed();

                var result = new SetupResult();
                Apply(change =>
                {
                    change.CreateFolder(target.Folder);
                    change.WriteFile(AppPath, app);
                    change.WriteFile(SetupPath, target.SetupImage);
                    change.WriteFile(ManifestPath, CreateManifest());
                    SetIeMode(change, useIe11);
                    result.KeptIeMode = OwnsIeMode() ? null : Read(IeModeKey, AppName);
                    AddToWindowsApps(change, app.Length + target.SetupImage.Length);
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
                bool registeredElsewhere = status.State == SetupState.OtherLocation;
                if (registeredElsewhere && !status.HasOwnItems)
                    throw new SetupException(SetupCode.OtherLocation, status.RegisteredPath);
                RequireAppClosed();

                Apply(change =>
                {
                    // A registration that belongs to another folder keeps its IE mode as well.
                    if (!registeredElsewhere)
                    {
                        change.DeleteValue(HostKey, "");
                        SetIeMode(change, false);
                        change.DeleteKeyIfEmpty(HostKey);
                    }
                    foreach (string name in AppsValues) change.DeleteValue(AppsKey, name);
                    change.DeleteKeyIfEmpty(AppsKey);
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

        byte[] CreateManifest()
        {
            string json = new JavaScriptSerializer().Serialize(new
            {
                name = ReleaseInfo.Host,
                description = "CompatTab native host",
                path = AppPath,
                type = "stdio",
                allowed_origins = new[] { ReleaseInfo.Origin }
            });
            return new UTF8Encoding(false).GetBytes(json);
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

        void SetIeMode(SetupTransaction change, bool useIe11)
        {
            if (useIe11 && Read(IeModeKey, AppName) == null)
            {
                change.SetValue(HostKey, IeModeMark, 1, RegistryValueKind.DWord);
                change.SetValue(IeModeKey, AppName, Ie11, RegistryValueKind.DWord);
            }
            else if (!useIe11 || !OwnsIeMode())
            {
                if (OwnsIeMode()) change.DeleteValue(IeModeKey, AppName);
                change.DeleteValue(HostKey, IeModeMark);
            }
        }

        bool OwnsIeMode()
        {
            return Equals(Read(HostKey, IeModeMark), 1) && Equals(Read(IeModeKey, AppName), Ie11);
        }

        static void RequireNotNewer(SetupStatus status)
        {
            if (status.State == SetupState.NewerInstalled)
                throw new SetupException(SetupCode.NewerInstalled, status.InstalledVersion.ToString(3));
        }

        // Never closes CompatTab itself, because a page may hold unsaved work.
        void RequireAppClosed()
        {
            for (int attempt = 0; AppIsInUse(); attempt++)
            {
                // The host needs a moment to exit after its tab closes, and a virus scan can hold the file briefly.
                if (attempt == 5) throw new SetupException(SetupCode.AppRunning);
                Thread.Sleep(250);
            }
        }

        bool AppIsInUse()
        {
            if (!File.Exists(AppPath)) return false;
            foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(AppName)))
                using (process)
                {
                    try
                    {
                        if (string.Equals(process.MainModule.FileName, AppPath, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch (System.ComponentModel.Win32Exception) { }    // Another user's process.
                    catch (InvalidOperationException) { }               // It has just exited.
                }
            try
            {
                using (new FileStream(AppPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false;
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

        static SetupResult RunExclusively(Func<SetupResult> action)
        {
            Mutex mutex = null;
            bool owned = false;
            try
            {
                string user;
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) user = identity.User.Value;
                try
                {
                    mutex = new Mutex(false, @"Global\CompatTab.Setup." + user);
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
