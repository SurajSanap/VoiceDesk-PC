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

    static void Main()
    {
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
