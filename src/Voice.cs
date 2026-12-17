using System;
using System.Globalization;
using System.Speech.Recognition;
using System.Threading;

public static class Voice
{
    public static SpeechRecognitionEngine Create()
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        var engine = new SpeechRecognitionEngine(culture);
        try
        {
            var alarm = new GrammarBuilder { Culture = culture };
            alarm.Append("set an alarm for");
            alarm.Append(new Choices(Command.Hours));
            alarm.Append(new Choices("AM", "PM"));
            engine.LoadGrammar(new Grammar(alarm));
            var apps = new GrammarBuilder { Culture = culture };
            apps.Append(new Choices(Command.Simple));
            engine.LoadGrammar(new Grammar(apps));
            engine.InitialSilenceTimeout = TimeSpan.FromSeconds(5);
            engine.BabbleTimeout = TimeSpan.FromSeconds(4);
            return engine;
        }
        catch { engine.Dispose(); throw; }
    }

    public static string Listen(CancellationToken stop)
    {
        using (var engine = Create())
        using (var done = new ManualResetEvent(false))
        {
            string text = null;
            engine.RecognizeCompleted += delegate(object sender, RecognizeCompletedEventArgs e)
            {
                if (!e.Cancelled && e.Error == null && e.Result != null && e.Result.Confidence >= 0.65f)
                    text = e.Result.Text;
                done.Set();
            };
            stop.ThrowIfCancellationRequested();
            engine.SetInputToDefaultAudioDevice();
            engine.RecognizeAsync(RecognizeMode.Single);
            if (WaitHandle.WaitAny(new WaitHandle[] { done, stop.WaitHandle }, 10000) != 0)
            {
                engine.RecognizeAsyncCancel();
                done.WaitOne();
                return null;
            }
            return text;
        }
    }
}
