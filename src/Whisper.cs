using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Optional local dictation. Output is editable text, never a command or approval.
public static class Whisper
{
    static readonly string Folder = Path.Combine(Path.GetDirectoryName(typeof(Whisper).Assembly.Location), "whisper");
    static readonly string[] Languages = "auto en hi mr es fr de it ja zh ko pt ta te bn gu ur".Split(' ');
    const string BaseModel = "ggml-base.bin";
    const string TurboModel = "ggml-large-v3-turbo-q5_0.bin";
    const string TurboHash = "394221709CD5AD1F40C46E6031CA61BCE88931E6E088C188294C6D5A55FFA7E2";
    static readonly string Model = Exists(TurboModel) ? TurboModel : BaseModel;
    public static string ModelName { get { return Model == TurboModel ? "Turbo" : "Base"; } }
    const string ModelHash = "60ED5BC3DD14EEA856493D334349B405782DDCAF0028D4B5DF4088345FBA2EFE";
    const string BinaryHash = "619BFBED4EAC40A3EA14E45DE7BEC8A81C84E2ADD3D2CFE3F63CF562E711A740";
    static readonly string[] Binaries = {
        "ggml-base.dll", "ggml-cpu-alderlake.dll", "ggml-cpu-cannonlake.dll", "ggml-cpu-cascadelake.dll",
        "ggml-cpu-haswell.dll", "ggml-cpu-icelake.dll", "ggml-cpu-sandybridge.dll", "ggml-cpu-skylakex.dll",
        "ggml-cpu-sse42.dll", "ggml-cpu-x64.dll", "ggml.dll", "whisper-cli.exe", "whisper.dll"
    };

    public static bool Available
    {
        get { return Environment.Is64BitOperatingSystem && Exists(Model) && Binaries.All(Exists); }
    }

    static bool Exists(string name) { return File.Exists(Path.Combine(Folder, name)); }

    static string Digest(Stream stream)
    {
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
    }

    static readonly string[] PackNames = Binaries.Concat(new[] {
        Model, "LICENSE-openai.txt", "LICENSE-whisper-cpp.txt"
    }).ToArray();

    // Keep the same files open from verification through child exit. On Windows,
    // FileShare.Read allows the CLI to read them but denies writes and deletion.
    internal sealed class PackLease : IDisposable
    {
        readonly string folder;
        readonly string[] names;
        readonly Dictionary<string, FileStream> files = new Dictionary<string, FileStream>();

