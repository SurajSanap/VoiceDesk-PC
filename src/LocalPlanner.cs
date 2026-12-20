using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// One manually installed, immutable pack. No server, account, PATH lookup or model-provided arguments.
public static class LocalPlanner
{
    public const string Model = "Qwen3 4B";
    const string ModelUrl = "https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF/resolve/a06e946bb6b655725eafa393f4a9745d460374c9/Qwen3-4B-Instruct-2507-Q4_K_M.gguf";
    const string RuntimeUrl = "https://github.com/ggml-org/llama.cpp/releases/download/b13548/llama-b13548-bin-win-cpu-x64.zip";
    const string ArchiveHash = "1513A0FD44D607B42828B6499F56FF6B3C7A94BD91770E8305C90D408F44CBC6";
    const long ModelSize = 2497281120L, ArchiveSize = 27731024L;
    static readonly string Folder = Path.Combine(Path.GetDirectoryName(typeof(LocalPlanner).Assembly.Location), "local-ai");
    static readonly Dictionary<string,string> Files = new Dictionary<string,string> {
        { "model.gguf", "3605803B982CB64AEAD44F6C1B2AE36E3ACDB41D8E46C8A94C6533BC4C67E597" },
        { "ggml.dll", "E2D1BA94E5FB9B9B3264D96920F8D43410256A74AFEBF014091E04E940302FDF" },
        { "ggml-base.dll", "BBF2BAEC09B11165E60C60E3E86F17B12EB141A525B5EA0961C1CA17BBE007F2" },
        { "ggml-cpu-alderlake.dll", "ABCDADB7B566FE05ACC3D8A2045BE6123E64BC21CA70D314101DB8DD95BF6D2B" },
        { "ggml-cpu-cannonlake.dll", "0ED6C5523A3C3816C67C82934728610EB4A226A32C11B02525DFA5823B6937AA" },
        { "ggml-cpu-cascadelake.dll", "461F37E2E5F57861DA37D7C19CFBAC2EA78496F18ACAA71FB9D21991D8FBD0B2" },
        { "ggml-cpu-cooperlake.dll", "4DF41D419EC07E6A32B316D36492BFCB8F8D5FBC728848E8FC52CB42D6DECBD2" },
        { "ggml-cpu-haswell.dll", "9D07D4422C9C8B4351A9FC3596FEC56E6708C6B377B3020022012B3ADB28D66A" },
        { "ggml-cpu-icelake.dll", "A88BDFB256AA9F81928C1012499D3F82551A2F3746765EAD2FEB6BAF40620C5F" },
        { "ggml-cpu-ivybridge.dll", "D925CDD7B49D8612ECBDF81F8EE5CF85CB694B6F74EE4AA1253D6DDDD4144A14" },
        { "ggml-cpu-piledriver.dll", "C2C0D7DEC960D3FF829BD49EECBC72109C4C5AA28634BE8504230EC739444302" },
        { "ggml-cpu-sandybridge.dll", "C647080F383E8490E66C70E5604EBE4517EBD372174D3E26C15EC30EF539EEA6" },
        { "ggml-cpu-sapphirerapids.dll", "3147BAA7849D90C80F2F851BE550699B145F69337BE36234567FEF8BE7512073" },
        { "ggml-cpu-skylakex.dll", "9C98D2676A6BBBFF73756D414B75A11A464ABBE3FFDB8D2BEBFB932462C1BA5E" },
        { "ggml-cpu-sse42.dll", "173B300529EEDEA2816ECD7EB48C6F1F9A681A2B32609E6F1A0C648FD9894B0A" },
        { "ggml-cpu-x64.dll", "9C4DE955026A5D936E01793585FEB5F02FF7DFED66759A018B634963E71B89EE" },
        { "ggml-cpu-zen4.dll", "1F3A993698CE05A357B72408609CFEE938DEF680D7E841BDC87D9D046D80EF29" },
        { "libomp.dll", "1E4222F195D84E7355109D778E751DFE3C085E42C947F7FE3D7853181329DD40" },
        { "LICENSE-LLVM-OpenMP", "FDAD1758A9E1F9D5A81E18879B3406772115EDC92C24BFA36B70C654F325E8E4" },
        { "llama.dll", "ADE7465256CD40484CD6EE576C0ADB380E076B3A6C17AC56BDD56C7FF819559E" },
        { "llama-common.dll", "AF5030A602A84D491AD1F72156CCBD9B656F907BADE3892F34001B159C1BB9CE" },
        { "llama-completion.exe", "61E7DD838CB44475E10210452482C1A4A2C2D6A0687D33F565351CC0FEAAC278" },
        { "llama-completion-impl.dll", "F2B28057EEBFC255EE1E2E4338EAFFA30A3505830201A1B830865DEDC539FF20" },
        { "mtmd.dll", "F56B7F436C8E41656B829F6A8EF541BD742885D5F1ED67EF41AD1AFB24D27BC4" },
    };

