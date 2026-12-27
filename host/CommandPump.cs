using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace CompatTab
{
    // One pipe reader, one UI thread. Only the head has a posted callback.
    internal sealed class CommandPump
    {
        internal const int Capacity = 64;
        internal const int UiTimeoutMs = 5000;
        readonly LinkedList<Command> pending = new LinkedList<Command>();
        readonly Action<Action> post;
        readonly Action<Command> receive;
        readonly int stallMs;
        volatile bool stopped;

        internal CommandPump(Action<Action> post, Action<Command> receive, int stallMs = UiTimeoutMs)
        {
            if (stallMs <= 0) throw new ArgumentOutOfRangeException("stallMs");
            this.post = post;
            this.receive = receive;
            this.stallMs = stallMs;
        }

        internal void Read(Stream input, Action whenFull = null)
        {
            try
            {
                while (!stopped)
                {
                    Command next = Protocol.Read(input);
                    if (next.type == "open" || next.type == "hello") throw new InvalidDataException();
                    if (!Enqueue(next, whenFull)) return;
                }
            }
            finally
            {
                // Discard stale actions before the UI is asked to close.
                Stop();
            }
        }

        internal bool Enqueue(Command next, Action whenFull = null)
        {
            bool first, full;
            lock (pending)
            {
                // Hiding dismisses prompts and exits full screen. Keep every visibility
                // change, and never move a resize across a user command.
                var tail = pending.Last;
                if (tail != null && next.type == "layout" && tail.Value.type == "layout" &&
                    tail.Value.visible == next.visible)
                {
                    tail.Value = next;
                    return true;
                }
                if (pending.Count == Capacity)
                {
                    // Only this reader can refill a slot. Recheck under the lock so
                    // even a dequeue racing the timeout counts as progress.
                    Monitor.Wait(pending, stallMs);
                    if (pending.Count == Capacity)
                    {
                        Stop();
                        throw new TimeoutException();
                    }
                }
                if (stopped) return false;
                pending.AddLast(next);
                first = pending.Count == 1;
                full = pending.Count == Capacity;
            }
            // Startup may block the reader here. FormClosed must still be able to Stop.
            try
            {
                if (first) post(Dispatch);
                if (full && whenFull != null) whenFull();
            }
            catch { Stop(); throw; }
            return true;
        }

        void Dispatch()
        {
            Command next;
            bool more;
            lock (pending)
            {
                if (stopped) return;
                next = pending.First.Value;
                if (pending.Count == Capacity) Monitor.Pulse(pending);
                pending.RemoveFirst();
                more = pending.Count != 0;
            }
            try
            {
                // Receive can open a modal dialog. Its nested loop must still get
                // layout and denyPopups, even if they were already queued.
                if (more) post(Dispatch);
                // The reader can reach EOF while the UI callback is being posted.
                // Drop the dequeued action too if shutdown is already observable.
                if (!stopped) receive(next);
            }
            catch { Stop(); throw; }
        }

        internal void Stop()
        {
            lock (pending)
            {
                stopped = true;
                pending.Clear();
                Monitor.Pulse(pending);
            }
        }
    }
}
