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

namespace CompatTab
{
    static class InstallerCheck
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegLoadAppKey(string file, out SafeRegistryHandle key, int access, int options, int reserved);

        static string Base = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mock-" + Guid.NewGuid().ToString("N"));
        static RegistryKey hive;
        static int failures, count;

        static void Check(bool ok, string name) { count++; if (!ok) { failures++; Console.WriteLine("FAIL " + name); } }

        static SetupTarget NewTarget(string name)
        {
            string dir = Path.Combine(Base, name);
            Directory.CreateDirectory(Path.Combine(dir, "Temp"));
            Assembly self = Assembly.GetExecutingAssembly();
            return new SetupTarget
            {
                Root = hive.CreateSubKey(name), Folder = Path.Combine(dir, @"Programs 한글 & x\CompatTab"), WorkRoot = Path.Combine(dir, "Temp"),
                SetupImage = File.ReadAllBytes(self.Location),
                OpenPayload = () => self.GetManifestResourceStream("CompatTab.exe")
            };
        }

        static object Get(SetupTarget t, string key, string name) { return SetupTransaction.Read(t.Root, key, name); }
        static void Put(SetupTarget t, string key, string name, object value) { using (var k = t.Root.CreateSubKey(key)) k.SetValue(name, value); }
        static bool Has(SetupTarget t, string key) { using (var k = t.Root.OpenSubKey(key)) return k != null; }

        static SetupCode Code(Action action)
        {
            try { action(); return SetupCode.Success; }
            catch (SetupException e) { return e.Code; }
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
            if (args.Length == 1 && args[0] == "--shots") return Shots();
            try { Tests(); }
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
                    using (var m = new Mutex(false, @"Global\CompatTab.Setup." + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value))
                    { m.WaitOne(); held.Set(); done.WaitOne(); m.ReleaseMutex(); }
                });
                thread.Start(); held.WaitOne();
                Check(Code(() => i.Install(true)) == SetupCode.SetupBusy, "busy");
                done.Set(); thread.Join();
            }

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

        static int Shots()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            for (int l = 0; l < 5; l++)
            {
                var t = NewTarget("shot" + l); var i = new Installer(t);
                Shot(i, l, "ready" + l, null);
                Shot(i, l, "done" + l, form => ((Button)Field(form, "primary")).PerformClick());
                Put(t, Installer.AppsKey, "DisplayVersion", "1.0.5"); Shot(i, l, "older" + l, null);
                Put(t, Installer.AppsKey, "DisplayVersion", "2.0.0"); Shot(i, l, "newer" + l, null);
                Put(t, Installer.AppsKey, "DisplayVersion", ReleaseInfo.Version); File.WriteAllText(Path.Combine(t.Folder, "mine.txt"), "keep");
                Shot(i, l, "removed" + l, form => typeof(SetupForm).GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, new object[] { false }));
            }
            return 0;
        }

        static object Field(object form, string name) { return typeof(SetupForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form); }

        static void Shot(Installer i, int language, string name, Action<SetupForm> act)
        {
            using (var form = new SetupForm(i, language, false))
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-4000, -4000);
                form.ShowInTaskbar = false;
                form.Show();
                if (act != null) act(form);
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < (act == null ? 150 : 1500)) { Application.DoEvents(); Thread.Sleep(10); }
                using (var image = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size)); image.Save(Path.Combine(Base, name + ".png")); }
            }
        }
    }
}
