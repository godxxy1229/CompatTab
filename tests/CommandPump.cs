using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CompatTab;

// Use a manual UI queue so the reader can run ahead without creating a window.
internal static class CommandPumpCheck
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static Command Layout(bool visible, int width)
    {
        return new Command { type = "layout", visible = visible, width = width, height = 720, bar = 60 };
    }

    static void Order()
    {
        var ui = new Queue<Action>();
        var received = new List<Command>();
        var pump = new CommandPump(ui.Enqueue, received.Add);
        var expected = new List<Command> { Layout(true, 1200), Layout(false, 1100), Layout(true, 1000) };
        foreach (string type in new[] { "back", "forward", "reload", "allowPopups", "denyPopups",
            "fullscreen", "detach", "focus" })
        {
            expected.Add(new Command { type = type });
            expected.Add(Layout(true, 1300));
        }
        var reader = new Thread(() =>
        {
            foreach (var cmd in expected)
            {
                if (cmd.type == "layout")
                    for (int i = 0; i < 1000; i++) pump.Enqueue(Layout(cmd.visible, 800 + i));
                pump.Enqueue(cmd);
            }
        }) { IsBackground = true };
        reader.Start();
        Check(reader.Join(3000), "Resize burst blocked the reader");
        foreach (var cmd in expected)
        {
            Check(ui.Count == 1, "Only one callback should be pending");
            ui.Dequeue()();
            Check(received[received.Count - 1] == cmd, "Lost command or stale layout at " + cmd.type);
        }
        Check(ui.Count == 0 && received.Count == expected.Count, "Extra dispatch");
    }

    static void ModalLoop()
    {
        var ui = new Queue<Action>();
        var events = new List<string>();
        var pump = new CommandPump(ui.Enqueue, cmd =>
        {
            events.Add(cmd.type);
            if (cmd.type != "reload") return;
            while (ui.Count != 0) ui.Dequeue()();
            events.Add("return");
        });
        pump.Enqueue(new Command { type = "reload" });
        pump.Enqueue(Layout(false, 900));
        pump.Enqueue(new Command { type = "denyPopups" });
        ui.Dequeue()();
        Check(String.Join(",", events) == "reload,layout,denyPopups,return", "Modal loop starved");
        pump.Enqueue(Layout(true, 900));
        Check(ui.Count == 1, "Missed wakeup after draining");
        ui.Dequeue()();
    }

    static void WaitAtCapacity(Thread reader)
    {
        Check(SpinWait.SpinUntil(() => (reader.ThreadState & ThreadState.WaitSleepJoin) != 0, 3000),
            "Reader did not wait at capacity");
    }

    static void FullQueue(bool stop)
    {
        const int total = CommandPump.Capacity * 8;
        using (var ui = new BlockingCollection<Action>())
        {
            var received = new List<Command>();
            var pump = new CommandPump(ui.Add, received.Add);
            int sent = 0;
            var reader = new Thread(() =>
            {
                for (; sent < total; sent++)
                {
                    bool visible = sent % 2 == 0;
                    // Even at capacity, a same-visibility resize can replace the tail.
                    if (sent == CommandPump.Capacity - 1) pump.Enqueue(Layout(visible, 500));
                    if (!pump.Enqueue(Layout(visible, 800 + sent))) return;
                }
            }) { IsBackground = true };
            reader.Start();
            WaitAtCapacity(reader);
            if (stop) pump.Stop();
            for (int i = 0; i < (stop ? 1 : total); i++)
            {
                Action dispatch;
                Check(ui.TryTake(out dispatch, 3000), "Missed UI wakeup");
                dispatch();
                if (!stop) Check(received[i].width == 800 + i, "Lost visibility transition");
            }
            Check(reader.Join(3000) && sent == (stop ? CommandPump.Capacity : total), "Reader did not resume or stop");
            Check(ui.Count == 0, "Unexpected pending callback");
            if (stop) Check(received.Count == 0 && !pump.Enqueue(Layout(true, 900)), "Work survived shutdown");
        }
    }

    static void StalledReader()
    {
        var ui = new Queue<Action>();
        int delivered = 0;
        var pump = new CommandPump(ui.Enqueue, cmd => delivered++, 25);
        using (var input = new MemoryStream())
        {
            // EOF is just beyond the command that needs a free slot. Never run the UI.
            for (int i = 0; i <= CommandPump.Capacity; i++)
                Protocol.Write(input, new { type = "back" });
            input.Position = 0;
            Exception failure = null;
            var reader = new Thread(() =>
            {
                try { pump.Read(input); }
                catch (Exception ex) { failure = ex; }
            }) { IsBackground = true };
            reader.Start();
            Check(reader.Join(3000) && failure is TimeoutException && input.Position == input.Length,
                "Stalled reader did not signal a timeout before EOF");
        }
        ui.Dequeue()();
        Check(delivered == 0 && ui.Count == 0 && !pump.Enqueue(Layout(true, 900)), "Work survived timeout");
    }

    static void FailedDispatch()
    {
        Action first = null;
        int delivered = 0;
        var pump = new CommandPump(action =>
        {
            if (first != null) throw new InvalidOperationException();
            first = action;
        }, cmd => delivered++);
        var next = new Command { type = "back" };
        for (int i = 0; i < CommandPump.Capacity; i++) pump.Enqueue(next);
        // The reader can refill at most one slot before posting the next callback fails.
        bool accepted = true;
        var reader = new Thread(() => { accepted = pump.Enqueue(next) && pump.Enqueue(next); }) { IsBackground = true };
        reader.Start();
        WaitAtCapacity(reader);
        bool failed = false;
        try { first(); }
        catch (InvalidOperationException) { failed = true; }
        Check(failed && reader.Join(3000) && !accepted && delivered == 0 && !pump.Enqueue(next),
            "Failed post left the reader or queue active");
    }

    static void ShutdownDuringPost()
    {
        CommandPump pump = null;
        pump = new CommandPump(action => pump.Stop(), cmd => { throw new Exception("Late delivery"); });
        using (var input = new MemoryStream())
        {
            Protocol.Write(input, new { type = "focus" });
            long first = input.Position;
            Protocol.Write(input, new { type = "reload" });
            input.Position = 0;
            pump.Read(input);
            Check(input.Position == first, "Started another read after shutdown");
        }
    }

    static void ShutdownDuringRepost()
    {
        var ui = new Queue<Action>();
        int posts = 0, delivered = 0;
        CommandPump pump = null;
        pump = new CommandPump(action =>
        {
            ui.Enqueue(action);
            // Simulate the reader reaching EOF while Dispatch posts the next callback.
            if (++posts == 2) pump.Stop();
        }, cmd => delivered++);
        pump.Enqueue(new Command { type = "allowPopups" });
        pump.Enqueue(Layout(false, 900));
        while (ui.Count != 0) ui.Dequeue()();
        Check(posts == 2 && delivered == 0, "Delivered a command after shutdown during repost");
    }

    static void Disconnect(object unexpected)
    {
        var ui = new Queue<Action>();
        var received = new List<Command>();
        var pump = new CommandPump(ui.Enqueue, received.Add);
        using (var input = new MemoryStream())
        {
            Protocol.Write(input, new { type = "reload" });
            if (unexpected != null) Protocol.Write(input, unexpected);
            input.Position = 0;
            bool ended = false;
            try { pump.Read(input); }
            catch (EndOfStreamException) { ended = unexpected == null; }
            catch (InvalidDataException) { ended = unexpected != null; }
            Check(ended && ui.Count == 1, "Unexpected session end");
        }
        ui.Dequeue()();
        Check(received.Count == 0 && ui.Count == 0, "Stale command after disconnect");
    }

    public static int Main()
    {
        try
        {
            Order();
            ModalLoop();
            FullQueue(false);
            FullQueue(true);
            StalledReader();
            FailedDispatch();
            ShutdownDuringPost();
            ShutdownDuringRepost();
            Disconnect(null);
            Disconnect(new { type = "hello", locale = "ko" });
            Disconnect(new { type = "open", url = "https://office/", confirmed = true,
                visible = true, width = 1200, height = 680, bar = 56 });
            Console.WriteLine("PASS order, layout bursts, visibility, modal loop, capacity, timeout, failed post, shutdown and EOF");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}