        internal PackLease(string folder, string[] names)
        {
            this.folder = folder;
            this.names = names;
            CheckLayout();
            try
            {
                foreach (string name in names)
                    files.Add(name, File.Open(Path.Combine(folder, name), FileMode.Open, FileAccess.Read, FileShare.Read));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void CheckLayout()
        {
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Use a local Whisper folder without links.");
            string[] entries = Directory.GetFileSystemEntries(folder);
            if (entries.Length != names.Length || entries.Any(path =>
                !names.Contains(Path.GetFileName(path), StringComparer.Ordinal) ||
                (File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0))
                throw new InvalidDataException("Unexpected Whisper pack contents. Reinstall in an empty directory.");
        }

        internal string FileDigest(string name)
        {
            var file = files[name];
            file.Position = 0;
            return Digest(file);
        }

        public void Dispose()
        {
            foreach (var file in files.Values) file.Dispose();
            files.Clear();
        }
    }

    // Verify before opening the mic. Synthetic fixtures follow the same path.
    static string Transcribe(string language, CancellationToken token, Func<byte[]> capture)
    {
        token.ThrowIfCancellationRequested();
        if (!Languages.Contains(language)) throw new ArgumentException("Unsupported dictation language.");
        if (!Available) throw new InvalidOperationException("Install the optional Whisper pack first.");
        using (var pack = new PackLease(Folder, PackNames))
        {
            if (pack.FileDigest(Model) != (Model == TurboModel ? TurboHash : ModelHash))
                throw new InvalidDataException("Whisper model verification failed.");
            string manifest = String.Join("|", Binaries.Select(pack.FileDigest));
            using (var stream = new MemoryStream(Encoding.ASCII.GetBytes(manifest)))
                if (Digest(stream) != BinaryHash) throw new InvalidDataException("Whisper file verification failed.");

            token.ThrowIfCancellationRequested();
            var wav = capture();
            return wav == null ? null : Run(wav, language, token, pack);
        }
    }

    public static Task<string> TranscribeAsync(string language, IProgress<int> levels, CancellationToken token)
    {
        return Task.Run(() => Transcribe(language, token, () => {
            var wav = Record(levels, token);
            if (levels != null) levels.Report(-1);
            return wav;
        }), token);
    }

    internal static string FromSample(byte[] wav, string language, CancellationToken token)
    {
        return Transcribe(language, token, () => wav);
    }

    static string Run(byte[] wav, string language, CancellationToken token, PackLease pack)
    {
        token.ThrowIfCancellationRequested();
        // One encoder context unit is 20 ms. Leave more than two seconds of
        // padding and round up so the full utterance fits, even at the 12 s cap.
        int context = Math.Max(768, ((wav.Length / 640 + 128 + 31) / 32) * 32);
        var info = new ProcessStartInfo {
            FileName = Path.Combine(Folder, "whisper-cli.exe"),
            WorkingDirectory = Folder,
            Arguments = "-m " + Model + " -l " + language + " -ng -np -nt -sns -t " +
                Math.Max(1, Math.Min(8, Environment.ProcessorCount / 2)) +
                (Model == TurboModel && language == "en" ? " -ac " + context : "") + " -otxt -of - -",
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        info.EnvironmentVariables.Remove("GGML_BACKEND_PATH");
        // ggml discovers CPU libraries at launch. Check for additions during capture.
        pack.CheckLayout();
        using (var process = Process.Start(info))
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            timeout.CancelAfter(45000);
            using (timeout.Token.Register(() => {
                try { if (!process.HasExited) process.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                process.BeginErrorReadLine();
                try
                {
                    using (var pipe = process.StandardInput.BaseStream) pipe.Write(wav, 0, wav.Length);
                }
                catch (IOException) { /* A failed or canceled child can close the pipe early. */ }
                if (!process.WaitForExit(47000)) throw new TimeoutException("Whisper took too long.");
                token.ThrowIfCancellationRequested();
                if (timeout.IsCancellationRequested) throw new TimeoutException("Whisper took too long.");
                if (process.ExitCode != 0) throw new InvalidOperationException("The local speech engine failed.");
                string text = Regex.Replace(output.GetAwaiter().GetResult(), @"\s+", " ").Trim();
                if (text.Length > 400) throw new InvalidDataException("Please dictate a shorter phrase.");
                return text.Length == 0 ? null : text;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct Format
    {
        public ushort Type, Channels;
        public uint Rate, BytesPerSecond;
        public ushort Align, Bits, Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public IntPtr Data;
        public uint Size, Recorded;
        public UIntPtr User;
        public uint Flags, Loops;
        public IntPtr Next, Reserved;
    }

    [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr handle, uint device, ref Format format,
        IntPtr callback, IntPtr context, uint flags);
    [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr handle);

    static void Check(uint result)
    {
        if (result != 0) throw new InvalidOperationException("Check microphone access and the default input device.");
    }

    const int Block = 3200; // 100 ms of 16 kHz mono PCM, signed 16-bit.
    static readonly int HeaderSize = Marshal.SizeOf(typeof(Header));

    internal static int Level(byte[] samples)
    {
        double power = 0;
        for (int i = 0; i < samples.Length; i += 2)
        {
            int value = BitConverter.ToInt16(samples, i);
            power += (double)value * value;
        }
        return Math.Min(100, (int)(Math.Sqrt(power / (samples.Length / 2)) / 32));
    }

    // Use 20 ms RMS frames. Estimate the background from the quietest part of
    // this utterance, so quiet microphones need not clear a fixed gain threshold.
    internal sealed class SpeechGate
    {
        const int Frame = 640;
        readonly List<double> rms = new List<double>();
        int first, last;
        bool heard;
        internal bool Add(byte[] block)
        {
            if (block.Length != Block) throw new ArgumentException("Expected 100 ms PCM.");
            for (int offset = 0; offset < Block; offset += Frame)
            {
                double sum = 0, power = 0;
                for (int i = offset; i < offset + Frame; i += 2)
                {
                    double sample = BitConverter.ToInt16(block,i);
                    sum += sample;
                    power += sample * sample;
                }
                double mean = sum / (Frame / 2);
                rms.Add(Math.Sqrt(Math.Max(0, power / (Frame / 2) - mean * mean)));
            }
            if (rms.Count < 20) return false;
            var sorted = rms.ToArray();
            Array.Sort(sorted);
            double threshold = Math.Max(22, sorted[sorted.Length / 6] * 2.2);
            first = -1;
            int sustained = 0;
            heard = false;
            for (int i = 0; i < rms.Count; i++)
            {
                if (rms[i] >= threshold)
                {
                    if (first < 0) first = i;
                    last = i;
                    if (++sustained >= 4) heard = true;
                }
                else sustained = Math.Max(0, sustained - 1);
            }
            return heard && rms.Count - last - 1 >= 80;
        }

        internal byte[] Finish(byte[] pcm)
        {
            if (!heard) return null;
            // Keep consonants and pauses, trim the long wait for speech, and
            // boost soft utterances without clipping or amplifying by over 16x.
            int start = Math.Max(0, first - 20) * Frame;
            int end = Math.Min(pcm.Length, (last + 26) * Frame);
            var output = new byte[Math.Max(32000, end - start)];
            int peak = 1;
            for (int i = start; i < end; i += 2)
                peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(pcm,i)));
            double gain = Math.Max(1, Math.Min(16, 18000.0 / peak));
            for (int i = start; i < end; i += 2)
            {
                int value = (int)(BitConverter.ToInt16(pcm,i) * gain);
                output[i-start] = (byte)value;
                output[i-start+1] = (byte)(value >> 8);
            }
            return output;
        }
    }

    static byte[] Record(IProgress<int> levels, CancellationToken token)
    {
        var format = new Format { Type = 1, Channels = 1, Rate = 16000, BytesPerSecond = 32000, Align = 2, Bits = 16 };
        IntPtr device;
        var buffers = new IntPtr[4];
        int prepared = 0;
        Check(waveInOpen(out device, UInt32.MaxValue, ref format, IntPtr.Zero, IntPtr.Zero, 0));
        try
        {
            for (int i = 0; i < buffers.Length; i++)
            {
                var ptr = buffers[i] = Marshal.AllocHGlobal(HeaderSize + Block);
                Marshal.StructureToPtr(new Header { Data = IntPtr.Add(ptr, HeaderSize), Size = Block }, ptr, false);
                Check(waveInPrepareHeader(device, ptr, HeaderSize));
                prepared++;
                Check(waveInAddBuffer(device, ptr, HeaderSize));
            }
            token.ThrowIfCancellationRequested();
            Check(waveInStart(device));
            if (levels != null) levels.Report(0);
            var watch = Stopwatch.StartNew();
            using (var audio = new MemoryStream())
            {
                var chunk = new byte[Block];
                var gate = new SpeechGate();
                int index = 0;
                while (watch.ElapsedMilliseconds < 12000 && index < 120)
                {
                    token.ThrowIfCancellationRequested();
                    IntPtr ptr = buffers[index % buffers.Length];
                    Header header = (Header)Marshal.PtrToStructure(ptr, typeof(Header));
                    if ((header.Flags & 1) == 0) { token.WaitHandle.WaitOne(15); continue; }
                    if (header.Recorded != Block) throw new InvalidDataException("Audio device stopped.");
                    Marshal.Copy(header.Data, chunk, 0, Block);
                    Check(waveInAddBuffer(device, ptr, HeaderSize));
                    index++;
                    audio.Write(chunk, 0, Block);
                    int level = Level(chunk);
                    if (levels != null) levels.Report(level);
                    if (gate.Add(chunk)) break;
                }
                token.ThrowIfCancellationRequested();
                byte[] pcm = gate.Finish(audio.ToArray());
                if (pcm == null) throw new InvalidDataException("No clear speech detected. Check the default microphone and move closer, then try again.");
                return Wave(pcm);
            }
        }
        finally
        {
            waveInReset(device);
            for (int i = 0; i < buffers.Length; i++)
            {
                // Never free a native buffer still owned by a driver.
                if (i < prepared && waveInUnprepareHeader(device, buffers[i], HeaderSize) != 0) continue;
                if (buffers[i] != IntPtr.Zero) Marshal.FreeHGlobal(buffers[i]);
            }
            waveInClose(device);
        }
    }

    internal static byte[] Wave(byte[] pcm)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + pcm.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(16000);
            writer.Write(32000);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(pcm.Length);
            writer.Write(pcm);
            return stream.ToArray();
        }
    }
}
