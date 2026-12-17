using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Speech.Recognition;
using System.Threading;
using System.Threading.Tasks;

// One visible, user-initiated session. This recognizer has no command grammar
// and returns only a wake decision. The caller must start a fresh capture.
public static class WakeListener
{
    public const string Phrase = "hey voice desk";
    public const int SessionSeconds = 300;

    public static Task<bool> WaitAsync(CancellationToken token)
    {
        return Task.Run(() => Wait(null, SessionSeconds * 1000, token), token);
    }

    // Test the same recognition path with in-memory audio, never the microphone.
    public static Task<bool> TestWaveAsync(Stream wave, int timeoutMs, CancellationToken token)
    {
        if (wave == null) throw new ArgumentNullException("wave");
        if (timeoutMs < 0 || timeoutMs > SessionSeconds * 1000)
            throw new ArgumentOutOfRangeException("timeoutMs");
        return Task.Run(() => Wait(wave, timeoutMs, token), token);
    }

    public static bool IsWake(string text, float confidence)
    {
        return confidence >= .90f && confidence <= 1f &&
            String.Equals(Phrase, text, StringComparison.OrdinalIgnoreCase);
    }

    static bool Wait(Stream wave, int timeoutMs, CancellationToken token)
    {
        var watch = Stopwatch.StartNew();
        token.ThrowIfCancellationRequested();
        if (timeoutMs == 0) return false;
        var culture = CultureInfo.GetCultureInfo("en-US");
        using (var engine = new SpeechRecognitionEngine(culture))
        {
            // A one-choice grammar can force near homophones into the wake
            // phrase even at high confidence. These alternatives only reject.
            var grammar = new GrammarBuilder { Culture = culture };
            grammar.Append(new Choices(Phrase, "hey boys desk", "hey voice test",
                "hey voice text", "hey boy desk", "a voice test", "hey voice disk", "a voice desk"));
            engine.LoadGrammar(new Grammar(grammar));
            engine.InitialSilenceTimeout = TimeSpan.Zero;
            engine.EndSilenceTimeout = TimeSpan.FromMilliseconds(550);

            var wake = new TaskCompletionSource<bool>();
            var finished = new TaskCompletionSource<Exception>();
            engine.SpeechRecognized += delegate(object sender, SpeechRecognizedEventArgs e)
            {
                if (!token.IsCancellationRequested && watch.ElapsedMilliseconds < timeoutMs &&
                    IsWake(e.Result.Text, e.Result.Confidence))
                    wake.TrySetResult(true);
            };
            engine.RecognizeCompleted += delegate(object sender, RecognizeCompletedEventArgs e)
            {
                finished.TrySetResult(e.Error);
            };

            token.ThrowIfCancellationRequested();
            if (watch.ElapsedMilliseconds >= timeoutMs) return false;
            if (wave == null) engine.SetInputToDefaultAudioDevice();
            else engine.SetInputToWaveStream(wave);
            token.ThrowIfCancellationRequested();
            engine.RecognizeAsync(RecognizeMode.Multiple);

            var done = ((IAsyncResult)finished.Task).AsyncWaitHandle;
            var heard = ((IAsyncResult)wake.Task).AsyncWaitHandle;
            int remaining = (int)Math.Max(0, timeoutMs - watch.ElapsedMilliseconds);
            int signal = WaitHandle.WaitAny(new[] { token.WaitHandle, heard, done }, remaining);
            if (!finished.Task.IsCompleted)
            {
                engine.RecognizeAsyncCancel();
                if (!done.WaitOne(2000)) throw new TimeoutException("Wake recognizer did not stop.");
            }
            token.ThrowIfCancellationRequested();
            if (finished.Task.Result != null)
                throw new InvalidOperationException("Wake recognizer failed.", finished.Task.Result);
            return signal == 1;
        }
    }
}
