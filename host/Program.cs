using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CompatTab
{
    internal static class Program
    {
        // Start can pump messages. Hold the one outstanding dispatch until it
        // returns. On disconnect, Stop invalidates that dispatch and Close replaces it.
        sealed class Startup
        {
            readonly object gate = new object();
            bool finished;
            Control dispatcher;
            Action pending;

            internal void Post(Action action)
            {
                lock (gate)
                {
                    if (!finished) { pending = action; return; }
                }
                if (dispatcher != null) dispatcher.BeginInvoke(action);
            }

            internal void Finish(Control ready)
            {
                lock (gate)
                {
                    dispatcher = ready; // null if startup failed or the viewer already closed
                    finished = true;
                    Monitor.Pulse(gate);
                }
                if (ready != null && pending != null) ready.BeginInvoke(pending);
            }

            // Only a full queue needs to wait. Until Start returns the UI cannot
            // drain it, so the normal stall timeout would be premature.
            internal void WaitUntilReady()
            {
                lock (gate)
                {
                    while (!finished) Monitor.Wait(gate);
                }
            }
        }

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
                        var startup = direct ? null : new Startup();
                        var pump = direct ? null : new CommandPump(startup.Post, form.Receive);
                        bool run = false, closed = false;
                        form.FormClosed += (sender, ev) =>
                        {
                            closed = true;
                            if (pump != null) pump.Stop();
                            if (run) Application.ExitThread();
                        };
                        if (pump != null)
                        {
                            var uiThread = Thread.CurrentThread;
                            var reader = new Thread(() =>
                            {
                                try { pump.Read(input, startup.WaitUntilReady); }
                                catch
                                {
                                    // EOF, invalid input or a stalled full queue ends this session.
                                    try { startup.Post(form.Close); }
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
                        // Start itself may close or dispose the viewer in a nested loop.
                        try
                        {
                            form.Start(first);
                            run = !closed && !form.IsDisposed;
                        }
                        finally
                        {
                            if (!run && pump != null) pump.Stop();
                            if (startup != null) startup.Finish(run ? dispatcher : null);
                        }
                        if (run) Application.Run();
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
