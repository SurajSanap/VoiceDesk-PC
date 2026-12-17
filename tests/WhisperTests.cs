using System;
using System.IO;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Threading;

class WhisperTests
{
    static void Assert(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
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

    static void Main()
    {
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
            Console.WriteLine("Skipped engine tests. Install the optional pack alongside this test executable.");
            return;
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
