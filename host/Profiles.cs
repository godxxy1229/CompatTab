using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace CompatTab
{
    // MSHTML reads emulation settings by executable name. The installer writes
    // them once. No tab writes a shared "currently selected" value.
    internal static class Profiles
    {
        const string EmulationKey = @"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION";
        const string Hosts = @"Software\Google\Chrome\NativeMessagingHosts\";
        static readonly string Image = Assembly.GetExecutingAssembly().Location;
        static readonly string Folder = Path.GetDirectoryName(Image);
        internal static readonly int Current = Identify(Path.GetFileName(Image));

        internal static int Identify(string name)
        {
            foreach (int n in ModeProfiles.Modes)
                if (String.Equals(name, ModeProfiles.FileName(n), StringComparison.OrdinalIgnoreCase)) return n;
            return 0;
        }

        internal static int[] Available()
        {
            return Available(Registry.CurrentUser, Folder);
        }

        internal static int[] Available(RegistryKey user, string folder)
        {
            var ready = new List<int>();
            try
            {
                using (var values = user.OpenSubKey(EmulationKey))
                {
                    if (values == null) return ready.ToArray();
                    foreach (int n in ModeProfiles.Modes)
                    {
                        string file = ModeProfiles.FileName(n), host = ModeProfiles.HostName(n);
                        if (!Object.Equals(values.GetValue(file), ModeProfiles.Emulation(n)) ||
                            !File.Exists(Path.Combine(folder, file))) continue;
                        string manifest = Path.Combine(folder, host + ".json");
                        using (var registration = user.OpenSubKey(Hosts + host))
                            if (registration != null && File.Exists(manifest) &&
                                String.Equals(registration.GetValue("") as string, manifest, StringComparison.OrdinalIgnoreCase))
                                ready.Add(n);
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            return ready.ToArray();
        }

        // Standalone mode hands off only to an identical copy in the same
        // directory. Never put an address in process arguments or a settings file.
        internal static void Launch(int profile, Uri address)
        {
            if (profile != 0 && Array.IndexOf(Available(), profile) < 0) throw new InvalidOperationException();
            string path = Path.Combine(Folder, profile == 0 ? "CompatTab.exe" : ModeProfiles.FileName(profile));
            using (var file = File.OpenRead(path))
            {
                byte[] original = File.ReadAllBytes(Image);
                if (file.Length != original.Length) throw new InvalidDataException();
                for (int i = 0; i < original.Length; ++i)
                    if (file.ReadByte() != original[i]) throw new InvalidDataException();
                var start = new ProcessStartInfo(path, "--selected-window") {
                    WorkingDirectory = Folder, UseShellExecute = false, RedirectStandardInput = true,
                    CreateNoWindow = true
                };
                using (var child = Process.Start(start))
                using (var output = child.StandardInput.BaseStream)
                    WriteSelection(output, address);
            }
        }

        internal static void WriteSelection(Stream output, Uri address)
        {
            Protocol.Write(output, new { type = "hello", locale = Strings.Codes[Strings.Index] });
            Protocol.Write(output, new { type = "open", url = address.OriginalString, confirmed = true,
                visible = true, width = 0, height = 0, bar = 1 });
        }
    }
}
