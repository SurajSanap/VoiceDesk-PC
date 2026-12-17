using System;
using System.Globalization;
using System.Speech.Recognition;
using System.Threading;
using System.Linq;
using System.Speech.Synthesis;

public static class Voice
{
    public const string Wake = "hey voice desk";

    public static void Speak(string text, CancellationToken token)
    {
        using (var synth = new SpeechSynthesizer())
        using (var done = new ManualResetEvent(false))
        {
            synth.SpeakCompleted += delegate { done.Set(); };
            token.ThrowIfCancellationRequested();
            synth.SpeakAsync(text);
            if (WaitHandle.WaitAny(new WaitHandle[] { done, token.WaitHandle }, 25000) != 0)
                synth.SpeakAsyncCancelAll();
        }
    }

    public static SpeechRecognitionEngine Create(bool wake = false, string[] names = null)
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        var engine = new SpeechRecognitionEngine(culture);
        try
        {
            var alarm = new GrammarBuilder { Culture = culture };
            alarm.Append("set an alarm for");
            alarm.Append(new Choices(Command.Hours));
            string[] minutes = Command.Numbers.Skip(1).Take(59)
                .Select((n,i) => i < 9 ? "oh " + n : n).ToArray();
            alarm.Append(new GrammarBuilder(new Choices(minutes)) { Culture = culture }, 0, 1);
            alarm.Append(new Choices("AM", "PM"));
            var timer = new GrammarBuilder { Culture = culture };
            timer.Append("start a");
            timer.Append(new Choices(Command.Numbers.Skip(1).ToArray()));
            timer.Append("minute timer");
            var actions = new Choices(Command.Simple);
            actions.Add(alarm, timer);
            if (names != null && names.Length > 0)
                actions.Add(names.Select(n => "run " + n).ToArray());
            var request = new GrammarBuilder { Culture = culture };
            if (wake) request.Append(Wake);
            request.Append(actions);
            var grammar = new GrammarBuilder { Culture = culture };
            grammar.Append(new Choices(request, new GrammarBuilder("cancel") { Culture = culture }));
            engine.LoadGrammar(new Grammar(grammar));
            engine.InitialSilenceTimeout = TimeSpan.FromSeconds(wake ? 60 : 5);
            engine.BabbleTimeout = TimeSpan.FromSeconds(4);
            return engine;
        }
        catch { engine.Dispose(); throw; }
    }

    public static string Decode(string text, float confidence, bool wake)
    {
        if (String.IsNullOrWhiteSpace(text) || !(confidence >= (wake ? 0.80f : 0.65f))) return null;
        text = text.Trim().ToLowerInvariant();
        if (!wake || text == "cancel") return text;
        return text.StartsWith(Wake + " ", StringComparison.Ordinal) ? text.Substring(Wake.Length + 1) : null;
    }

    public static string Listen(CancellationToken stop, bool wake, string[] names)
    {
        using (var engine = Create(wake, names))
        using (var done = new ManualResetEvent(false))
        {
            string text = null;
            Exception failure = null;
            engine.SpeechRecognized += delegate(object sender, SpeechRecognizedEventArgs e)
            {
                string match = Decode(e.Result.Text, e.Result.Confidence, wake);
                if (match == null || Interlocked.CompareExchange(ref text, match, null) != null) return;
                if (wake) engine.RecognizeAsyncStop();
            };
            engine.RecognizeCompleted += delegate(object sender, RecognizeCompletedEventArgs e)
            {
                failure = e.Error;
                done.Set();
            };
            stop.ThrowIfCancellationRequested();
            engine.SetInputToDefaultAudioDevice();
            engine.RecognizeAsync(wake ? RecognizeMode.Multiple : RecognizeMode.Single);
            if (WaitHandle.WaitAny(new WaitHandle[] { done, stop.WaitHandle }, wake ? 60000 : 10000) != 0)
            {
                engine.RecognizeAsyncCancel();
                done.WaitOne();
                return null;
            }
            if (failure != null) throw failure;
            return text;
        }
    }
}
