using System;
using System.Collections.Generic;
using System.Threading;
using System.Text.RegularExpressions;

namespace KrumitAccess
{
    internal interface IVoice : IDisposable
    {
        string Name { get; }
        void Say(string text, bool interrupt);
        void Stop();
    }

    // Only this worker touches the native context. A slow reader can't stall Unity.
    internal sealed class Speech : IDisposable
    {
        // Expand on the speech worker so native text, sprite labels and replays
        // all reach the synthesizer with the same pronunciation.
        static readonly Regex health = new Regex(@"(?<![\p{L}\d_])(?:(\d+)\s*)?h\.?p(?![\p{L}_])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string Pronounce(string text) => health.Replace(text, match => {
            string amount = match.Groups[1].Value;
            return amount.Length == 0 ? "hit points" : amount == "1" ? "1 hit point" : amount + " hit points";
        });

        readonly Queue<Message> pending = new Queue<Message>();
        readonly Func<IVoice> open;
        readonly Action<string> report;
        readonly Thread worker;
        bool closing;

        readonly struct Message
        {
            public readonly string Text;
            public readonly bool Interrupt;
            public Message(string text, bool interrupt) { Text = text; Interrupt = interrupt; }
        }

        public Speech(Func<IVoice> open, Action<string> report)
        {
            this.open = open;
            this.report = report;
            worker = new Thread(Run) { IsBackground = true, Name = "Krumit Prism" };
            worker.Start();
        }

        public void Say(string text, bool interrupt)
        {
            lock (pending)
            {
                if (closing) return;
                if (interrupt) pending.Clear();
                // Keep the most recent results if a backend has stopped responding.
                if (pending.Count >= 16) pending.Dequeue();
                pending.Enqueue(new Message(text, interrupt));
                Monitor.Pulse(pending);
            }
        }

        public void Stop() => Say(null, true);

        void Run()
        {
            try
            {
                using (var output = open())
                {
                    report("Prism backend " + output.Name);
                    bool verified = false;
                    while (true)
                    {
                        Message next;
                        lock (pending)
                        {
                            while (!closing && pending.Count == 0) Monitor.Wait(pending);
                            if (closing) return;
                            next = pending.Dequeue();
                        }
                        if (next.Text == null) { output.Stop(); continue; }
                        output.Say(Pronounce(next.Text), next.Interrupt);
                        if (!verified)
                        {
                            verified = true;
                            report("Prism accepted first announcement via " + output.Name);
                        }
                    }
                }
            }
            catch (Exception ex) { report("Prism failed. F2 to reconnect. " + ex); }
        }

        public void Dispose()
        {
            lock (pending)
            {
                closing = true;
                pending.Clear();
                Monitor.Pulse(pending);
            }
            // No join on the input thread. The worker releases its own DLL reference.
        }
    }
}
