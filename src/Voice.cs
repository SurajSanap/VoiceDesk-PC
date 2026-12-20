using System;
using System.Globalization;
using System.Speech.Recognition;
using System.Threading;
using System.Linq;
using System.Speech.Synthesis;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

public static class Voice
{
    public const string Wake = "hey voice desk";

    public static void Speak(string text, CancellationToken token)
    {
        using (var synth = new SpeechSynthesizer())
        {
            var completed = new TaskCompletionSource<bool>();
            var done = ((IAsyncResult)completed.Task).AsyncWaitHandle;
            synth.SpeakCompleted += delegate { completed.TrySetResult(true); };
            token.ThrowIfCancellationRequested();
            synth.SpeakAsync(text);
            if (WaitHandle.WaitAny(new WaitHandle[] { done, token.WaitHandle }, 25000) != 0)
                synth.SpeakAsyncCancelAll();
        }
    }

    // Keep exact, short follow-ups competitive with free-form dictation.
    // Never seed a grammar from untrusted labels on another application's window.
    static Grammar LiveGrammar(CultureInfo culture)
    {
        var location = new GrammarBuilder { Culture = culture };
        location.Append(new Choices("show", "show me", "find", "highlight", "where is", "point to", "click", "press"));
        location.Append(new GrammarBuilder("the") { Culture = culture }, 0, 1);
        location.Append(new Choices("history", "settings", "search", "file", "edit", "view", "help", "home",
            "save", "open", "print", "zoom", "undo", "redo", "share", "menu", "new tab", "back", "forward",
            "bookmarks", "downloads", "favorites", "refresh", "reload", "tools", "preferences", "close", "copy", "paste",
            "alarms", "timer", "stopwatch", "plus", "minus", "multiply", "divide", "equals", "clear",
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"));
        location.Append(new GrammarBuilder(new Choices("button", "tab")) { Culture = culture }, 0, 1);
        var math = new GrammarBuilder { Culture = culture };
        math.Append(new Choices("calculate", "compute", "what is"));
        var numbers = new[] { "zero" }.Concat(Command.Numbers.Skip(1)).ToArray();
        math.Append(new Choices(numbers));
        math.Append(new Choices("plus","minus","times","divided by","multiplied by"));
        math.Append(new Choices(numbers));
        var options = new Choices("stop","cancel","stop listening","next","next one","previous","previous one",
            "show it again","again","press it","click it","press that","click that","do it");
        options.Add(Command.Simple);
        options.Add(location,math);
        var request = new GrammarBuilder { Culture = culture };
        request.Append(options);
        return new Grammar(request) { Name = "Live" };
    }

    public static SpeechRecognitionEngine Create(bool wake = false, string[] names = null, bool dictate = false, bool live = false)
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        var engine = new SpeechRecognitionEngine(culture);
        try
        {
            engine.EndSilenceTimeout = TimeSpan.FromMilliseconds(650);
            engine.EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(1100);
            if (dictate)
            {
                if (live) engine.LoadGrammar(LiveGrammar(culture));
                engine.LoadGrammar(new DictationGrammar { Weight = live ? 0.45f : 1f });
                return engine;
            }
            var alarm = new GrammarBuilder { Culture = culture };
            alarm.Append(new Choices("set an alarm for", "wake me up at"));
            alarm.Append(new Choices(Command.Hours));
            string[] minutes = Command.Numbers.Skip(1).Take(59)
                .Select((n,i) => i < 9 ? "oh " + n : n).ToArray();
            alarm.Append(new GrammarBuilder(new Choices(minutes)) { Culture = culture }, 0, 1);
            alarm.Append(new GrammarBuilder(new Choices("AM", "PM")) { Culture = culture }, 0, 1);
            var timer = new GrammarBuilder { Culture = culture };
            timer.Append("start a");
            timer.Append(new Choices(Command.Numbers.Skip(1).ToArray()));
            timer.Append("minute timer");
            var duration = new GrammarBuilder { Culture = culture };
            duration.Append(new Choices("set a timer for", "set timer for"));
            duration.Append(new Choices(Command.Numbers.Skip(1).ToArray()));
            duration.Append(new Choices("minute", "minutes"));
            var actions = new Choices(Command.Simple.Concat(Command.More).ToArray());
            actions.Add(alarm, timer, duration);
            if (names != null && names.Length > 0)
                actions.Add(names.Select(n => "run " + n).ToArray());
            var request = new GrammarBuilder { Culture = culture };
            if (wake) request.Append(new GrammarBuilder(Wake) { Culture = culture }, 0, 1);
            request.Append(new GrammarBuilder("please") { Culture = culture }, 0, 1);
            var first = new GrammarBuilder { Culture = culture };
            first.Append(new Choices("open calculator", "open notepad", "open clock"));
            first.Append(new Choices("then", "and then"));
            request.Append(first, 0, 1);
            request.Append(actions);
            var grammar = new GrammarBuilder { Culture = culture };
            var sentences = new Choices(request, new GrammarBuilder("cancel") { Culture = culture },
                new GrammarBuilder("stop listening") { Culture = culture });
            if (wake) sentences.Add(Wake);
            grammar.Append(sentences);
            engine.LoadGrammar(new Grammar(grammar));
            engine.InitialSilenceTimeout = TimeSpan.FromSeconds(wake ? 60 : 15);
            engine.BabbleTimeout = TimeSpan.FromSeconds(8);
            return engine;
        }
        catch { engine.Dispose(); throw; }
    }

    public static string Decode(string text, float confidence, bool wake)
    {
        if (String.IsNullOrWhiteSpace(text) || !(confidence >= (wake ? 0.80f : 0.65f))) return null;
        text = text.Trim().ToLowerInvariant();
        if (text == "stop listening") return "cancel";
        if (!wake || text == "cancel") return text;
        return text.StartsWith(Wake + " ", StringComparison.Ordinal) ? text.Substring(Wake.Length + 1) : null;
    }

    public static string Listen(CancellationToken stop, bool wake, string[] names, bool dictate,
        IProgress<SoundUpdate> progress, Stream sample = null, bool live = false)
    {
        stop.ThrowIfCancellationRequested();
        using (var engine = Create(wake, names, dictate, live))
        {
            var completed = new TaskCompletionSource<bool>();
            var done = ((IAsyncResult)completed.Task).AsyncWaitHandle;
            string text = null;
            Exception failure = null;
            var session = new ListeningSession(wake);
            var watch = new Stopwatch();
            long last = -100;
            int peak = 0;
            engine.AudioLevelUpdated += delegate(object sender, AudioLevelUpdatedEventArgs e)
            {
                peak = Math.Max(peak, e.AudioLevel);
                if (watch.ElapsedMilliseconds - last < 65) return;
                last = watch.ElapsedMilliseconds;
                progress.Report(new SoundUpdate { Level = e.AudioLevel });
            };
            engine.SpeechHypothesized += delegate(object sender, SpeechHypothesizedEventArgs e)
            {
                if (!wake || session.Ready(watch.ElapsedMilliseconds))
                    progress.Report(new SoundUpdate { Caption = e.Result.Text });
            };
            engine.SpeechRecognitionRejected += delegate
            {
                if (!wake || session.Ready(watch.ElapsedMilliseconds))
                    progress.Report(new SoundUpdate { Caption = "Try again, a little more slowly" });
            };
            engine.SpeechRecognized += delegate(object sender, SpeechRecognizedEventArgs e)
            {
                if (stop.IsCancellationRequested || text != null) return;
                var r = e.Result;
                string match = dictate ? r.Text.Trim() : session.Accept(r.Text, r.Confidence, watch.ElapsedMilliseconds);
                if (dictate && (match.Length == 0 || match.Length > 400 ||
                    !(r.Confidence >= (live && r.Grammar.Name == "Live" ? .65f : .45f)))) match = null;
                if (match == null && session.Ready(watch.ElapsedMilliseconds))
                    progress.Report(new SoundUpdate { Caption = wake ? "Go ahead, I am listening" : "Please repeat your command",
                        FollowUntil = session.FollowUntil });
                if (match == null || Interlocked.CompareExchange(ref text, match, null) != null) return;
                engine.RecognizeAsyncStop();
            };
            engine.RecognizeCompleted += delegate(object sender, RecognizeCompletedEventArgs e)
            {
                failure = e.Error;
                completed.TrySetResult(true);
            };
            stop.ThrowIfCancellationRequested();
            if (sample == null) engine.SetInputToDefaultAudioDevice();
            else engine.SetInputToWaveStream(sample);
            stop.ThrowIfCancellationRequested();
            watch.Start();
            engine.RecognizeAsync(RecognizeMode.Multiple);
            progress.Report(new SoundUpdate { Started = watch });
            if (WaitHandle.WaitAny(new WaitHandle[] { done, stop.WaitHandle }, wake ? 60000 : 15000) != 0)
            {
                engine.RecognizeAsyncCancel();
                if (!done.WaitOne(3000)) throw new TimeoutException();
                if (!stop.IsCancellationRequested && peak < 3)
                    throw new InvalidDataException("No microphone signal. Check mute, input volume and the default recording device.");
                return null;
            }
            if (failure != null) throw failure;
            return text;
        }
    }
}

public sealed class SoundUpdate
{
    public int Level = -1;
    public string Caption;
    public Stopwatch Started;
    public long FollowUntil;
}

public sealed class ListeningSession
{
    readonly bool wake;
    public long FollowUntil { get; private set; }
    public ListeningSession(bool armed) { wake = armed; }
    public bool Ready(long now) { return !wake || now < FollowUntil; }

    public string Accept(string phrase, float confidence, long now)
    {
        if (String.IsNullOrWhiteSpace(phrase)) return null;
        string s = phrase.Trim().ToLowerInvariant();
        if (s == "cancel" || s == "stop listening") return Voice.Decode(s, confidence, false);
        if (wake && s == Voice.Wake)
        {
            if (confidence >= .80f) FollowUntil = Math.Min(60000, now + 10000);
            return null;
        }
        return Voice.Decode(s, confidence, wake && (!Ready(now) || s.StartsWith(Voice.Wake + " ", StringComparison.Ordinal)));
    }
}
