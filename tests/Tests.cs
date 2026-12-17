using System;
using System.IO;
using System.Speech.Synthesis;

class Tests
{
    static int count;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        count++;
    }

    static void Main(string[] args)
    {
        foreach (string bad in new[] { null, "", "open cmd", "open clock && calc",
            "set an alarm for 7", "set an alarm for 13 PM", "set an alarm for 7:60 AM",
            "set an alarm for zero AM", "set an alarm for 0 PM", "open calculator then reboot",
            "set an alarm for 7 AM tomorrow", new string('a', 101) })
            Check(Command.Parse(bad) == null, bad);
        Check(Command.Parse(" Set an alarm for 12 AM ").Target == "00:00", "midnight");
        Check(Command.Parse("set an alarm for twelve pm").Target == "12:00", "noon");
        Check(Command.Parse("set an alarm for 7:35 P.M.").Target == "19:35", "minutes");
        Check(Command.Parse("set an alarm for seven AM").Target == "07:00", "spoken");
        Check(Command.Parse("open calculator").Kind == Operation.Calculator, "calculator");
        Check(Command.Parse("OPEN  CLOCK").Kind == Operation.Clock, "clock");
        foreach (string phrase in new[] { "open clock", "open calculator", "set an alarm for 7 AM" })
        {
            var c = Command.Parse(phrase);
            int calls = 0;
            c.Execute(q => false, x => { calls++; return ""; });
            Check(calls == 0, "denied");
            c.Execute(q => c.Target == null || q.Contains(c.Target), x => { calls++; return ""; });
            Check(calls == 1, "approved once");
        }
        Check(Command.Parse("what time is it?").Execute(null, null).Length > 0, "local time");
        if (args.Length > 0 && args[0] == "True")
        {
            using (var engine = Voice.Create())
            using (var synth = new SpeechSynthesizer())
            using (var stream = new MemoryStream())
            {
                synth.SetOutputToWaveStream(stream);
                synth.Speak("open calculator");
                synth.SetOutputToNull();
                stream.Position = 0;
                engine.SetInputToWaveStream(stream);
                var r = engine.Recognize();
                Check(r != null && r.Confidence >= 0.65f && Command.Parse(r.Text).Kind == Operation.Calculator, "speech");
            }
        }
        Console.WriteLine("{0} checks passed", count);
    }
}
