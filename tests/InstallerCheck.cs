using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using FormsTimer = System.Windows.Forms.Timer;

namespace CompatTab
{
    // Only the test executable compiles this type alongside SetupForm. Keep even the
    // real error and removal paths in-process, without opening any modal windows.
    static class MessageBox
    {
        internal static string Last;
        internal static SetupForm ConfirmRemoval;

        internal static DialogResult Show(SetupForm owner, string text, string caption, MessageBoxButtons buttons,
            MessageBoxIcon icon, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        {
            Last = text;
            if (buttons == MessageBoxButtons.YesNo) return owner == ConfirmRemoval ? DialogResult.Yes : DialogResult.No;
            return buttons == MessageBoxButtons.OK ? DialogResult.OK : DialogResult.Cancel;
        }

        internal static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            throw new InvalidOperationException(text);
        }
    }

    static class InstallerCheck
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegLoadAppKey(string file, out SafeRegistryHandle key, int access, int options, int reserved);

        static string Base = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mock-" + Guid.NewGuid().ToString("N"));
        static RegistryKey hive;
        static int failures, count;
        // Not the lock of the real setup, so test runs do not block each other or an installation.
        static readonly string LockName = @"Global\CompatTab.SetupTest." + Guid.NewGuid().ToString("N");
        static string lastError;

        static void Check(bool ok, string name)
        {
            count++;
            if (!ok) { failures++; Console.WriteLine("FAIL " + name + (lastError == null ? "" : " (last setup error: " + lastError + ")")); }
            lastError = null;
        }

        static SetupTarget NewTarget(string name)
        {
            string dir = Path.Combine(Base, name);
            Directory.CreateDirectory(Path.Combine(dir, "Temp"));
            Assembly self = Assembly.GetExecutingAssembly();
            return new SetupTarget
            {
                Root = hive.CreateSubKey(name), Folder = Path.Combine(dir, @"Programs 한글 & x\CompatTab"), WorkRoot = Path.Combine(dir, "Temp"),
                LockName = LockName,
                SetupImage = File.ReadAllBytes(self.Location),
                OpenPayload = () => self.GetManifestResourceStream("CompatTab.exe")
            };
        }

        static object Get(SetupTarget t, string key, string name) { return SetupTransaction.Read(t.Root, key, name); }
        static void Put(SetupTarget t, string key, string name, object value) { using (var k = t.Root.CreateSubKey(key)) k.SetValue(name, value); }
        static bool Has(SetupTarget t, string key) { using (var k = t.Root.OpenSubKey(key)) return k != null; }

        // Written out so that a change to the shared names or values cannot go unnoticed.
        static readonly int[,] Profiles = { { 7, 7000 }, { 8, 8888 }, { 9, 9999 }, { 10, 10001 }, { 11, 11001 } };
        const string Hosts = @"Software\Google\Chrome\NativeMessagingHosts\";
        static string Exe(int n) { return "CompatTabIE" + n + ".exe"; }
        static string Host(int n) { return "org.compattab.viewer.ie" + n; }
        static string ExePath(SetupTarget t, int n) { return Path.Combine(t.Folder, Exe(n)); }
        static string JsonPath(SetupTarget t, int n) { return Path.Combine(t.Folder, Host(n) + ".json"); }

        static byte[] Payload(SetupTarget t)
        {
            using (Stream payload = t.OpenPayload()) using (var copy = new MemoryStream()) { payload.CopyTo(copy); return copy.ToArray(); }
        }

