using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CompatTab
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool selected = args.Length == 1 && args[0] == "--selected-window";
            bool direct = selected || args.Length == 0 || (args.Length == 1 && args[0] == "--window");
            if (!direct && args[0] != Protocol.Origin) return 2;
            try
            {
                var modes = Profiles.Available();
                int profile = Profiles.Current;
                if (profile != 0 && Array.IndexOf(modes, profile) < 0)
                    throw new InvalidOperationException();
                Stream input = direct && !selected ? null : Console.OpenStandardInput();
                Command first = null;
                if (input != null)
                {
                    first = Protocol.Read(input);
                    if (first.type != "hello") return 2;
                    Strings.SetLanguage(first.locale);
                    if (!direct) Protocol.Send(new { type = "hello", version = ReleaseInfo.Version,
                        protocol = ReleaseInfo.Protocol, navigation = 1, modes, profile });
                    try { first = Protocol.Read(input); }
                    catch (EndOfStreamException) { return 0; }
                    if (first.type != "open") return 2;
                }
                try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
                catch (EntryPointNotFoundException) { }
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                int choice = profile;
                var uri = first == null ? Launcher.Prompt(modes, ref choice) : first.target;
                if (uri == null) return 0;
                if (choice != profile)
                {
                    Profiles.Launch(choice, uri);
                    return 0;
                }
                using (var form = new Viewer(WindowFinder.Parent(args), direct, uri))
                {
                    // Use a separate dispatcher: ShowInTaskbar can recreate the form HWND.
                    using (var dispatcher = new Control())
                    {
                        dispatcher.CreateControl();
                        form.FormClosed += (sender, ev) => Application.ExitThread();
                        form.Start(first);
                        if (!direct)
                        {
                            var uiThread = Thread.CurrentThread;
                            var reader = new Thread(() =>
                            {
                                try
                                {
                                    while (true)
                                    {
                                        Command next = Protocol.Read(input);
                                        if (next.type == "open" || next.type == "hello") throw new InvalidDataException();
                                        dispatcher.BeginInvoke(new Action(() => form.Receive(next)));
                                    }
                                }
                                catch
                                {
                                    // Closing the tab, a broken pipe, or malformed input ends this session.
                                    try { dispatcher.BeginInvoke(new Action(form.Close)); }
                                    catch (InvalidOperationException) { }
                                    // Some legacy controls block the UI thread on shutdown.
                                    // Only terminate our own tab's process, after its pipe has closed.
                                    if (!uiThread.Join(5000)) System.Diagnostics.Process.GetCurrentProcess().Kill();
                                }
                            });
                            reader.IsBackground = true;
                            reader.Start();
                        }
                        Application.Run();
                    }
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (direct) MessageBox.Show(Strings.Error, "CompatTab");
                else try { Protocol.Send(new { type = "error", reason = ex is UriFormatException ? "address" : "host" }); } catch (IOException) { }
                return 1;
            }
        }
    }
}