    public static bool Installed
    {
        get { return Environment.Is64BitOperatingSystem && Files.Keys.All(n => File.Exists(Path.Combine(Folder,n))); }
    }

    static PackLease Verify(string directory, CancellationToken token)
    {
        var pack = new PackLease(directory, Files.Keys.ToArray());
        try
        {
            foreach (var pair in Files)
                if (pack.FileDigest(pair.Key,token) != pair.Value)
                    throw new InvalidDataException("The local AI files did not pass verification.");
            return pack;
        }
        catch { pack.Dispose(); throw; }
    }

    // Progress counts downloaded bytes, never user input. No prompt enters the installer.
    static async Task Fetch(HttpClient client, string url, long size, string path, long prior,
        IProgress<int> progress, CancellationToken stop)
    {
        using (var response = await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,stop).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            if (response.RequestMessage.RequestUri.Scheme != "https") throw new InvalidDataException();
            using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var cancel = stop.Register(input.Dispose))
            using (var file = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true))
            {
                byte[] bytes = new byte[131072];
                long total = 0;
                int n, shown = -1;
                while ((n = await input.ReadAsync(bytes,0,bytes.Length,stop).ConfigureAwait(false)) != 0)
                {
                    total += n;
                    if (total > size) throw new InvalidDataException();
                    await file.WriteAsync(bytes,0,n,stop).ConfigureAwait(false);
                    int percent = (int)(100L*(prior+total)/(ModelSize+ArchiveSize));
                    if (percent != shown && progress != null) progress.Report(percent);
                    shown = percent;
                }
                if (total != size) throw new InvalidDataException();
            }
        }
    }

    public static async Task Install(IProgress<int> progress, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        if (!Environment.Is64BitOperatingSystem || Directory.Exists(Folder))
            throw new InvalidOperationException("A new local-ai folder and x64 Windows are required.");
        string stage = Folder + "-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            using (var client = new HttpClient(new HttpClientHandler { UseCookies=false }))
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                timeout.CancelAfter(TimeSpan.FromHours(2));
                client.DefaultRequestHeaders.UserAgent.ParseAdd("VoiceDesk/0.5");
                await Fetch(client,RuntimeUrl,ArchiveSize,Path.Combine(stage,"runtime.zip"),0,progress,timeout.Token).ConfigureAwait(false);
                await Fetch(client,ModelUrl,ModelSize,Path.Combine(stage,"model.gguf"),ArchiveSize,progress,timeout.Token).ConfigureAwait(false);
            }
            await Task.Run(() => FinishInstall(stage,stop),stop).ConfigureAwait(false);
        }
        finally
        {
            // Only remove our own named, partial files. Never recursively delete an installation.
            if (Directory.Exists(stage) && (File.GetAttributes(stage) & FileAttributes.ReparsePoint) == 0)
            {
                foreach (string name in Files.Keys.Concat(new[] { "runtime.zip" }))
                    File.Delete(Path.Combine(stage,name));
                Directory.Delete(stage);
            }
        }
    }

    internal static void FinishInstall(string stage, CancellationToken stop)
    {
        using (var pack = new PackLease(stage,new[] {"runtime.zip","model.gguf"}))
        {
            if (pack.FileDigest("runtime.zip",stop) != ArchiveHash) throw new InvalidDataException();
            using (var archive = new ZipArchive(File.OpenRead(Path.Combine(stage,"runtime.zip")),ZipArchiveMode.Read))
            foreach (string name in Files.Keys.Where(n => n != "model.gguf"))
            {
                stop.ThrowIfCancellationRequested();
                var item = archive.GetEntry(name);
                if (item == null) throw new InvalidDataException();
                using (var source = item.Open())
                using (var dest = new FileStream(Path.Combine(stage,name),FileMode.CreateNew,FileAccess.Write))
                    source.CopyTo(dest);
            }
        }
        File.Delete(Path.Combine(stage,"runtime.zip"));
        using (var verified = Verify(stage,stop)) verified.CheckLayout();
        for (int attempt = 0; ; attempt++)
        {
            stop.ThrowIfCancellationRequested();
            try { Directory.Move(stage, Folder); break; }
            catch (IOException) { if (attempt >= 5 || Directory.Exists(Folder)) throw; }
            catch (UnauthorizedAccessException) { if (attempt >= 5) throw; }
            stop.WaitHandle.WaitOne(500);
        }
    }

    const string Instruction =
        "Convert a desktop request into one line of commands in English. Only use these exact forms: " +
        "open notepad, open calculator, open clock, what time is it, what day is it, battery status, " +
        "open file explorer, open sound settings, open display settings, open bluetooth settings, open wifi settings, " +
        "start a 25 minute timer (use 1 to 60 minutes), set an alarm for 7:30 AM (use the requested time with AM or PM). " +
        "You can open a settings page but never change settings, read files or type text. " +
        "Separate steps with ' then '. Put alarms last. For taking notes use open notepad. For arithmetic use open calculator. " +
        "Never invent times or additional actions. If any part is unsupported, unclear or unsafe, return NONE. " +
        "No explanations, quotes, markup or punctuation. Example: I need to write for twenty minutes -> open notepad then start a 20 minute timer";

    public static string ParseOutput(string raw)
    {
        if (String.IsNullOrWhiteSpace(raw) || raw.Length > 2048) throw new InvalidDataException();
        string line = raw.Trim();
        // The pinned completion CLI wraps a finished response. Never accept a truncated prefix.
        const string end = " [end of text]";
        if (!line.StartsWith("> ",StringComparison.Ordinal) || !line.EndsWith(end,StringComparison.Ordinal) ||
            line.Length <= 2 + end.Length) throw new InvalidDataException("Incomplete local plan.");
        line = line.Substring(2,line.Length-2-end.Length).Trim();
        if (line.Length > 400 || line.Any(Char.IsControl) || Plan.Parse(line) == null)
            throw new InvalidDataException("No supported local plan.");
        return line;
    }

    public static Task<string> Suggest(string request, CancellationToken stop)
    {
        if (String.IsNullOrWhiteSpace(request) || request.Length > 400 || request.Any(Char.IsControl) ||
            request.Contains("<|") || request.Contains("|>")) throw new ArgumentException();
        return Task.Run(() => {
            using (var pack = Verify(Folder,stop))
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                var info = new ProcessStartInfo {
                    FileName = Path.Combine(Folder,"llama-completion.exe"), WorkingDirectory = Folder,
                    Arguments = "--offline -m model.gguf -ngl 0 -c 2048 -n 96 -t 6 --temp 0 --no-warmup " +
                        "--simple-io --no-display-prompt --no-escape -cnv -st -sys \"" + Instruction + "\"",
                    UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true,
                    RedirectStandardError=true, RedirectStandardOutput=true, StandardOutputEncoding=Encoding.UTF8
                };
                // Keep developer credentials, runtime overrides and other PATH entries out of the child.
                info.EnvironmentVariables.Clear();
                info.EnvironmentVariables["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                info.EnvironmentVariables["PATH"] = Environment.SystemDirectory;
                pack.CheckLayout();
                stop.ThrowIfCancellationRequested();
                timeout.CancelAfter(90000);
                using (var child = Process.Start(info))
                using (timeout.Token.Register(() => {
                    try { if (!child.HasExited) child.Kill(); }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }))
                {
                    var output = child.StandardOutput.ReadToEndAsync();
                    child.BeginErrorReadLine();
                    var bytes = Encoding.UTF8.GetBytes(request.Trim() + "\n");
                    using (var stdin = child.StandardInput.BaseStream) stdin.Write(bytes,0,bytes.Length);
                    if (!child.WaitForExit(93000)) throw new TimeoutException();
                    stop.ThrowIfCancellationRequested();
                    if (timeout.IsCancellationRequested) throw new TimeoutException();
                    if (child.ExitCode != 0) throw new InvalidOperationException("Local model failed.");
                    return ParseOutput(output.GetAwaiter().GetResult());
                }
            }
        },stop);
    }
}
