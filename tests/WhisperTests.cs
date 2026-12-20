using System;
using System.IO;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Threading;

class WhisperTests
{
    static int failures;
    static void Assert(bool ok, string label)
    {
        if (!ok) { Console.Error.WriteLine("Failed " + label); failures++; Environment.ExitCode = 1; return; }
        Console.WriteLine("Passed " + label);
    }

    static void CheckPackLease()
    {
        var folder = Path.Combine(Path.GetTempPath(), "VoiceDesk-test-" + Guid.NewGuid().ToString("N"));
        var names = new[] { "model.txt", "engine.txt" };
        var model = Path.Combine(folder, names[0]);
        var engine = Path.Combine(folder, names[1]);
        var extra = Path.Combine(folder, "unexpected.txt");
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(model, "abc");
            File.WriteAllText(engine, "abc");
            using (var pack = new Whisper.PackLease(folder, names))
            {
                Assert(pack.FileDigest(names[0]) == "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
                    "hash of held file");
                Assert(File.ReadAllText(model) == "abc", "shared reads allowed");
                try
                {
                    using (File.Open(model, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                        Assert(false, "write allowed during verification");
                }
                catch (IOException) { Assert(true, "writes blocked while verified files are in use"); }
                File.WriteAllText(extra, "extra");
                try
                {
                    pack.CheckLayout();
                    Assert(false, "late addition accepted");
                }
                catch (InvalidDataException) { Assert(true, "late addition rejected before launch"); }
                File.Delete(extra);
            }
            File.WriteAllText(model, "released");
            Assert(File.ReadAllText(model) == "released", "verification releases handles");

            using (File.Open(engine, FileMode.Open, FileAccess.Write, FileShare.None))
            {
                try
                {
                    using (new Whisper.PackLease(folder, names))
                        Assert(false, "exclusive writer ignored");
                }
                catch (IOException) { Assert(true, "pack already in use rejected"); }
                File.WriteAllText(model, "released again");
                Assert(File.ReadAllText(model) == "released again", "partial acquisition releases earlier handles");
            }
        }
        finally
        {
            File.Delete(extra);
            File.Delete(engine);
            File.Delete(model);
            Directory.Delete(folder);
        }
    }

    static byte[] Tone(int amplitude)
    {
        byte[] block = new byte[3200];
        for (int i = 0; i < block.Length; i += 2)
        {
            short sample = (short)(amplitude * Math.Sin(i * .04));
            block[i] = (byte)sample;
            block[i + 1] = (byte)(sample >> 8);
        }
        return block;
    }

    static void CheckGate()
    {
        var gate = new Whisper.SpeechGate();
        for (int i=0; i<40; i++) gate.Add(Tone(600));
        Assert(gate.Finish(new byte[40*3200]) == null, "steady background rejected");
        gate = new Whisper.SpeechGate();
        for (int i=0; i<30; i++) gate.Add(Tone(0));
        Assert(gate.Finish(new byte[30*3200]) == null, "silence rejected before transcription");
        gate = new Whisper.SpeechGate();
        using (var audio = new MemoryStream())
        {
            Func<int,bool> push = amplitude => {
                var block = Tone(amplitude);
                audio.Write(block,0,block.Length);
                return gate.Add(block);
            };
            for (int i=0; i<14; i++) push(6);
            for (int i=0; i<5; i++) push(72);
            bool stopped = false;
            for (int i=0; i<14; i++) stopped |= push(6);
            Assert(!stopped, "preserve pause inside phrase");
            for (int i=0; i<5; i++) push(72);
            for (int i=0; i<16; i++) stopped |= push(6);
            Assert(stopped, "end after trailing pause");
            var pcm = gate.Finish(audio.ToArray());
            Assert(pcm != null && pcm.Length < audio.Length && Whisper.Level(pcm) > 5, "soft speech amplified and trimmed");
        }
    }

    static void CheckCommand(string phrase, LiveIntent intent, string target, int divisor)
    {
        using (var synth = new SpeechSynthesizer())
        using (var output = new MemoryStream())
        {
            synth.SetOutputToAudioStream(output,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
            synth.Speak(phrase);
            synth.SetOutputToNull();
            byte[] speech = output.ToArray();
            var gate = new Whisper.SpeechGate();
            byte[] pcm = new byte[3200 * (26 + speech.Length/3200)];
            for (int i=0; i<speech.Length; i+=2)
            {
                int value = BitConverter.ToInt16(speech,i) / divisor;
                pcm[16000+i] = (byte)value;
                pcm[16001+i] = (byte)(value >> 8);
            }
            for (int offset=0; offset<pcm.Length; offset+=3200)
            {
                var block = new byte[3200];
                Buffer.BlockCopy(pcm,offset,block,0,3200);
                if (gate.Add(block)) break;
            }
            var cleaned = gate.Finish(pcm);
            Assert(cleaned != null, "capture " + phrase);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var text = Whisper.FromSample(Whisper.Wave(cleaned),"en",CancellationToken.None);
            var parsed = LiveRequest.Parse(text);
            Console.WriteLine("{0} ms  {1} -> {2}",timer.ElapsedMilliseconds,phrase,text);
            Assert(parsed.Intent == intent && parsed.Target == target, "command " + phrase);
        }
    }

    static void Main(string[] args)
    {
        CheckGate();
        CheckPackLease();
        Assert(Whisper.Level(new byte[3200]) == 0, "silence");
        Assert(Whisper.Level(new byte[] { 0, 128, 255, 127 }) == 100, "clipped samples");
        Assert(Whisper.Wave(new byte[3200]).Length == 3244, "PCM WAV header");
        try
        {
            Whisper.FromSample(new byte[0], "en -m other", CancellationToken.None);
            Assert(false, "unexpected language accepted");
        }
        catch (ArgumentException) { Assert(true, "unknown language rejected"); }
        try
        {
            Whisper.TranscribeAsync("en", null, new CancellationToken(true)).GetAwaiter().GetResult();
            Assert(false, "cancellation ignored");
        }
        catch (OperationCanceledException) { Assert(true, "cancellation before capture"); }
        if (!Whisper.Available)
        {
            if (args.Length > 0 && args[0] == "True") throw new InvalidOperationException("Install the Whisper pack for command tests.");
            Console.WriteLine("Skipped engine tests. Install the optional pack alongside this test executable.");
            return;
        }
        Console.WriteLine("Testing Whisper " + Whisper.ModelName);
        if (failures != 0) return;
        if (args.Length > 0 && args[0] == "True")
        {
            CheckCommand("show me history", LiveIntent.Find, "history", 1);
            CheckCommand("calculate twelve times eight", LiveIntent.Calculate, "C12*8=", 40);
            CheckCommand("press it", LiveIntent.Press, "", 1);
            CheckCommand("show me the plus button", LiveIntent.Find, "plus", 1);
        }
        using (var synth = new SpeechSynthesizer())
        using (var output = new MemoryStream())
        {
            synth.SetOutputToAudioStream(output, new SpeechAudioFormatInfo(16000,
                AudioBitsPerSample.Sixteen, AudioChannel.Mono));
            synth.Speak("Please open the calculator and tell me the time.");
            synth.SetOutputToNull();
            byte[] wav = Whisper.Wave(output.ToArray());
            foreach (string language in new[] { "en", "auto" })
            {
                string result = Whisper.FromSample(wav, language, CancellationToken.None);
                Console.WriteLine(language + " -> " + result);
                Assert(result != null && result.ToLowerInvariant().Contains("calculator"),
                    "in-memory transcription " + language);
            }
        }
    }
}