        static bool ManifestIs(string file, string host, string exe)
        {
            var json = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(file));
            var origins = (object[])json["allowed_origins"];
            return (string)json["name"] == host && (string)json["path"] == exe && (string)json["type"] == "stdio" &&
                origins.Length == 1 && (string)origins[0] == "chrome-extension://bhekndcladimmpioiinnpjlcofeoeiio/";
        }

        // True when all five IE profiles are complete, apart from IE mode values the caller expects to differ.
        static bool ProfilesReady(SetupTarget t, params int[] foreignValues)
        {
            byte[] app = Payload(t);
            for (int p = 0; p < 5; p++)
            {
                int n = Profiles[p, 0];
                if (!File.Exists(ExePath(t, n)) || !File.ReadAllBytes(ExePath(t, n)).SequenceEqual(app)) return false;
                if (!File.Exists(JsonPath(t, n)) || !ManifestIs(JsonPath(t, n), Host(n), ExePath(t, n))) return false;
                if ((string)Get(t, Hosts + Host(n), "") != JsonPath(t, n)) return false;
                if (!foreignValues.Contains(n) && !Equals(Get(t, Installer.IeModeKey, Exe(n)), Profiles[p, 1])) return false;
            }
            return true;
        }

        static string[] IeValues(SetupTarget t)
        {
            using (var k = t.Root.OpenSubKey(Installer.IeModeKey))
                return k == null ? new string[0] : k.GetValueNames().OrderBy(n => n, StringComparer.Ordinal).Select(n => n + "=" + k.GetValue(n)).ToArray();
        }

        static string[] HostKeys(SetupTarget t)
        {
            using (var k = t.Root.OpenSubKey(Hosts.TrimEnd('\\')))
                return k == null ? new string[0] : k.GetSubKeyNames().OrderBy(n => n, StringComparer.Ordinal).ToArray();
        }

        // The files and registry values that version 1.1.6 leaves behind with IE11 mode on.
        static void PutOlder(SetupTarget t, Installer i)
        {
            Directory.CreateDirectory(t.Folder);
            File.WriteAllText(i.AppPath, "old app");
            File.WriteAllText(i.SetupPath, "old setup");
            File.WriteAllText(i.ManifestPath, "old json");
            Put(t, Installer.HostKey, "", i.ManifestPath);
            Put(t, Installer.HostKey, Installer.IeModeMark, 1);
            Put(t, Installer.IeModeKey, "CompatTab.exe", 11001);
            Put(t, Installer.AppsKey, "DisplayVersion", "1.1.6");
            Put(t, Installer.AppsKey, "UninstallString", "\"" + i.SetupPath + "\" --uninstall-ui");
        }

        static SetupCode Code(Action action)
        {
            try { action(); return SetupCode.Success; }
            catch (SetupException e) { lastError = e.Code + " " + e.Detail; return e.Code; }
        }

        // Reads a file the way a virus scan does. Nothing can rename or delete it until the scan ends.
        static Thread Scan(string path)
        {
            var started = new ManualResetEvent(false);
            var thread = new Thread(() =>
            {
                using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read)) { started.Set(); Thread.Sleep(400); }
            });
            thread.Start(); started.WaitOne();
            return thread;
        }

        static string Dump(RegistryKey key, string indent)
        {
            var lines = key.GetValueNames().OrderBy(n => n).Select(n => indent + n + "=" + key.GetValue(n) + ":" + key.GetValueKind(n)).ToList();
            foreach (string name in key.GetSubKeyNames().OrderBy(n => n)) using (var sub = key.OpenSubKey(name)) { lines.Add(indent + "[" + name + "]"); lines.Add(Dump(sub, indent + " ")); }
            return string.Join("\n", lines);
        }

        static string Snapshot(SetupTarget t)
        {
            string dir = Path.GetDirectoryName(t.WorkRoot);
            return Dump(t.Root, "") + "\n" + string.Join("\n", Directory.GetFileSystemEntries(dir, "*", SearchOption.AllDirectories).OrderBy(p => p)
                .Select(p => p + (File.Exists(p) ? ":" + Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(p))) : "")));
        }

        [STAThread]
        static int Main(string[] args)
        {
            SafeRegistryHandle handle;
            if (args.Length == 2 && args[0] == "--self") Base = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\.."));
            string hiveFile = args.Length == 2 && args[0] == "--self" ? Base + @"\self.hiv" : Base + @"\user.hiv";
            Directory.CreateDirectory(Base);
            int error = RegLoadAppKey(hiveFile, out handle, 0xF003F, 0, 0);
            if (error != 0) { Console.WriteLine("hive " + error); return 9; }
            hive = RegistryKey.FromHandle(handle);
            if (args.Length == 2 && args[0] == "--self") return SelfRemoval(args[1]);
            try
            {
                if (args.Length == 1 && args[0] == "--shots") { RunForms(Shots); return 0; }
                bool uxOnly = args.Length == 1 && args[0] == "--ux";
                RunForms(SetupUxTests);
                if (!uxOnly) { ProfileTests(); Tests(); }
            }
            catch (Exception e) { failures++; Console.WriteLine(e.GetType() + " " + e.Message + "\n" + e.StackTrace); }
            Console.WriteLine((failures == 0 ? "PASS " : "FAILED " + failures + " of ") + count + " checks");
            return failures;
        }

        // Runs as the installed CompatTab-Setup.exe, as Windows Settings would start it.
        static int SelfRemoval(string name)
        {
            var t = NewTarget(name);
            var i = new Installer(t);
            Console.WriteLine("self path is installed copy " + string.Equals(Assembly.GetExecutingAssembly().Location, i.SetupPath, StringComparison.OrdinalIgnoreCase));
            i.Install(true);
            Console.WriteLine("reinstall from installed copy " + i.GetStatus().State);
            var r = i.Uninstall();
            Console.WriteLine("removed " + i.GetStatus().State + " folder exists " + Directory.Exists(t.Folder) + " kept " + r.KeptFolder);
            i.Install(false);
            Console.WriteLine("installed again from moved setup " + i.GetStatus().State);
            i.Uninstall();
            Console.WriteLine("removed again " + i.GetStatus().State + " folder exists " + Directory.Exists(t.Folder));
            return i.GetStatus().State == SetupState.NotInstalled && !Directory.Exists(t.Folder) ? 0 : 1;
        }

        static void ProfileTests()
        {
            // Fresh installation. Only the default host follows the check box.
            var t = NewTarget("profiles"); var i = new Installer(t);
            Check(Code(() => i.Install(false)) == 0 && i.GetStatus().State == SetupState.Installed && ProfilesReady(t), "all profiles installed");
            Check(string.Join(",", IeValues(t)) == "CompatTabIE10.exe=10001,CompatTabIE11.exe=11001,CompatTabIE7.exe=7000,CompatTabIE8.exe=8888,CompatTabIE9.exe=9999", "ie values without the check box");
            using (var k = t.Root.OpenSubKey(Installer.IeModeKey)) Check(k.GetValueNames().All(n => k.GetValueKind(n) == RegistryValueKind.DWord), "ie value kind");
            Check(string.Join(",", HostKeys(t)) == "org.compattab.viewer,org.compattab.viewer.ie10,org.compattab.viewer.ie11,org.compattab.viewer.ie7,org.compattab.viewer.ie8,org.compattab.viewer.ie9", "one key per host");
            Check((string)Get(t, Hosts + "org.compattab.viewer", "") == i.ManifestPath && ManifestIs(i.ManifestPath, "org.compattab.viewer", Path.Combine(t.Folder, "CompatTab.exe")), "default host starts CompatTab.exe");
            Check(Directory.GetFiles(t.Folder).Length == 13 && Directory.GetFileSystemEntries(t.WorkRoot).Length == 0, "no other files");
            Check((int)Get(t, Installer.AppsKey, "EstimatedSize") == (6 * Payload(t).Length + t.SetupImage.Length) / 1024, "size of all copies");
            Check(i.Install(true).KeptIeMode == null && Equals(Get(t, Installer.IeModeKey, "CompatTab.exe"), 11001) && ProfilesReady(t), "check box on");
            string installed = Snapshot(t);
            Check(Code(() => i.Install(true)) == 0 && Snapshot(t) == installed, "reinstall changes nothing");
            i.Install(false);
            Check(Get(t, Installer.IeModeKey, "CompatTab.exe") == null && ProfilesReady(t), "check box off leaves profiles");
            Check(!i.Uninstall().KeptFolder && !Directory.Exists(t.Folder) && IeValues(t).Length == 0 && HostKeys(t).Length == 0, "nothing left after removal");
            Check(i.GetStatus().State == SetupState.NotInstalled && Directory.GetFileSystemEntries(t.WorkRoot).Length == 0, "removed with profiles");

            // Update from the last version without profiles.
            t = NewTarget("older"); i = new Installer(t);
            PutOlder(t, i);
            Check(i.GetStatus().State == SetupState.OlderInstalled, "1.1.6 can be updated");
            Check(i.Install(true).KeptIeMode == null && i.GetStatus().State == SetupState.Installed && ProfilesReady(t), "update adds profiles");
            Check(Equals(Get(t, Installer.HostKey, Installer.IeModeMark), 1), "update keeps the default mode mark");
            Put(t, Installer.AppsKey, "DisplayVersion", "1.10.0");
            string newer = Snapshot(t);
            Check(Code(() => i.Install(true)) == SetupCode.NewerInstalled && Code(() => i.Uninstall()) == SetupCode.NewerInstalled && Snapshot(t) == newer, "downgrade with profiles refused");
            Put(t, Installer.AppsKey, "DisplayVersion", ReleaseInfo.Version);
            i.Uninstall();
            Check(IeValues(t).Length == 0 && HostKeys(t).Length == 0 && !Directory.Exists(t.Folder), "removed after update");
            // A 1.1.6 installation can also be removed directly.
            PutOlder(t, i);
            Check(Code(() => i.Uninstall()) == 0 && IeValues(t).Length == 0 && HostKeys(t).Length == 0 && !Directory.Exists(t.Folder), "1.1.6 removed");

            // IE mode values that someone else created or changed.
            t = NewTarget("values"); i = new Installer(t);
            Put(t, Installer.IeModeKey, "CompatTabIE7.exe", 11001);
            Put(t, Installer.IeModeKey, "CompatTabIE8.exe", 8888);
            Put(t, Installer.IeModeKey, "Other.exe", 9000);
            Put(t, Hosts + "org.compattab.viewer.ie9", "Extra", "keep");
            Check(i.GetStatus().State == SetupState.NotInstalled, "foreign values are not an installation");
            Check((string)i.Install(true).KeptIeMode == "CompatTabIE7.exe: 11001" && i.GetStatus().State == SetupState.Installed && ProfilesReady(t, 7), "foreign profile value reported");
            Check(Get(t, Hosts + Host(7), Installer.IeModeMark) == null && Get(t, Hosts + Host(8), Installer.IeModeMark) == null, "foreign profile values not claimed");
            Put(t, Installer.IeModeKey, "CompatTabIE10.exe", 10000);
            Put(t, Installer.IeModeKey, "CompatTab.exe", 8000);
            Check((string)i.Install(true).KeptIeMode == "CompatTab.exe: 8000, CompatTabIE7.exe: 11001, CompatTabIE10.exe: 10000", "changed values reported");
            i.Uninstall();
            Check(string.Join(",", IeValues(t)) == "CompatTab.exe=8000,CompatTabIE10.exe=10000,CompatTabIE7.exe=11001,CompatTabIE8.exe=8888,Other.exe=9000", "foreign values kept after removal");
            Check(string.Join(",", HostKeys(t)) == Host(9) && (string)Get(t, Hosts + Host(9), "Extra") == "keep" && Get(t, Hosts + Host(9), "") == null, "foreign value beside a profile host kept");

            // Files that only share a name with a profile.
            foreach (string name in new[] { "CompatTabIE9.exe", "org.compattab.viewer.ie9.json" })
                foreach (bool update in new[] { false, true })
                {
                    t = NewTarget("files" + name.Length + update); i = new Installer(t);
                    string mine = Path.Combine(t.Folder, name);
                    if (update) PutOlder(t, i); else Directory.CreateDirectory(t.Folder);
                    File.WriteAllText(mine, "mine");
                    string untouched = Snapshot(t), detail = null;
                    try { i.Install(true); } catch (SetupException e) { if (e.Code == SetupCode.Failed) detail = e.Detail; }
                    Check(detail != null && detail.EndsWith(mine) && Snapshot(t) == untouched, "foreign file stops install " + name + update);
                    Check(i.GetStatus().State == (update ? SetupState.OlderInstalled : SetupState.NotInstalled), "foreign file is not an installation " + name + update);
                    if (update) Check(i.Uninstall().KeptFolder && File.ReadAllText(mine) == "mine" && Directory.GetFiles(t.Folder).Length == 1, "removal keeps foreign file " + name);
                    File.Delete(mine);
                    Check(Code(() => i.Install(true)) == 0 && ProfilesReady(t), "install after moving foreign file " + name + update);
                    i.Uninstall();
                }

            // One profile registered from another folder.
            t = NewTarget("profile-other"); i = new Installer(t);
            string otherJson = Path.Combine(Base, "profile.json");
            File.WriteAllText(otherJson, "{}");
            Put(t, Hosts + Host(11), "", otherJson);
            string before = Snapshot(t);
            Check(i.GetStatus().State == SetupState.OtherLocation && i.GetStatus().RegisteredPath == otherJson && !i.GetStatus().HasOwnItems, "other profile location");
            Check(Code(() => i.Install(true)) == SetupCode.OtherLocation && Code(() => i.Uninstall()) == SetupCode.OtherLocation && Snapshot(t) == before, "other profile location refused");
            PutOlder(t, i);
            before = Snapshot(t);
            Check(Code(() => i.Install(true)) == SetupCode.OtherLocation && Snapshot(t) == before, "update refused for other profile location");
            File.Delete(otherJson);
            Check(Code(() => i.Install(true)) == 0 && ProfilesReady(t), "stale profile registration replaced");
            File.WriteAllText(otherJson, "{}");
            Put(t, Hosts + Host(11), "", otherJson);
            Check(Code(() => i.Uninstall()) == 0 && !Directory.Exists(t.Folder) && string.Join(",", HostKeys(t)) == Host(11) &&
                (string)Get(t, Hosts + Host(11), "") == otherJson && string.Join(",", IeValues(t)) == "CompatTabIE11.exe=11001", "own items removed, other profile registration kept");

            // Every kind of damage to a profile is found and repaired.
            t = NewTarget("damage"); i = new Installer(t);
            i.Install(true);
            installed = Snapshot(t);
            var damage = new Dictionary<string, Action<int>>
            {
                { "program missing", n => File.Delete(ExePath(t, n)) },
                { "program truncated", n => File.WriteAllBytes(ExePath(t, n), Payload(t).Take(700).ToArray()) },
                { "manifest missing", n => File.Delete(JsonPath(t, n)) },
                { "manifest changed", n => File.WriteAllText(JsonPath(t, n), File.ReadAllText(JsonPath(t, n)).Replace(Exe(n), "CompatTab.exe")) },
                { "registration missing", n => { using (var k = t.Root.OpenSubKey(Hosts + Host(n), true)) k.DeleteValue(""); } },
                { "mode missing", n => { using (var k = t.Root.OpenSubKey(Installer.IeModeKey, true)) k.DeleteValue(Exe(n)); } }
            };
            foreach (var item in damage)
                for (int p = 0; p < 5; p++)
                {
                    item.Value(Profiles[p, 0]);
                    Check(i.GetStatus().State == SetupState.NeedsRepair, item.Key + " found " + Profiles[p, 0]);
                    Check(Code(() => i.Install(true)) == 0 && Snapshot(t) == installed && i.GetStatus().State == SetupState.Installed, item.Key + " repaired " + Profiles[p, 0]);
                }
            // Without any registration, the manifests still show that older programs belong to CompatTab.
            t.Root.DeleteSubKeyTree("Software");
            for (int p = 0; p < 5; p++) File.WriteAllText(ExePath(t, Profiles[p, 0]), "older app");
            Check(i.GetStatus().State == SetupState.NeedsRepair && Code(() => i.Install(true)) == 0 && Snapshot(t) == installed, "repaired without registration");

            // Windows can stop during an installation or a removal.
            t = NewTarget("interrupted"); i = new Installer(t);
            var change = new SetupTransaction(t.Root, t.WorkRoot);
            i.Install(true);
            byte[] json7 = File.ReadAllBytes(JsonPath(t, 7));
            i.Uninstall();
            Directory.CreateDirectory(t.Folder);
            File.WriteAllBytes(JsonPath(t, 7), json7);
            Check(i.GetStatus().State == SetupState.NeedsRepair, "interrupted profile found");
            File.WriteAllText(ExePath(t, 7), "partial");
            Check(Code(() => i.Uninstall()) == 0 && !Directory.Exists(t.Folder), "interrupted profile removed");
            Directory.CreateDirectory(t.Folder);
            File.WriteAllBytes(ExePath(t, 8), Payload(t));
            Check(Code(() => i.Install(true)) == 0 && ProfilesReady(t), "identical program adopted");

            // Any running profile blocks setup, and nothing changes.
            string running = Snapshot(t);
            for (int p = 0; p < 5; p++)
                using (var app = Process.Start(new ProcessStartInfo(ExePath(t, Profiles[p, 0]), "--sleep") {UseShellExecute=false,CreateNoWindow=true}))
                {
                    Thread.Sleep(300);
                    Check(Code(() => i.Install(false)) == SetupCode.AppRunning, "install while running " + Profiles[p, 0]);
                    Check(Code(() => i.Uninstall()) == SetupCode.AppRunning, "uninstall while running " + Profiles[p, 0]);
                    app.Kill(); app.WaitForExit();
                }
            Check(Snapshot(t) == running, "unchanged while a profile runs");
            // A foreign program with the same name does not block removal.
            var foreign = NewTarget("running-foreign"); var other = new Installer(foreign);
            PutOlder(foreign, other);
            File.WriteAllBytes(ExePath(foreign, 10), Payload(foreign).Concat(new byte[] { 0 }).ToArray());
            using (var app = Process.Start(new ProcessStartInfo(ExePath(foreign, 10), "--sleep") {UseShellExecute=false,CreateNoWindow=true}))
            {
                Thread.Sleep(300);
                Check(other.Uninstall().KeptFolder && File.Exists(ExePath(foreign, 10)), "running foreign program kept");
                app.Kill(); app.WaitForExit();
            }

            // A failure in the middle of the profiles restores the earlier ones.
            using (File.Open(JsonPath(t, 10), FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(Code(() => i.Uninstall()) == SetupCode.Failed, "locked profile fails uninstall");
            Check(Snapshot(t) == running && i.GetStatus().State == SetupState.Installed, "uninstall rollback with profiles");
            File.Delete(ExePath(t, 7));
            File.WriteAllText(ExePath(t, 8), "older app");
            using (var k = t.Root.OpenSubKey(Installer.IeModeKey, true)) k.DeleteValue(Exe(9));
            t.Root.DeleteSubKeyTree(Hosts + Host(8));
            File.WriteAllText(JsonPath(t, 10), "old json");
            before = Snapshot(t);
            using (File.Open(JsonPath(t, 10), FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(Code(() => i.Install(true)) == SetupCode.Failed, "locked profile fails install");
            Check(Snapshot(t) == before, "install rollback with profiles");
            Check(Code(() => i.Install(true)) == 0 && ProfilesReady(t) && Directory.GetFileSystemEntries(t.WorkRoot).Length == 0, "install after rollback");

            // A late failure after every profile was registered, for a new installation and for an update.
            t = NewTarget("profile-rollback"); i = new Installer(t);
            string list = Path.GetDirectoryName(Installer.AppsKey);
            t.Root.CreateSubKey(Path.GetDirectoryName(list)).Dispose();
            t.Root.CreateSubKey(list, RegistryKeyPermissionCheck.Default, RegistryOptions.Volatile).Dispose();
            Put(t, Installer.IeModeKey, "CompatTabIE7.exe", 11001);
            Put(t, Hosts + Host(9), "Extra", "keep");
            before = Snapshot(t);
            Check(Code(() => i.Install(true)) == SetupCode.Failed && Snapshot(t) == before, "late failure removes all profiles");

            // Chrome can start a new profile before a later step fails. A later setup clears the renamed program.
            t = NewTarget("profile-undo"); i = new Installer(t);
            Directory.CreateDirectory(t.Folder);
            File.WriteAllText(ExePath(t, 8), "older app");
            change = new SetupTransaction(t.Root, t.WorkRoot);
            change.WriteFile(ExePath(t, 8), Payload(t));
            using (var app = Process.Start(new ProcessStartInfo(ExePath(t, 8), "--sleep") {UseShellExecute=false,CreateNoWindow=true}))
            {
                Thread.Sleep(300);
                Check(change.Rollback() && File.ReadAllText(ExePath(t, 8)) == "older app", "rollback while a new profile runs");
                app.Kill(); app.WaitForExit();
            }
            File.Delete(ExePath(t, 8));
            Check(Code(() => i.Install(false)) == 0 && Directory.GetFileSystemEntries(t.WorkRoot).Length == 0, "later setup clears the moved profile");
        }

        static void Tests()
        {
            var t = NewTarget("fresh");
            t.Publisher = "Mock Company";
            var i = new Installer(t);
            string before = Snapshot(t);
            Put(t, Installer.IeModeKey, "Other.exe", 9000);
            Check(i.GetStatus().State == SetupState.NotInstalled, "initial state");
            string saved = Path.Combine(t.WorkRoot, "CompatTab-Setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saved);
            string backup = Path.Combine(saved, "old-CompatTab.exe");
            File.WriteAllText(backup, "uncommitted");
            i.Install(false);
            Check(File.ReadAllText(backup) == "uncommitted", "pending recovery backup retained");
            File.Delete(backup); Directory.Delete(saved); i.Uninstall();
            Check(Code(() => i.Uninstall()) == 0, "uninstall is idempotent");
            Check(i.Install(true).KeptIeMode == null, "fresh install");
            Check(i.GetStatus().State == SetupState.Installed, "installed state");
            var json = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(i.ManifestPath));
            Check((string)json["path"] == i.AppPath && (string)json["name"] == ReleaseInfo.Host && (string)((object[])json["allowed_origins"])[0] == ReleaseInfo.Origin, "manifest");
            Check((string)Get(t, Installer.HostKey, "") == i.ManifestPath, "host key");
            Check(Equals(Get(t, Installer.IeModeKey, "CompatTab.exe"), 11001), "ie11 value");
            Check((string)Get(t, Installer.AppsKey, "UninstallString") == "\"" + i.SetupPath + "\" --uninstall-ui", "apps entry");
            Check((string)Get(t, Installer.AppsKey, "Publisher") == "Mock Company", "publisher");
            Check(File.ReadAllBytes(i.SetupPath).SequenceEqual(t.SetupImage), "setup copy");
            Check(Directory.GetFileSystemEntries(t.WorkRoot).Length == 0, "no work files");
            t.Publisher = "";
            i.Install(false);
            Check(Get(t, Installer.AppsKey, "Publisher") == null, "old publisher cleared");
            Check(Get(t, Installer.IeModeKey, "CompatTab.exe") == null && Get(t, Installer.HostKey, Installer.IeModeMark) == null, "ie11 cleared");

            Put(t, Installer.IeModeKey, "CompatTab.exe", 10001);
            Check(Equals(i.Install(true).KeptIeMode, 10001) && Equals(i.Install(false).KeptIeMode, 10001), "existing ie value reported");
            Put(t, Installer.AppsKey, "DisplayVersion", "1.0.5");
            Check(i.GetStatus().State == SetupState.OlderInstalled, "older state");
            File.WriteAllText(i.AppPath, "old app");
            File.SetAttributes(i.AppPath, FileAttributes.ReadOnly);
            i.Install(true);
            Check(i.GetStatus().State == SetupState.Installed && new FileInfo(i.AppPath).Length > 1000, "update replaces read-only file");
            Put(t, Installer.AppsKey, "DisplayVersion", "1.10.0");
            string newer = Snapshot(t);
            Check(Code(() => i.Install(true)) == SetupCode.NewerInstalled && Code(() => i.Uninstall()) == SetupCode.NewerInstalled && Snapshot(t) == newer, "downgrade refused");
            Put(t, Installer.AppsKey, "DisplayVersion", ReleaseInfo.Version);
            File.Delete(i.ManifestPath);
            Check(i.GetStatus().State == SetupState.NeedsRepair && Code(() => i.Install(true)) == 0 && i.GetStatus().State == SetupState.Installed, "repair");
            t.Root.DeleteSubKeyTree(Installer.AppsKey);
            Check(i.GetStatus().State == SetupState.NeedsRepair && i.GetStatus().InstalledVersion == Installer.CurrentVersion, "file version fallback");
            i.Install(true);

            string running = Snapshot(t);
            using (var app = Process.Start(new ProcessStartInfo(i.AppPath, "--sleep") {UseShellExecute=false,CreateNoWindow=true}))
            {
                Thread.Sleep(300);
                Check(Code(() => i.Install(true)) == SetupCode.AppRunning, "install while running");
                Check(Code(() => i.Uninstall()) == SetupCode.AppRunning, "uninstall while running");
                app.Kill(); app.WaitForExit();
            }
            Check(Snapshot(t) == running, "unchanged while running");

            using (File.Open(i.SetupPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(Code(() => i.Uninstall()) == SetupCode.Failed, "locked file fails uninstall");
            Check(Snapshot(t) == running, "uninstall rollback");

            File.WriteAllText(Path.Combine(t.Folder, "mine.txt"), "keep");
            Put(t, @"Software\Google\Chrome\NativeMessagingHosts\org.other", "", "other");
            Put(t, Installer.HostKey, "Extra", "keep");
            Check(i.Uninstall().KeptFolder && File.Exists(Path.Combine(t.Folder, "mine.txt")) && Directory.GetFiles(t.Folder).Length == 1, "unrelated file kept");
            Check((string)Get(t, @"Software\Google\Chrome\NativeMessagingHosts\org.other", "") == "other" && (string)Get(t, Installer.HostKey, "Extra") == "keep", "unrelated keys kept");
            Check(Equals(Get(t, Installer.IeModeKey, "CompatTab.exe"), 10001) && Equals(Get(t, Installer.IeModeKey, "Other.exe"), 9000), "unrelated ie values kept");
            Check(!Has(t, Installer.AppsKey) && i.GetStatus().State == SetupState.NotInstalled, "removed");

            // A stable key cannot be created under a volatile one, which makes a late registry step fail.
            t = NewTarget("rollback"); i = new Installer(t);
            string list = Path.GetDirectoryName(Installer.AppsKey);
            t.Root.CreateSubKey(Path.GetDirectoryName(list)).Dispose();
            t.Root.CreateSubKey(list, RegistryKeyPermissionCheck.Default, RegistryOptions.Volatile).Dispose();
            before = Snapshot(t);
            Check(Code(() => i.Install(true)) == SetupCode.Failed, "late failure");
            Check(Snapshot(t) == before, "fresh install rollback");
            Directory.CreateDirectory(t.Folder);
            File.WriteAllText(i.AppPath, "old app"); File.WriteAllText(i.SetupPath, "old setup"); File.WriteAllText(i.ManifestPath, "old json");
            Put(t, Installer.HostKey, "", i.ManifestPath);
            before = Snapshot(t);
            Check(Code(() => i.Install(true)) == SetupCode.Failed, "late failure on update");
            Check(Snapshot(t) == before, "update rollback");

            t = NewTarget("scanned"); i = new Installer(t);
            i.Install(true);
            File.WriteAllText(i.SetupPath, "old setup");
            Thread scan = Scan(i.SetupPath);
            Check(Code(() => i.Install(true)) == 0 && File.ReadAllBytes(i.SetupPath).SequenceEqual(t.SetupImage), "update waits for a scan");
            scan.Join();
            scan = Scan(i.ManifestPath);
            Check(Code(() => i.Uninstall()) == 0 && !Directory.Exists(t.Folder), "uninstall waits for a scan");
            scan.Join();

            t = NewTarget("undo"); i = new Installer(t);
            byte[] newApp;
            using (Stream payload = t.OpenPayload()) using (var copy = new MemoryStream()) { payload.CopyTo(copy); newApp = copy.ToArray(); }
            Directory.CreateDirectory(t.Folder);
            File.WriteAllText(i.AppPath, "old app");
            before = Snapshot(t);
            var change = new SetupTransaction(t.Root, t.WorkRoot);
            change.WriteFile(i.AppPath, newApp);
            scan = Scan(i.AppPath);
            Check(change.Rollback() && Snapshot(t) == before, "rollback waits for a scan");
            scan.Join();
            // An open viewer tab can start the new program before a later step fails.
            change = new SetupTransaction(t.Root, t.WorkRoot);
            change.WriteFile(i.AppPath, newApp);
            using (var app = Process.Start(new ProcessStartInfo(i.AppPath, "--sleep") {UseShellExecute=false,CreateNoWindow=true}))
            {
                Thread.Sleep(300);
                Check(change.Rollback() && File.ReadAllText(i.AppPath) == "old app", "rollback while the new app runs");
                app.Kill(); app.WaitForExit();
            }
            Check(Code(() => i.Install(false)) == 0 && Directory.GetFileSystemEntries(t.WorkRoot).Length == 0, "later setup clears the moved app");

            // Rollback must not replace a file that something else put in place, and must keep the backup.
            t = NewTarget("unrelated"); i = new Installer(t);
            Directory.CreateDirectory(t.Folder);
            File.WriteAllText(i.AppPath, "old app");
            File.WriteAllText(i.SetupPath, "old setup");
            change = new SetupTransaction(t.Root, t.WorkRoot);
            change.RemoveFile(i.AppPath);
            change.WriteFile(i.SetupPath, newApp);
            File.WriteAllText(i.AppPath, "unrelated 1");
            File.WriteAllText(i.SetupPath, "unrelated 2");
            Check(!change.Rollback(), "conflicting files reported");
            Check(File.ReadAllText(i.AppPath) == "unrelated 1" && File.ReadAllText(i.SetupPath) == "unrelated 2", "unrelated files not replaced");
            var kept = Directory.GetFiles(t.WorkRoot, "*", SearchOption.AllDirectories).Select(File.ReadAllText).OrderBy(s => s, StringComparer.Ordinal);
            Check(string.Join(",", kept) == "old app,old setup", "backups kept after a conflict");

            t = NewTarget("other"); i = new Installer(t);
            string longPath = Path.Combine(Base, new string('x', 260), "elsewhere.json");
            Put(t, Installer.HostKey, "", longPath);
            Check(i.GetStatus().State == SetupState.OtherLocation && Code(() => i.Install(true)) == SetupCode.OtherLocation &&
                (string)Get(t, Installer.HostKey, "") == longPath, "unreadable long registration preserved");
            string otherJson = Path.Combine(Base, "elsewhere.json");
            File.WriteAllText(otherJson, "{}");
            Put(t, Installer.HostKey, "", otherJson);
            before = Snapshot(t);
            Check(Code(() => i.Install(true)) == SetupCode.OtherLocation && Code(() => i.Uninstall()) == SetupCode.OtherLocation && Snapshot(t) == before, "other location refused");
            File.Delete(otherJson);
            Check(i.GetStatus().State == SetupState.NeedsRepair && Code(() => i.Install(true)) == 0 && i.GetStatus().State == SetupState.Installed, "stale registration replaced");
            File.WriteAllText(otherJson, "{}");
            Put(t, Installer.HostKey, "", otherJson);
            Check(Code(() => i.Uninstall()) == 0 && (string)Get(t, Installer.HostKey, "") == otherJson && !Directory.Exists(t.Folder), "own files removed, other registration kept");

            t = NewTarget("damaged"); i = new Installer(t);
            t.OpenPayload = () => null;
            Check(Code(() => i.Install(true)) == SetupCode.PackageDamaged, "missing payload");
            t.OpenPayload = () => new MemoryStream(new byte[4096]);
            Check(Code(() => i.Install(true)) == SetupCode.PackageDamaged && !Directory.Exists(t.Folder), "invalid payload");

            using (var held = new ManualResetEvent(false)) using (var done = new ManualResetEvent(false))
            {
                var thread = new Thread(() =>
                {
                    using (var m = new Mutex(false, t.LockName))
                    { m.WaitOne(); held.Set(); done.WaitOne(); m.ReleaseMutex(); }
                });
                thread.Start(); held.WaitOne();
                Check(Code(() => i.Install(true)) == SetupCode.SetupBusy, "busy");
                done.Set(); thread.Join();
            }
            // Only reads the target of the real setup. Older versions use the same lock.
            Check(SetupTarget.ForCurrentUser().LockName == @"Global\CompatTab.Setup." + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value, "lock shared with older versions");

            var cultures = new[] { "ko-KR", "ko", "ja-JP", "zh-CN", "zh-SG", "zh-Hans", "zh-TW", "zh-HK", "zh-Hant-TW", "zh-Hans-HK", "en-US", "fr-FR", "" };
            Check(string.Join(",", cultures.Select(SetupText.DetectLanguage)) == "1,1,2,3,3,3,4,4,4,3,0,0,0", "languages");
            for (int l = 0; l < 5; l++)
                foreach (SetupMessage m in Enum.GetValues(typeof(SetupMessage))) Check(!string.IsNullOrEmpty(new SetupText(l)[m]), "text " + l + m);

            // Leave an installed copy of this program for the self-removal run.
            hive.Dispose();
            SafeRegistryHandle handle;
            RegLoadAppKey(Base + @"\self.hiv", out handle, 0xF003F, 0, 0);
            hive = RegistryKey.FromHandle(handle);
            t = NewTarget("self"); i = new Installer(t);
            i.Install(true);
            hive.Dispose();
            t.Root.Dispose();
            var start = new ProcessStartInfo(i.SetupPath, "--self self") { UseShellExecute = false, RedirectStandardOutput = true, WorkingDirectory = t.Folder };
            using (var self = Process.Start(start)) { Console.Write(self.StandardOutput.ReadToEnd()); self.WaitForExit(); Check(self.ExitCode == 0, "self removal " + self.ExitCode); }
            Console.WriteLine("left in work folder: " + string.Join(", ", Directory.GetFiles(t.WorkRoot, "*", SearchOption.AllDirectories).Select(Path.GetFileName)));
        }

        const int CloseDelay = 2200;
        static readonly SetupText English = new SetupText(0);

        static void RunForms(Action tests)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Control.CheckForIllegalCrossThreadCalls = true;
            // Keep the WinForms synchronization context installed between DoEvents
            // calls so Run resumes and starts its timer on this STA thread.
            EventHandler start = null;
            start = (sender, args) =>
            {
                Application.Idle -= start;
                try { tests(); }
                finally { Application.ExitThread(); }
            };
            Application.Idle += start;
            Application.Run();
        }

        static T Field<T>(SetupForm form, string name)
        {
            return (T)typeof(SetupForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
        }

        static SetupForm Offscreen(Installer installer, int language = 0)
        {
            // WinForms parks a child with no parent in a hidden window. This lets the
            // controls handle clicks and timer ticks without activating a desktop window.
            var form = new SetupForm(installer, language, false) { TopLevel = false, ShowInTaskbar = false };
            form.Show();
            Application.DoEvents();
            return form;
        }

        static bool PumpUntil(Func<bool> ready, int timeout)
        {
            var clock = Stopwatch.StartNew();
            while (true)
            {
                Application.DoEvents();
                if (ready()) return true;
                if (clock.ElapsedMilliseconds >= timeout) return false;
                Thread.Sleep(10);
            }
        }

        static void WaitForIdle(SetupForm form)
        {
            if (!PumpUntil(() => !Field<bool>(form, "busy"), 15000)) throw new TimeoutException("Setup did not finish");
        }

        static void Click(SetupForm form, string name)
        {
            MessageBox.Last = null;
            if (name == "remove") MessageBox.ConfirmRemoval = form;
            try { Field<Button>(form, name).PerformClick(); }
            finally { MessageBox.ConfirmRemoval = null; }
            WaitForIdle(form);
        }

        static void CheckDone(SetupForm form, string name, bool clean)
        {
            var close = Field<Button>(form, "close");
            var timer = Field<FormsTimer>(form, "autoClose");
            bool autoClose = clean && !SetupForm.ScreenReaderPresent;
            Check(form.Visible && Field<Label>(form, "stateTitle").Text == English[SetupMessage.DoneTitle] &&
                (!clean || Field<Label>(form, "stateDetail").Text == English[SetupMessage.DoneDetail]) &&
                MessageBox.Last == null, name + " shows completion without a dialog");
            Check(!Field<Button>(form, "primary").Visible && !Field<Button>(form, "remove").Visible &&
                !Field<Button>(form, "options").Visible && !Field<CheckBox>(form, "ieOption").Visible &&
                close.Visible && close.Enabled && form.AcceptButton == close, name + " leaves only Close");
            Check(timer.Enabled == autoClose && (!autoClose || timer.Interval == CloseDelay), name + " close timer");
        }

        static Func<int> CountPayloadReads(SetupTarget target)
        {
            var open = target.OpenPayload;
            int reads = 0;
            target.OpenPayload = () => { Interlocked.Increment(ref reads); return open(); };
            return () => reads;
        }

        static void OneClick(bool update)
        {
            string name = update ? "ux-update" : "ux-fresh";
            var t = NewTarget(name); var i = new Installer(t);
            if (update) PutOlder(t, i);
            string before = Snapshot(t);
            var reads = CountPayloadReads(t);
            using (var form = Offscreen(i))
            {
                var primary = Field<Button>(form, "primary");
                var option = Field<CheckBox>(form, "ieOption");
                Check(primary.Visible && primary.Enabled && primary.Text == English[update ? SetupMessage.Update : SetupMessage.Install] &&
                    form.AcceptButton == primary && !Field<bool>(form, "busy") && !Field<FormsTimer>(form, "autoClose").Enabled &&
                    reads() == 0 && Snapshot(t) == before, name + " waits for explicit action");
                Check(option.Checked && !option.Visible && Field<Button>(form, "options").Visible, name + " IE11 folded by default");

                Click(form, "primary");
                var elapsed = Stopwatch.StartNew();
                CheckDone(form, name, true);
                Check(i.GetStatus().State == SetupState.Installed &&
                    Equals(Get(t, Installer.IeModeKey, Installer.AppName), 11001), name + " verified with IE11");
                if (SetupForm.ScreenReaderPresent)
                    Check(!PumpUntil(() => !form.Visible, CloseDelay + 500), name + " stays open for a screen reader");
                else
                    Check(PumpUntil(() => form.IsDisposed, CloseDelay + 3000) && elapsed.ElapsedMilliseconds >= 1500,
                        name + " closes after a short delay without another click");
                // ProfilesReady also reads the payload, so check the count first.
                Check(reads() == 1 && ProfilesReady(t), name + " installs the profiles once");
            }
        }

        static void InstallWithoutManifest(SetupForm form, SetupTarget t, Installer i)
        {
            // Let the worker finish, but hold back the UI continuation until the
            // manifest is gone. A successful transaction alone must not count as done.
            var open = t.OpenPayload;
            using (var started = new ManualResetEventSlim())
            using (var resume = new ManualResetEventSlim())
            using (var mutex = new Mutex(false, t.LockName))
            {
                t.OpenPayload = () =>
                {
                    started.Set();
                    if (!resume.Wait(15000)) throw new TimeoutException();
                    return open();
                };
                MessageBox.Last = null;
                Field<Button>(form, "primary").PerformClick();
                resume.Set();
                if (!started.Wait(15000) || !mutex.WaitOne(15000)) throw new TimeoutException("Install worker did not finish");
                mutex.ReleaseMutex();
                t.OpenPayload = open;
                Check(i.GetStatus().State == SetupState.Installed, "worker installed before verification");
                File.Delete(i.ManifestPath);
            }
            WaitForIdle(form);
        }

        static void Refresh(SetupForm form)
        {
            try { typeof(SetupForm).GetMethod("RefreshStatus", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, null); }
            catch (TargetInvocationException e) { Check(false, "RefreshStatus threw " + e.InnerException); }
        }

        static void StaleForm()
        {
            var t = NewTarget("ux-stale"); var i = new Installer(t);
            i.Install(true);
            using (var ready = Offscreen(i))
            using (var form = Offscreen(i))
            {
                var ie = Field<CheckBox>(form, "ieOption");
                i.Install(false); // Another setup changed the preference without activating our form.
                Check(ie.Checked && !i.GetStatus().HasIeMode, "untouched IE11 choice is stale");
                Click(form, "primary");
                CheckDone(form, "stale reinstall", true);
                var status = i.GetStatus();
                Check(status.State == SetupState.Installed && !status.HasIeMode && !ie.Checked, "reinstall follows latest IE11 opt-out");

                // Check a read failure both with actions available and while waiting to close.
                t.Root.Dispose();
                foreach (var window in new[] { ready, form })
                {
                    Refresh(window);
                    var close = Field<Button>(window, "close");
                    Check(window.Visible && close.Visible && close.Enabled && !Field<FormsTimer>(window, "autoClose").Enabled &&
                        Field<Label>(window, "stateTitle").Text == English[SetupMessage.CheckFailed] &&
                        !Field<Button>(window, "primary").Enabled && !Field<Button>(window, "remove").Enabled &&
                        !Field<Button>(window, "options").Enabled, "unreadable setup state leaves only Close enabled");
                }
            }
        }

        static void SetupUxTests()
        {
            OneClick(false);
            OneClick(true);
            StaleForm();

            var removed = new Installer(NewTarget("ux-remove")); removed.Install(true);
            var bad = NewTarget("ux-error"); var failed = new Installer(bad);
            failed.Install(true);
            bad.OpenPayload = () => null;
            var kept = NewTarget("ux-notes"); var notes = new Installer(kept);
            Put(kept, Installer.IeModeKey, Installer.AppName, 10001);
            var missing = NewTarget("ux-incomplete"); var incomplete = new Installer(missing);
            var chosen = NewTarget("ux-choice"); var choice = new Installer(chosen);

            // Run each change separately, then observe all the open forms over the same delay.
            using (var removal = Offscreen(removed))
            using (var error = Offscreen(failed))
            using (var note = Offscreen(notes))
            using (var damaged = Offscreen(incomplete))
            using (var advanced = Offscreen(choice))
            {
                Click(removal, "remove");
                Check(MessageBox.Last == English[SetupMessage.ConfirmRemove] && removed.GetStatus().State == SetupState.NotInstalled &&
                    Field<Label>(removal, "stateTitle").Text == English[SetupMessage.RemovedTitle], "uninstall completed");

                Click(error, "primary");
                Check(MessageBox.Last == English[SetupMessage.PackageDamaged] && failed.GetStatus().State == SetupState.Installed &&
                    Field<Button>(error, "primary").Enabled, "failed reinstall is not a successful installation");

                Click(note, "primary");
                CheckDone(note, "install with notes", false);
                Check(notes.GetStatus().State == SetupState.Installed && Equals(Get(kept, Installer.IeModeKey, Installer.AppName), 10001) &&
                    Field<Label>(note, "stateDetail").Text.Contains(English.Format(SetupMessage.KeptIeMode, 10001)), "user IE setting kept and explained");

                InstallWithoutManifest(damaged, missing, incomplete);
                Check(MessageBox.Last == null && incomplete.GetStatus().State == SetupState.NeedsRepair &&
                    Field<Button>(damaged, "primary").Visible && Field<Button>(damaged, "primary").Text == English[SetupMessage.Repair],
                    "incomplete installation offers repair instead of completion");
                foreach (var form in new[] { removal, error, note, damaged })
                    Check(!Field<FormsTimer>(form, "autoClose").Enabled, Field<Label>(form, "stateTitle").Text + " does not start auto-close");

                var ie = Field<CheckBox>(advanced, "ieOption");
                Click(advanced, "options");
                Check(ie.Visible && ie.Enabled && ie.Checked && Field<Label>(advanced, "ieHint").Visible, "options expose IE11 choice");
                ie.Checked = false;
                Click(advanced, "options");
                Refresh(advanced);
                Check(!ie.Visible && !ie.Checked && choice.GetStatus().State == SetupState.NotInstalled, "folding and refresh keep explicit opt-out");
                Click(advanced, "primary");
                CheckDone(advanced, "opt-out", true);
                Check(choice.GetStatus().State == SetupState.Installed && !choice.GetStatus().HasIeMode && ProfilesReady(chosen), "opt-out honored");

                // Deliver a queued action directly, even though the button is already hidden.
                var reads = CountPayloadReads(chosen);
                typeof(SetupForm).GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(advanced, new object[] { true });
                WaitForIdle(advanced);
                Check(reads() == 0, "completion rejects duplicate install");

                File.WriteAllText(choice.ManifestPath, "{}");
                if (SetupForm.ScreenReaderPresent) Refresh(advanced);
                var forms = new[] { removal, error, note, damaged, advanced };
                PumpUntil(() => forms.Any(f => f.IsDisposed), CloseDelay + 500);
                foreach (var form in forms)
                    Check(form.Visible && Field<Button>(form, "close").Enabled && !Field<FormsTimer>(form, "autoClose").Enabled,
                        Field<Label>(form, "stateTitle").Text + " stays open");
                Check(Field<Button>(advanced, "primary").Visible && Field<Button>(advanced, "primary").Text == English[SetupMessage.Repair],
                    "corrupt main manifest detected before closing");
            }
        }

        static void Shots()
        {
            for (int l = 0; l < 5; l++)
            {
                var t = NewTarget("shot" + l); var i = new Installer(t);
                Shot(i, l, "ready" + l, null);
                Shot(i, l, "options" + l, "options");
                Shot(i, l, "done" + l, "primary");
                Put(t, Installer.AppsKey, "DisplayVersion", "1.0.5"); Shot(i, l, "older" + l, null);
                Put(t, Installer.AppsKey, "DisplayVersion", "2.0.0"); Shot(i, l, "newer" + l, null);
                Put(t, Installer.AppsKey, "DisplayVersion", ReleaseInfo.Version); File.WriteAllText(Path.Combine(t.Folder, "mine.txt"), "keep");
                Shot(i, l, "removed" + l, "remove");
            }
        }

        static void Shot(Installer i, int language, string name, string button)
        {
            using (var form = Offscreen(i, language))
            {
                if (button != null) Click(form, button);
                var languages = Field<ComboBox>(form, "languages");
                // Native combo boxes may omit the selection when printed from a hidden parent.
                if (languages.SelectedIndex != language || languages.Text != SetupText.LanguageNames[language])
                    throw new InvalidOperationException("Wrong language for " + name);
                using (var image = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size)); image.Save(Path.Combine(Base, name + ".png")); }
            }
        }
    }
}
