using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace CompatTab
{
    // Records how to undo each file and registry change before making it.
    internal sealed class SetupTransaction
    {
        const string WorkPrefix = "CompatTab-Setup-", NewPrefix = "new-", OldPrefix = "old-", Marker = "committed";

        readonly RegistryKey root;
        readonly string workRoot, work;
        readonly Stack<Action> undo = new Stack<Action>();

        internal SetupTransaction(RegistryKey root, string workRoot)
        {
            this.root = root;
            this.workRoot = workRoot;
            work = Path.Combine(workRoot, WorkPrefix + Guid.NewGuid().ToString("N"));
        }

        internal void CreateFolder(string path)
        {
            var missing = new Stack<string>();
            for (string next = path; next != null && !Directory.Exists(next); next = Path.GetDirectoryName(next)) missing.Push(next);
            foreach (string folder in missing)
            {
                string created = folder;
                undo.Push(() =>
                {
                    if (Directory.Exists(created) && !Directory.EnumerateFileSystemEntries(created).Any()) Directory.Delete(created);
                });
                Directory.CreateDirectory(created);
            }
        }

        internal void WriteFile(string path, byte[] data)
        {
            // Also covers the installed setup copy, which cannot replace itself while it runs.
            if (HasContent(path, data)) return;
            Directory.CreateDirectory(work);
            string staged = Path.Combine(work, NewPrefix + Path.GetFileName(path));
            using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(data, 0, data.Length);
                output.Flush(true);
            }
            if (!HasContent(staged, data)) throw new IOException(Path.GetFileName(path));
            MoveAside(path);
            undo.Push(() => WaitWhileInUse(() =>
            {
                // Leave the path alone unless it still holds the file from this setup.
                if (File.Exists(staged) || !HasContent(path, data)) return;
                // An open viewer tab can start the new program at once. It can then only be renamed.
                if (!Succeeds(() => DeleteFile(path))) File.Move(path, staged);
            }));
            WaitWhileInUse(() => File.Move(staged, path));
        }

        internal void RemoveFile(string path)
        {
            if (File.Exists(path)) MoveAside(path);
        }

        // Renaming works even for a running program, so the installed setup can remove itself.
        void MoveAside(string path)
        {
            if (!File.Exists(path)) return;
            string backup = Path.Combine(work, OldPrefix + Path.GetFileName(path));
            undo.Push(() =>
            {
                if (File.Exists(backup)) WaitWhileInUse(() => File.Move(backup, path));
            });
            Directory.CreateDirectory(work);
            WaitWhileInUse(() => File.Move(path, backup));
            if (File.Exists(path)) throw new IOException(path);
        }

        // A virus scan or the search index can hold a file for a moment, most often just after it was written.
        // Gives up after 1.25 seconds. File.Move never replaces a file that already exists.
        static void WaitWhileInUse(Action action)
        {
            for (int attempt = 0; ; attempt++)
            {
                try { action(); return; }
                catch (IOException error) { if (attempt == 5 || !IsInUse(error)) throw; }
                Thread.Sleep(250);
            }
        }

        internal static bool IsInUse(IOException error)
        {
            const int SharingViolation = 32, LockViolation = 33;
            int code = error.HResult & 0xFFFF;
            return code == SharingViolation || code == LockViolation;
        }

        internal void SetValue(string path, string name, object value, RegistryValueKind kind)
        {
            RememberValue(path, name);
            WriteValue(path, name, value, kind);
        }

        internal void DeleteValue(string path, string name)
        {
            if (Read(root, path, name) == null) return;
            RememberValue(path, name);
            using (RegistryKey key = root.OpenSubKey(path, true)) key.DeleteValue(name, false);
        }

        internal void DeleteKeyIfEmpty(string path)
        {
            using (RegistryKey key = root.OpenSubKey(path))
                if (key == null || key.ValueCount > 0 || key.SubKeyCount > 0) return;
            undo.Push(() => root.CreateSubKey(path).Dispose());
            root.DeleteSubKey(path, false);
        }

        internal static object Read(RegistryKey root, string path, string name)
        {
            using (RegistryKey key = root.OpenSubKey(path))
                return key == null ? null : key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        void WriteValue(string path, string name, object value, RegistryValueKind kind)
        {
            using (RegistryKey key = root.CreateSubKey(path)) key.SetValue(name, value, kind);
        }

        void RememberValue(string path, string name)
        {
            object value = Read(root, path, name);
            if (value != null)
            {
                RegistryValueKind kind;
                using (RegistryKey key = root.OpenSubKey(path)) kind = key.GetValueKind(name);
                undo.Push(() => WriteValue(path, name, value, kind));
                return;
            }
            var missing = new List<string>();
            for (string next = path; !string.IsNullOrEmpty(next) && !KeyExists(next); next = Path.GetDirectoryName(next)) missing.Add(next);
            undo.Push(() =>
            {
                using (RegistryKey key = root.OpenSubKey(path, true))
                    if (key != null) key.DeleteValue(name, false);
                foreach (string created in missing) RemoveCreatedKey(created);
            });
        }

        bool KeyExists(string path)
        {
            using (RegistryKey key = root.OpenSubKey(path)) return key != null;
        }

        void RemoveCreatedKey(string path)
        {
            using (RegistryKey key = root.OpenSubKey(path))
                if (key == null || key.ValueCount > 0 || key.SubKeyCount > 0) return;
            root.DeleteSubKey(path, false);
        }

        // Returns false when a step could not be undone. The saved files then stay in the work folder.
        internal bool Rollback()
        {
            bool restored = true;
            while (undo.Count > 0) restored &= Succeeds(undo.Pop());
            if (restored) Succeeds(() =>
            {
                RemoveWorkFolder(work);
                // Only a new program that is still running can remain. Let a later run clear it.
                if (Directory.Exists(work)) File.WriteAllText(Path.Combine(work, Marker), "1");
            });
            return restored;
        }

        internal void Commit()
        {
            undo.Clear();
            // Never treat an interrupted transaction or rollback backup as disposable.
            Succeeds(() => {
                if (Directory.Exists(work)) File.WriteAllText(Path.Combine(work, Marker), "1");
                RemoveWorkFolder(work);
            });
            // A setup that removed itself leaves its own renamed file here. Clear it on a later run.
            Succeeds(() =>
            {
                foreach (string folder in Directory.GetDirectories(workRoot, WorkPrefix + "*"))
                {
                    Guid id;
                    if (Guid.TryParseExact(Path.GetFileName(folder).Substring(WorkPrefix.Length), "N", out id) &&
                        (File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0 &&
                        File.Exists(Path.Combine(folder, Marker))) RemoveWorkFolder(folder);
                }
            });
        }

        static void RemoveWorkFolder(string folder)
        {
            if (!Directory.Exists(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return;
            foreach (string prefix in new[] { NewPrefix, OldPrefix })
                foreach (string file in new[] { Installer.SetupName, Installer.AppName, ReleaseInfo.Host + ".json" })
                    Succeeds(() => DeleteFile(Path.Combine(folder, prefix + file)));
            string marker = Path.Combine(folder, Marker);
            if (Directory.EnumerateFileSystemEntries(folder).Any(f => f != marker)) return;
            Succeeds(() => File.Delete(marker));
            Succeeds(() => Directory.Delete(folder));
        }

        static void DeleteFile(string path)
        {
            if (!File.Exists(path)) return;
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }

        static bool HasContent(string path, byte[] data)
        {
            var file = new FileInfo(path);
            return file.Exists && file.Length == data.Length && File.ReadAllBytes(path).SequenceEqual(data);
        }

        static bool Succeeds(Action action)
        {
            try { action(); return true; }
            catch (Exception) { return false; }
        }
    }
}
