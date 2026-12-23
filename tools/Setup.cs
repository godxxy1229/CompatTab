using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CompatTab
{
    // CompatTab-Setup.exe installs, updates and removes CompatTab for the current Windows user.
    //
    //   (no argument)     open the setup window
    //   --install         install or update silently, with IE11 mode for CompatTab.exe
    //   --install-auto    install or update silently, without an IE mode value from this setup
    //   --uninstall       remove silently (succeeds when nothing is installed)
    //   --uninstall-ui    open the setup window and ask to remove (used by Windows Settings > Apps)
    //   --help            write the options and exit codes to standard output
    //
    // Process exit codes. Treat them as a public contract and keep existing numbers stable.
    internal enum SetupCode
    {
        Success = 0,
        Failed = 1,             // The change failed and the previous state was restored.
        Usage = 2,              // Unknown or combined arguments.
        OtherLocation = 3,      // Chrome is registered to a CompatTab in another folder.
        PackageDamaged = 4,     // The embedded CompatTab.exe is missing or invalid.
        RollbackIncomplete = 5, // The change failed and part of the previous state was not restored.
        NewerInstalled = 6,     // A newer version is installed. Nothing was changed.
        AppRunning = 7,         // The installed CompatTab.exe is in use. Nothing was changed.
        SetupBusy = 8           // Another setup of the same user is working. Nothing was changed.
    }

    internal static class SetupProgram
    {
        const string Help =
            "CompatTab-Setup.exe [--install | --install-auto | --uninstall | --uninstall-ui | --help]\r\n" +
            "\r\n" +
            "  --install       Install or update with IE11 mode\r\n" +
            "  --install-auto  Install or update without setting an IE mode\r\n" +
            "  --uninstall     Remove without a window\r\n" +
            "  --uninstall-ui  Open the window and ask to remove\r\n" +
            "\r\n" +
            "Exit codes\r\n" +
            "  0  Success\r\n" +
            "  1  Failed, previous state restored\r\n" +
            "  2  Invalid arguments\r\n" +
            "  3  Registered from another location\r\n" +
            "  4  Setup file damaged\r\n" +
            "  5  Failed, previous state only partly restored\r\n" +
            "  6  Newer version installed\r\n" +
            "  7  CompatTab is running\r\n" +
            "  8  Another setup is running";

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            string option = args.Length == 0 ? "" : args.Length == 1 ? args[0].ToLowerInvariant() : null;
            switch (option)
            {
                case "": return ShowWindow(false);
                case "--uninstall-ui": return ShowWindow(true);
                case "--install": return RunSilently(installer => installer.Install(true));
                case "--install-auto": return RunSilently(installer => installer.Install(false));
                case "--uninstall": return RunSilently(installer => installer.Uninstall());
                case "--help": Console.Out.WriteLine(Help); return (int)SetupCode.Success;
                default: Console.Error.WriteLine(Help); return (int)SetupCode.Usage;
            }
        }

        static int RunSilently(Func<Installer, SetupResult> action)
        {
            var text = new SetupText(SetupText.DetectLanguage());
            try
            {
                SetupResult result = action(new Installer(SetupTarget.ForCurrentUser()));
                string notes = text.Notes(result);
                if (notes.Length > 0) Console.Out.WriteLine(notes);
                return (int)SetupCode.Success;
            }
            catch (SetupException error)
            {
                Console.Error.WriteLine(text.Describe(error));
                return (int)error.Code;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error.Message);
                return (int)SetupCode.Failed;
            }
        }

        static int ShowWindow(bool askToRemove)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            int language = SetupText.DetectLanguage();
            try
            {
                Application.Run(new SetupForm(new Installer(SetupTarget.ForCurrentUser()), language, askToRemove));
                return (int)SetupCode.Success;
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, new SetupText(language)[SetupMessage.WindowTitle],
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return (int)SetupCode.Failed;
            }
        }
    }
}
