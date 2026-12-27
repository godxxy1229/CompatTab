// Compile with /noconfig and /main:CompatTab.StartupCheck. No WinForms reference.
// Exercise Program.Main, Protocol and CommandPump with a real reader and a manual UI queue.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using CompatTab;
using Worker = System.Threading.Thread;

namespace System.Windows.Forms
{
    enum UnhandledExceptionMode { ThrowException }
    static class Application
    {
        public static void SetUnhandledExceptionMode(UnhandledExceptionMode mode) { }
        public static void EnableVisualStyles() { }
        public static void SetCompatibleTextRenderingDefault(bool value) { }
        public static void Run() { StartupCheck.Test.Run(); }
        public static void ExitThread() { StartupCheck.Test.Exits++; }
    }
    sealed class Control : IDisposable
    {
        public void CreateControl() { }
        public void BeginInvoke(Action action) { StartupCheck.Test.Posts.Enqueue(action); }
        public void Dispose() { StartupCheck.Test.DrainOnDispose(); }
    }
    static class MessageBox
    {
        public static void Show(string text, string title) { throw new Exception("Unexpected dialog"); }
    }
}

namespace CompatTab
{
    static class ReleaseInfo { public const string Origin = "test", Version = "test"; public const int Protocol = 1; }
    static class Native { public static void SetProcessDpiAwarenessContext(IntPtr p) { } }
    static class Strings { public const string Error = ""; public static void SetLanguage(string s) { } }
    static class WindowFinder { public static IntPtr Parent(string[] args) { return IntPtr.Zero; } }
    static class Launcher { public static Uri Prompt(int[] modes, ref int choice) { return StartupCheck.Home; } }
    static class Profiles
    {
        public const int Current = 0;
        public static int[] Available() { return new int[0]; }
        public static void Validate(int p, int[] modes) { }
        public static void Launch(int p, Uri u) { throw new Exception("Unexpected launch"); }
    }
    static class Console
    {
        public static Stream OpenStandardInput() { return StartupCheck.Test; }
        public static Stream OpenStandardOutput() { return Stream.Null; }
    }

    // Observe the existing Join without waiting for the test thread or killing the process.
    sealed class Thread
    {
        public static readonly Thread CurrentThread = new Thread(null);
        readonly ThreadStart start;
        public bool IsBackground;
        public Thread(ThreadStart start) { this.start = start; }
        public void Start()
        {
            var test = StartupCheck.Test;
            if (!IsBackground || test.Reader != null) throw new Exception("Expected one background reader");
            test.Reader = new Worker(start) { IsBackground = true };
            test.Reader.Start();
        }
        public bool Join(int ms)
        {
            StartupCheck.Test.Timeout = ms;
            StartupCheck.Test.Joined.Set();
            return true;
        }
    }

    sealed class Viewer : IDisposable
    {
        public Viewer(IntPtr parent, bool direct, Uri home) { StartupCheck.Test.Form = this; }
        public event EventHandler FormClosed;
        public bool IsDisposed { get; private set; }
        public void Start(Command first) { StartupCheck.Test.Start(); }
        public void Receive(Command cmd)
        {
            var test = StartupCheck.Test;
            test.Events.Add(cmd.type == "layout" ? "layout" + cmd.width : cmd.type);
            if (cmd.type == "reload") { test.Drain(); test.Events.Add("return"); }
        }
        public void Close()
        {
            StartupCheck.Test.Events.Add("close");
            FormClosed(this, EventArgs.Empty);
            Dispose();
        }
        public void Dispose() { IsDisposed = true; }
    }

    sealed class StartupCheck : MemoryStream
    {
        internal static readonly Uri Home = new Uri("https://example.invalid/");
        internal static StartupCheck Test;
        internal readonly ConcurrentQueue<Action> Posts = new ConcurrentQueue<Action>();
        internal readonly List<string> Events = new List<string>();
        internal readonly ManualResetEvent Joined = new ManualResetEvent(false);
        readonly ManualResetEvent waiting = new ManualResetEvent(false), eof = new ManualResetEvent(false);
        internal Worker Reader;
        internal Viewer Form;
        internal int Timeout, Exits;
        readonly string scenario;
        readonly ManualResetEvent resume = new ManualResetEvent(false);
        readonly long full, pause;
        bool started, ran;
        string failure;

        StartupCheck(string name, int layouts = 0)
        {
            scenario = name;
            var hello = new { type = "hello", locale = "ko" };
            var open = new { type = "open", url = Home.AbsoluteUri, confirmed = true, navigation = 1,
                width = 900, height = 700, visible = true, bar = 48 };
            Protocol.Write(this, hello);
            if (name != "probe") Protocol.Write(this, open);
            if (name == "late") pause = Position;
            if (layouts != 0)
            {
                // Same-visibility resizes occupy one slot, even across the capacity boundary.
                for (int i = 0; i < layouts; i++)
                    Protocol.Write(this, new { type = "layout", width = 800 + i, height = 700, visible = true, bar = 48 });
                eof.Set();
            }
            else if (name == "capacity")
            {
                for (int i = 0; i < CommandPump.Capacity; i++) Protocol.Write(this, new { type = "focus" });
                full = Position;
                Protocol.Write(this, new { type = "focus" });
            }
            else if (name != "eof" && name != "probe" && !Direct)
            {
                Protocol.Write(this, new { type = "reload" });
                foreach (int n in new[] { 710, 720, 730, 740 })
                    Protocol.Write(this, new { type = "layout", width = n, height = 700, visible = n < 730, bar = 48 });
                Protocol.Write(this, new { type = "denyPopups" });
                Protocol.Write(this, new { type = "detach" });
                if (name == "hello") Protocol.Write(this, hello);
                if (name == "open") Protocol.Write(this, open);
            }
            if (name == "probe" || name == "eof" || name == "queued" || name == "hello" || name == "open") eof.Set();
            Position = 0;
        }

