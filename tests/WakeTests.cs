using System;
using System.IO;
using System.Speech.Synthesis;
using System.Threading;

public static class WakeTests
{
    sealed class CancelWave : MemoryStream
    {
        readonly CancellationTokenSource source;
        public CancelWave(CancellationTokenSource token) { source = token; }
        public override int Read(byte[] data, int offset, int count)
        {
            if (Position > 1024) source.Cancel();
            return base.Read(data, offset, count);
        }
    }

    static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception("Wake test failed: " + detail);
    }

    static bool Simulate(params string[] phrases)
    {
        using (var wave = new MemoryStream())
        using (var voice = new SpeechSynthesizer())
        {
            var prompt = new PromptBuilder();
            foreach (string phrase in phrases)
            {
                prompt.AppendText(phrase);
                prompt.AppendBreak(TimeSpan.FromMilliseconds(1100));
            }
            voice.SetOutputToWaveStream(wave);
            voice.Speak(prompt);
            voice.SetOutputToNull();
            wave.Position = 0;
            return WakeListener.TestWaveAsync(wave, 10000, CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    public static int Run(bool speech)
    {
        Check(WakeListener.SessionSeconds == 300, "bounded session");
        Check(WakeListener.IsWake("Hey Voice Desk", .93f), "exact match");
        Check(!WakeListener.IsWake("hey voice desk", .89f), "weak score");
        Check(!WakeListener.IsWake("hey voice desk", Single.NaN), "invalid score");
        Check(!WakeListener.IsWake("hey voice desk open clock", .99f), "extra words");
        Check(!WakeListener.IsWake("open calculator", 1f), "no command");
        Check(!WakeListener.IsWake("hey voice test", .96f), "reject homophone");
        using (var wave = new MemoryStream())
        {
            Check(!WakeListener.TestWaveAsync(wave, 0, CancellationToken.None).Result, "expired");
            var stopped = WakeListener.TestWaveAsync(wave, 1000, new CancellationToken(true));
            try { stopped.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
            Check(stopped.IsCanceled, "canceled before capture");
        }
        if (!speech) return 9;
        Check(Simulate("hey voice desk"), "synthesized wake");
        Check(!Simulate("open calculator"), "command ignored");
        Check(!Simulate("hey boys desk", "hey voice test"), "near matches ignored");
        Check(Simulate("hey voice test", "hey voice desk"), "retry");
        using (var source = new CancellationTokenSource())
        using (var wave = new CancelWave(source))
        using (var voice = new SpeechSynthesizer())
        {
            voice.SetOutputToWaveStream(wave);
            voice.Speak("the weather is nice today, hey voice desk");
            voice.SetOutputToNull();
            wave.Position = 0;
            var stopped = WakeListener.TestWaveAsync(wave, 10000, source.Token);
            try { stopped.GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
            Check(stopped.IsCanceled, "cancellation while processing audio");
        }
        return 14;
    }
}
