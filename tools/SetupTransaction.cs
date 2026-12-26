using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace CompatTab
{
    // Records how to undo each file and registry change before making it.
    internal sealed class SetupTransaction
    {
        const string WorkPrefix = "CompatTab-Setup-", NewPrefix = "new-", OldPrefix = "old-", Marker = "committed";

        readonly RegistryKey root;
        readonly string workRoot, work;
        readonly Stack<Action> undo = new Stack<Action>();
        readonly Dictionary<string, ViewerFile> apps = new Dictionary<string, ViewerFile>(StringComparer.OrdinalIgnoreCase);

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

        // The lock follows a file across renames. Check its name without opening a second reader.
        [StructLayout(LayoutKind.Sequential)]
        struct FileIdentity
        {
            // BY_HANDLE_FILE_INFORMATION
            uint attributes;
            System.Runtime.InteropServices.ComTypes.FILETIME created, accessed, modified;
            uint volume, sizeHigh, sizeLow, links, indexHigh, indexLow;

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            static extern SafeFileHandle CreateFile(string path, uint access, FileShare share,
                IntPtr security, FileMode mode, uint flags, IntPtr template);

            [DllImport("kernel32.dll", SetLastError = true)]
            static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileIdentity info);

            internal static FileIdentity At(string path)
            {
                using (var file = CreateFile(path, 0, FileShare.ReadWrite | FileShare.Delete,
                    IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero))
                    return Read(file, path);
            }

            internal static FileIdentity Read(SafeFileHandle file, string path)
            {
                FileIdentity id;
                if (file.IsInvalid || !GetFileInformationByHandle(file, out id))
                    throw new IOException(path, Marshal.GetHRForLastWin32Error());
                if ((id.indexHigh | id.indexLow) == 0) throw new IOException(path);
                return id;
            }

            internal bool Same(FileIdentity other)
            {
                return volume == other.volume && indexHigh == other.indexHigh && indexLow == other.indexLow;
            }

            // Attributes are shared by all hard links. Count only names setup is about to discard.
            internal bool CanClearReadOnly(IEnumerable<string> workFiles)
            {
                if (links == 1) return true;
                if (workFiles == null) return false;
                uint owned = 0;
                foreach (string path in workFiles)
                    if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0 &&
                        Same(At(path))) owned++;
                return owned == links;
            }

            internal void Require(string path)
            {
                if (!Same(At(path))) throw new IOException(path);
            }
        }

        sealed class ViewerFile
        {
            internal FileIdentity Id;
            internal FileStream Stream;
        }

        // Keep the original identities through lock retries. Hard links share a lock, not a backup name.
        internal void RememberApp(string path)
        {
            FileIdentity id = FileIdentity.At(path);
            ViewerFile same = apps.Values.FirstOrDefault(app => app.Id.Same(id));
            apps.Add(path, same ?? new ViewerFile { Id = id });
        }

        // Keep the existing viewer files closed to new readers until the changes are done.
        // FileShare.Delete still permits moving them to and from the backup folder.
        internal void LockApp(string path)
        {
            if (!apps.ContainsKey(path)) RememberApp(path);
            ViewerFile app = apps[path];
            if (app.Stream != null)
            {
                app.Id.Require(path);
                return;
            }
            FileStream file;
            try { file = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Delete); }
            catch (UnauthorizedAccessException)
            {
                // Read-only copies can be replaced too. Still check for readers and block new launches.
                file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Delete);
            }
            try
            {
                if (!app.Id.Same(FileIdentity.Read(file.SafeFileHandle, path))) throw new IOException(path);
                app.Stream = file;
            }
            catch { file.Dispose(); throw; }
        }

        internal void UnlockApps()
        {
            foreach (ViewerFile app in apps.Values)
            {
                if (app.Stream == null) continue;
                app.Stream.Dispose();
                app.Stream = null;
            }
        }

        internal void WriteApp(string path, byte[] data)
        {
            ViewerFile app;
            bool replace = apps.TryGetValue(path, out app);
            if (replace && HasContent(app.Stream, data))
            {
                app.Id.Require(path);
                return;
            }
            // If a viewer path was absent at the check, never move aside a file that appeared later.
            StageFile(path, data, replace);
        }

        internal void WriteFile(string path, byte[] data)
        {
            // Also covers the installed setup copy, which cannot replace itself while it runs.
            if (!HasContentForWrite(path, data)) StageFile(path, data, true);
        }

        // Retry only the comparison. Status checks stay immediate and rollback has its own retry.
        static bool HasContentForWrite(string path, byte[] data)
        {
            bool matches = false;
            WaitWhileInUse(() => matches = HasContent(path, data));
            return matches;
        }

        void StageFile(string path, byte[] data, bool replace)
        {
            Directory.CreateDirectory(work);
            string staged = Path.Combine(work, NewPrefix + Path.GetFileName(path));
            FileIdentity written;
            using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(data, 0, data.Length);
                output.Flush(true);
                written = FileIdentity.Read(output.SafeFileHandle, staged);
            }
            if (!HasContentForWrite(staged, data)) throw new IOException(Path.GetFileName(path));
            if (replace) RemoveFile(path);
            undo.Push(() => WaitWhileInUse(() =>
            {
                // A different file can have identical bytes, or our file can have been edited.
                if (File.Exists(staged) || !HasContent(path, data)) return;
                written.Require(path);
                // An open viewer tab can start the new program at once. It can then only be renamed.
                if (!Succeeds(() => DeleteFile(path))) File.Move(path, staged);
            }));
            WaitWhileInUse(() => File.Move(staged, path));
        }

        // Renaming works even for a running program, so the installed setup can remove itself.
        internal void RemoveFile(string path)
        {
            ViewerFile app;
            if (!apps.TryGetValue(path, out app) && !File.Exists(path)) return;
            string backup = Path.Combine(work, OldPrefix + Path.GetFileName(path));
            undo.Push(() =>
            {
                if (File.Exists(backup)) WaitWhileInUse(() => File.Move(backup, path));
            });
            Directory.CreateDirectory(work);
            WaitWhileInUse(() =>
            {
                if (app != null) app.Id.Require(path);
                File.Move(path, backup);
            });
            // If the name changed between the check and the move, restore what we moved.
            if (app != null) app.Id.Require(backup);
            if (File.Exists(path)) throw new IOException(path);
        }

        // A virus scan or the search index can hold a file for a moment, most often just after it was written.
        // Gives up after 1.25 seconds. File.Move never replaces a file that already exists.
        internal static void WaitWhileInUse(Action action)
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
            if (!RememberExistingValue(path, name)) RememberNewValue(path, name);
            WriteValue(path, name, value, kind);
        }

        internal void DeleteValue(string path, string name)
        {
            if (!RememberExistingValue(path, name)) return;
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
            using (RegistryKey key = root.OpenSubKey(path)) return Read(key, name);
        }

        static object Read(RegistryKey key, string name)
        {
            return key == null ? null : key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        void WriteValue(string path, string name, object value, RegistryValueKind kind)
        {
            using (RegistryKey key = root.CreateSubKey(path)) key.SetValue(name, value, kind);
        }

        // Capture the unexpanded value and its kind on the same handle before the change.
        bool RememberExistingValue(string path, string name)
        {
            using (RegistryKey key = root.OpenSubKey(path))
            {
                object value = Read(key, name);
                if (value == null) return false;
                RegistryValueKind kind = key.GetValueKind(name);
                undo.Push(() => WriteValue(path, name, value, kind));
                return true;
            }
        }

        void RememberNewValue(string path, string name)
        {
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
            var files = from prefix in new[] { NewPrefix, OldPrefix }
                        from file in Installer.FileNames
                        select Path.Combine(folder, prefix + file);
            foreach (string path in files) Succeeds(() => DeleteFile(path, files));
            string marker = Path.Combine(folder, Marker);
            if (Directory.EnumerateFileSystemEntries(folder).Any(f => f != marker)) return;
            Succeeds(() => File.Delete(marker));
            Succeeds(() => Directory.Delete(folder));
        }

        static void DeleteFile(string path, IEnumerable<string> workFiles = null)
        {
            if (!File.Exists(path)) return;
            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0) return;
            if ((attributes & FileAttributes.ReadOnly) != 0)
            {
                // Defer cleanup like a busy file if another name must keep its attributes.
                if (!FileIdentity.At(path).CanClearReadOnly(workFiles)) throw new IOException(path);
                File.SetAttributes(path, FileAttributes.Normal);
            }
            File.Delete(path);
        }

        internal static bool HasContent(string path, byte[] data)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length != data.Length) return false;
            using (FileStream input = file.OpenRead()) return HasContent(input, data);
        }

        static bool HasContent(FileStream input, byte[] data)
        {
            if (input.Length != data.Length) return false;
            // More than one profile can refer to the same locked file.
            if (input.Position != 0) input.Position = 0;
            // Check each profile without allocating another full copy of the viewer.
            var buffer = new byte[Math.Min(data.Length, 32 * 1024)];
            int offset = 0;
            while (offset < data.Length)
            {
                int count = input.Read(buffer, 0, Math.Min(buffer.Length, data.Length - offset));
                if (count == 0) return false;
                for (int i = 0; i < count; i++)
                    if (buffer[i] != data[offset + i]) return false;
                offset += count;
            }
            return true;
        }

        static bool Succeeds(Action action)
        {
            try { action(); return true; }
            catch (Exception) { return false; }
        }
    }
}