        bool Direct { get { return scenario == "--window" || scenario == "--selected-window"; } }

        public override int Read(byte[] data, int offset, int count)
        {
            if (pause != 0 && Position == pause)
            {
                waiting.Set();
                if (!resume.WaitOne(6000)) failure = "Delayed command not released";
            }
            if (Position == Length)
            {
                waiting.Set();
                if (!eof.WaitOne(6000)) failure = "Reader not released";
            }
            int n = base.Read(data, offset, count);
            if (full != 0 && Position == full) waiting.Set();
            return n;
        }

        void Check(bool ok, string reason)
        {
            if (!ok) throw new Exception(scenario + ": " + (failure = reason));
        }

        internal void Drain()
        {
            Action action;
            while (Posts.TryDequeue(out action)) action();
        }

        internal void Start()
        {
            if (!Direct)
            {
                Check(Reader != null, "Missing startup reader");
                if (eof.WaitOne(0))
                {
                    Check(Joined.WaitOne(3000) && Timeout == CommandPump.UiTimeoutMs, "Missed disconnect during Start");
                    if (scenario != "hello" && scenario != "open") Check(waiting.WaitOne(0), "Stopped before EOF");
                }
                else
                {
                    Check(waiting.WaitOne(3000), "Reader did not reach the input barrier");
                    if (full != 0)
                    {
                        Check(SpinWait.SpinUntil(() => (Reader.ThreadState & ThreadState.WaitSleepJoin) != 0, 3000)
                            && Position == full, "Started the full-queue timeout during Start");
                    }
                    waiting.Reset();
                    Check(!Joined.WaitOne(0), "Live connection ended");
                }
            }
            Drain(); // A legacy control pumps the UI before Start returns.
            Check(Events.Count == 0, "Reentrant command or close");
            if (scenario == "failed") throw new InvalidOperationException();
            if (scenario == "closed") Form.Close();
            if (scenario == "disposed") Form.Dispose();
            started = true;
        }

        internal void Run()
        {
            ran = true;
            Check(started && !Form.IsDisposed, "Loop entered without a live viewer");
            if (Direct) { Form.Close(); return; }
            if (pause != 0)
            {
                // The first post-open Protocol.Read spans the return from Start.
                resume.Set();
                Check(waiting.WaitOne(3000), "Delayed input did not reach the queue");
            }
            Drain();
            if (full != 0)
            {
                Check(waiting.WaitOne(3000), "Reader did not resume");
                Drain();
                Check(Events.Count == CommandPump.Capacity + 1 && Events.TrueForAll(e => e == "focus"), "Lost commands");
            }
            eof.Set();
            Check(Joined.WaitOne(3000), "Disconnect did not reach Join");
            Drain();
        }

        internal void DrainOnDispose()
        {
            // EOF can also arrive after a failed Start, while the dispatcher is being disposed.
            if (Reader == null || ran) return;
            eof.Set();
            Check(Joined.WaitOne(3000), "Reader stuck at disposal");
            Drain();
        }

        void Verify()
        {
            Test = this;
            var main = typeof(Program).GetMethod("Main", BindingFlags.NonPublic | BindingFlags.Static);
            string arg = Direct ? scenario : Protocol.Origin;
            int code = (int)main.Invoke(null, new object[] { new[] { arg } });
            resume.Set();
            eof.Set();
            if (Reader != null) Check(Reader.Join(3000), "Reader still active");
            if (failure != null) throw new Exception(scenario + ": " + failure);
            Check(code == (scenario == "failed" ? 1 : 0), "Wrong exit code");
            Check((Reader == null) == (Direct || scenario == "probe"), "Unexpected reader lifetime");
            bool run = scenario != "probe" && scenario != "failed" && scenario != "closed" && scenario != "disposed";
            Check(ran == run && Exits == (run ? 1 : 0) && Posts.IsEmpty, "Wrong message loop lifetime");
            if (scenario == "capacity") Check(Events.Count == CommandPump.Capacity + 2, "Missing close");
            else
            {
                string expected = scenario == "live" || scenario == "late" ? "reload,layout720,layout740,denyPopups,detach,return,close" :
                    run || scenario == "closed" ? "close" : "";
                Check(String.Join(",", Events) == expected, "Wrong order or stale callback");
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { resume.Dispose(); waiting.Dispose(); eof.Dispose(); Joined.Dispose(); }
            base.Dispose(disposing);
        }

        static int Main()
        {
            try
            {
                foreach (string name in new[] { "live", "late", "eof", "queued", "hello", "open", "capacity",
                    "closed", "disposed", "failed", "probe", "--window", "--selected-window" })
                    using (var test = new StartupCheck(name)) test.Verify();
                foreach (int count in new[] { CommandPump.Capacity, CommandPump.Capacity + 1, 1000 })
                    using (var test = new StartupCheck("resize-eof-" + count, count)) test.Verify();
                System.Console.WriteLine("PASS startup, nested dispatch, EOF after resize bursts, invalid commands, capacity, disposal and direct launch");
                return 0;
            }
            catch (Exception ex) { System.Console.Error.WriteLine(ex); return 1; }
        }
    }
}
