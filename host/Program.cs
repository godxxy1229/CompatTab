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
                var modes = selected ? null : Profiles.Available();
                int profile = Profiles.Current;
                Profiles.Validate(profile, modes);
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
                        var pump = direct ? null : new CommandPump(action => dispatcher.BeginInvoke(action), form.Receive);
                        form.FormClosed += (sender, ev) =>
                        {
                            if (pump != null) pump.Stop();
                            Application.ExitThread();
                        };
                        form.Start(first);
                        if (pump != null)
                        {
                            var uiThread = Thread.CurrentThread;
                            var reader = new Thread(() =>
                            {
                                try { pump.Read(input); }
                                catch
                                {
                                    // EOF, invalid input or a stalled full queue ends this session.
                                    try { dispatcher.BeginInvoke(new Action(form.Close)); }
                                    catch (InvalidOperationException) { }
                                }
                                // FormClosed also stops the pump. Even when Read returns normally,
                                // a legacy control can stall while Windows disposes the viewer.
                                if (!uiThread.Join(CommandPump.UiTimeoutMs))
                                    System.Diagnostics.Process.GetCurrentProcess().Kill();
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
