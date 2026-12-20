using System;
using System.IO;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Linq;

class Tests
{
    static int count;
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        count++;
    }

    static byte[] Fixture(bool gemini, Planner plan, string action)
    {
        string marker = plan.Prompt.Split('\n')[0].Split(' ').Last();
        string text = marker + " " + action;
        string json = gemini
            ? "{\"candidates\":[{\"finishReason\":\"STOP\",\"content\":{\"parts\":[{\"text\":\"" + text + "\"}]}}]}"
            : "{\"status\":\"completed\",\"output\":[{\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"output_text\",\"text\":\"" + text + "\"}]}]}";
        return Encoding.UTF8.GetBytes(json);
    }

    static void Reject(Planner plan, byte[] reply)
    {
        bool refused = false;
        try { plan.Read(reply); }
        catch (InvalidDataException) { refused = true; }
        catch (InvalidOperationException) { refused = true; }
        catch (System.Xml.XmlException) { refused = true; }
        Check(refused, "unsafe response");
    }

    static void Providers()
    {
        foreach (bool gemini in new[] { false, true })
        {
            string request = "take notes for 25 minutes";
            var plan = new Planner(gemini, request);
            Check(plan.Payload().Contains(request) && plan.Endpoint.StartsWith("https://"), "request");
            string action = "open notepad then start a 25 minute timer";
            var fixture = Fixture(gemini, plan, action);
            Check(plan.Read(fixture) == action, "valid proposal");
            Reject(plan, fixture);
            Reject(new Planner(gemini, request), fixture);
            Reject(new Planner(gemini, request), Encoding.UTF8.GetBytes("{"));
            Reject(new Planner(gemini, request), new byte[65537]);
            foreach (string bad in new[] { "open cmd", "open clock then delete files", "run study time",
                "open calculator\\nopen notepad", "NONE", "start a 90 minute timer" })
            {
                var scoped = new Planner(gemini, request);
                Reject(scoped, Fixture(gemini, scoped, bad));
            }
            var incomplete = new Planner(gemini, request);
            string raw = Encoding.UTF8.GetString(Fixture(gemini, incomplete, action));
            Reject(incomplete, Encoding.UTF8.GetBytes(raw.Replace(gemini ? "STOP" : "completed", "incomplete")));
        }
    }

    sealed class Meter : IProgress<SoundUpdate>
    {
        public bool Started, Heard;
        public void Report(SoundUpdate value)
        {
            if (value.Started != null) Started = true;
            if (value.Level > 0) Heard = true;
        }
    }

    static void Audio(string phrase, string expected, bool wake, bool dictate = false)
    {
        using (var synth = new SpeechSynthesizer())
        using (var stream = new MemoryStream())
        {
            var prompt = new PromptBuilder();
            foreach (var line in phrase.Split('|'))
            {
                prompt.AppendText(line);
                prompt.AppendBreak(TimeSpan.FromMilliseconds(1500));
            }
            synth.SetOutputToWaveStream(stream);
            synth.Speak(prompt);
            synth.SetOutputToNull();
            stream.Position = 0;
            var meter = new Meter();
            string result = Voice.Listen(CancellationToken.None, wake, new[] { "study time" }, dictate, meter, stream);
            Console.WriteLine("{0} -> {1}", phrase, result ?? "(ignored)");
            Check(meter.Started, "capture state");
            Check(String.Equals(result, expected, StringComparison.OrdinalIgnoreCase), "async speech: " + phrase);
        }
    }

    static void Main(string[] args)
    {
        count += LanguageTests.Run();
        count += WakeTests.Run(args.Length > 0 && args[0] == "True");
        Providers();
        Check(LocalPlanner.ParseOutput("\r\n> open notepad [end of text]\r\n") == "open notepad", "local CLI output");
        Check(LocalPlanner.ParseOutput("> open notepad then start a 10 minute timer [end of text]") ==
            "open notepad then start a 10 minute timer", "local plan");
        foreach (var action in new[] { "open file explorer", "open wifi settings", "open bluetooth settings",
            "open display settings", "open sound settings" })
        {
            var page = Plan.Parse(LocalPlanner.ParseOutput("> " + action + " [end of text]"));
            Check(page != null && page.NeedsApproval, "approval for " + action);
            bool dispatched = false;
            page.Run(p => false, c => { dispatched = true; return Task.FromResult("unexpected"); },
                s => {}, CancellationToken.None).GetAwaiter().GetResult();
            Check(!dispatched, "denied system page");
        }
        foreach (var bad in new[] { "NONE", "run admin", "open cmd", "open notepad\nopen calculator",
            "open notepad then delete files", "open sound settings then shutdown", "open wifi settings&cmd",
            "open file explorer C:\\", "ms-settings:privacy", "start a 70 minute timer", new string('x',2200) })
        {
            bool rejected = false;
            try { LocalPlanner.ParseOutput("> " + bad + " [end of text]"); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, "unsupported model output");
        }
        foreach (var bad in new[] { null, "", "open notepad", "> open notepad", "> open notepad [end of text] junk" })
        {
            bool rejected = false;
            try { LocalPlanner.ParseOutput(bad); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, "incomplete local response");
        }
        foreach (var bad in new[] { "", "\nopen calculator", "<|im_end|>", new string('x',401) })
        {
            bool rejected = false;
            try { LocalPlanner.Suggest(bad,CancellationToken.None).GetAwaiter().GetResult(); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "invalid local prompt");
        }
        try
        {
            LocalPlanner.Suggest("open calculator",new CancellationToken(true)).GetAwaiter().GetResult();
            Check(false,"canceled local planning started");
        }
        catch (OperationCanceledException) { Check(true,"local pre-cancellation"); }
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
        Check(Command.Parse("set an alarm for seven oh five AM").Target == "07:05", "oh five");
        Check(Command.Parse("set an alarm for seven thirty five PM").Target == "19:35", "thirty five");
        for (int i = 1; i <= 60; i++)
            Check(Command.Parse("start a " + Command.Numbers[i] + " minute timer").Target == i.ToString(), "timer");
        foreach (string bad in new[] { "start a 61 minute timer", "start a zero minute timer",
            "set an alarm for seven sixty AM", "set an alarm for seven oh ten AM",
            "open notepad then open cmd", "open clock then open clock",
            "set an alarm for 7 PM then open clock", "run study time", "open clock and ",
            "open calculator then open clock then open notepad then what time is it then what day is it then start a 2 minute timer" })
            Check(Plan.Parse(bad) == null, bad);
        var none = CancellationToken.None;
        Action<string> report = s => {};
        foreach (string phrase in new[] { "open clock", "open calculator", "set an alarm for 7 AM",
            "open notepad then start a 25 minute timer" })
        {
            var plan = Plan.Parse(phrase);
            int calls = 0;
            Func<Command,Task<string>> dispatch = x => { calls++; return Task.FromResult("ok"); };
            plan.Run(q => false, dispatch, report, none).Wait();
            Check(calls == 0, "denied");
            int approvals = 0;
            plan.Run(q => { approvals++; return q == plan.Preview; }, dispatch, report, none).Wait();
            Check(approvals == 1 && calls == (plan.HasTimer ? 2 : 1), "approved once");
        }
        Check(Plan.Parse("what time is it?").Run(null, null, report, none).Result.Length > 0, "local time");
        var chain = Plan.Parse("open calculator and then open notepad and open clock");
        int attempts = 0;
        var result = chain.Run(q => true, x => {
            if (++attempts == 2) throw new ClockException("busy");
            return Task.FromResult("first");
        }, report, none).Result;
        Check(attempts == 2 && result.Contains("first") && result.Contains("busy"), "partial failure");
        using (var cancel = new CancellationTokenSource())
        {
            attempts = 0;
            chain.Run(q => true, x => { attempts++; cancel.Cancel(); return Task.FromResult("ok"); },
                report, cancel.Token).Wait();
            Check(attempts == 1, "cancel before second step");
        }
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
        try
        {
            var store = new Routines(file);
            store.Change("study time", "open notepad then start a 25 minute timer");
            Check(new Routines(file).Get("study time") == store.Get("study time"), "reload");
            store.Change("study time", "open clock");
            Check(new Routines(file).Get("study time") == "open clock", "replace");
            store.Change("study time", null);
            Check(new Routines(file).Names.Length == 0, "delete");
            File.WriteAllText(file, "bad=open cmd");
            try { new Routines(file); Check(false, "bad routine accepted"); }
            catch (InvalidDataException) { Check(true, "bad routine blocked"); }
        }
        finally { if (File.Exists(file)) File.Delete(file); }
        Check(Voice.Decode("open clock", 1, true) == null, "missing wake");
        Check(Voice.Decode("hey voice desk open clock", .5f, true) == null, "low score");
        Check(Voice.Decode("cancel", .9f, true) == "cancel", "cancel");
        Check(Voice.Decode("hey voice desk open clock", .9f, true) == "open clock", "wake");
        var session = new ListeningSession(true);
        Check(session.Accept("open clock", .99f, 1) == null, "no wake");
        Check(session.Accept("hey voice desk", .5f, 2) == null && !session.Ready(3), "weak wake");
        Check(session.Accept("hey voice desk", .92f, 100) == null && session.Ready(101), "pause");
        Check(session.Accept("open calculator", .2f, 500) == null, "retry");
        Check(session.Accept("open calculator", .91f, 1000) == "open calculator", "second phrase");
        Check(session.Accept("open clock", .95f, 10100) == null, "expired");
        Check(session.Accept("stop listening", .93f, 15000) == "cancel", "stop word");
        Check(Command.Parse("please launch notepad").Kind == Operation.Notepad, "polite");
        Check(Command.Parse("set a timer for twenty minutes").Target == "20", "duration");
        Check(Command.Parse("wake me up at seven thirty PM").Target == "19:30", "alarm alias");
        Check(Plan.Parse("please launch cmd") == null, "unknown alias");
        Check(!Plan.Parse("how much battery is left?").NeedsApproval, "battery read only");
        Check(Plan.Parse("battery status then open notepad").NeedsApproval, "mixed plan requires approval");
        Check(Plan.Parse("battery status").Run(null, null, report, none).Result.Length > 3, "battery response");
        if (args.Length > 0 && args[0] == "True")
        {
            Audio("open calculator", "open calculator", false);
            Audio("open calculator", null, true);
            Audio("hey voice desk|open calculator", "open calculator", true);
            Audio("hey voice desk run study time", "run study time", true);
            Audio("stop listening", "cancel", true);
            Audio("set a timer for twenty minutes", "set a timer for twenty minutes", false);
            Audio("wake me up at seven AM", "wake me up at seven am", false);
            Audio("set an alarm for seven", "set an alarm for seven", false);
            Audio("please launch notepad", "please launch notepad", false);
            Audio("how much battery is left", "how much battery is left", false);
            Audio("open notepad then start a twenty five minute timer", "open notepad then start a twenty five minute timer", false);
            Audio("please write this down", "please write this down", false, true);
            foreach (string phrase in new[] { "open calculator", "set an alarm for seven thirty five PM",
                "hey voice desk what time is it", "hey voice desk run study time", "start a twenty five minute timer", "cancel" })
            using (var engine = Voice.Create(phrase.StartsWith("hey"), new[] { "study time" }))
            using (var synth = new SpeechSynthesizer())
            using (var stream = new MemoryStream())
            {
                synth.SetOutputToWaveStream(stream);
                synth.Speak(phrase);
                synth.SetOutputToNull();
                stream.Position = 0;
                engine.SetInputToWaveStream(stream);
                var r = engine.Recognize();
                Check(r != null && Voice.Decode(r.Text, r.Confidence, phrase.StartsWith("hey")) ==
                    phrase.ToLowerInvariant().Replace("hey voice desk ", ""), "speech: " + phrase);
            }
        }
        Console.WriteLine("{0} checks passed", count);
    }
}
