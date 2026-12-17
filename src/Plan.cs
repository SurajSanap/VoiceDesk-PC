using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

public sealed class Plan
{
    readonly Command[] steps;
    Plan(Command[] commands) { steps = commands; }
    public bool NeedsApproval { get { return steps.Any(c => !c.IsQuery); } }
    public bool HasTimer { get { return steps.Any(c => c.Kind == Operation.Timer); } }
    public string Preview
    {
        get { return String.Join(Environment.NewLine, steps.Select((c,i) => (i+1) + ". " + c.Describe())); }
    }

    public static Plan Parse(string source)
    {
        if (String.IsNullOrWhiteSpace(source) || source.Length > 400) return null;
        string[] parts = Regex.Split(source.Trim().ToLowerInvariant(), @"\s+(?:and then|then|and)\s+");
        if (parts.Length > 5) return null;
        var commands = parts.Select(Command.Parse).ToArray();
        if (commands.Any(c => c == null)) return null;
        if (commands.Select(c => c.Kind).Distinct().Count() != commands.Length) return null;
        // Keep the native draft visible until the user saves or cancels it.
        if (commands.Take(commands.Length - 1).Any(c => c.Kind == Operation.Alarm)) return null;
        return new Plan(commands);
    }

    public async Task<string> Run(Func<string,bool> approve, Func<Command,Task<string>> dispatch,
        Action<string> progress, CancellationToken stop)
    {
        if (stop.IsCancellationRequested || (NeedsApproval && !approve(Preview)))
            return "Canceled. No action taken.";
        var log = new List<string>();
        foreach (var step in steps)
        {
            try
            {
                stop.ThrowIfCancellationRequested();
                progress(String.Join(Environment.NewLine, log.Concat(new[] { "Working: " + step.Describe() })));
                stop.ThrowIfCancellationRequested();
                string result = step.Kind == Operation.Battery ? Desktop.Battery() :
                    step.IsQuery ? DateTime.Now.ToString(step.Kind == Operation.Time ? "T" : "D")
                    : await dispatch(step);
                log.Add((log.Count + 1) + ". " + result);
            }
            catch (Exception error)
            {
                string detail = error is ClockException ? error.Message :
                    error is OperationCanceledException ? "Canceled." : "Could not verify " + step.Kind + ".";
                log.Add(detail + " Stopped. Check for partial changes before retrying.");
                break;
            }
        }
        return String.Join(Environment.NewLine, log);
    }
}

public sealed class Routines
{
    readonly string path;
    readonly SortedDictionary<string,string> items = new SortedDictionary<string,string>(StringComparer.Ordinal);
    public string[] Names { get { return items.Keys.ToArray(); } }

    public Routines(string file)
    {
        path = file;
        if (!File.Exists(file)) return;
        if (new FileInfo(file).Length > 32768) throw new InvalidDataException();
        foreach (string line in File.ReadAllLines(file))
        {
            string[] pair = line.Split('=');
            if (pair.Length != 2 || !Valid(pair[0], pair[1]) || items.ContainsKey(pair[0]))
                throw new InvalidDataException();
            items.Add(pair[0], pair[1]);
        }
    }

    bool Valid(string name, string body)
    {
        return (items.Count < 20 || items.ContainsKey(name)) && name.Length <= 32
            && Regex.IsMatch(name, @"\A[a-z]+( [a-z]+){0,3}\z")
            && body.IndexOfAny(new[] {'\r','\n','='}) < 0 && Plan.Parse(body) != null;
    }

    public string Get(string name) { return items.ContainsKey(name) ? items[name] : null; }

    public void Change(string name, string body)
    {
        if (body == null ? !items.ContainsKey(name) : !Valid(name, body))
            throw new ArgumentException("Use 1-4 English words, up to 32 letters and spaces, and a valid plan. Limit 20 routines.");
        var next = new SortedDictionary<string,string>(items, StringComparer.Ordinal);
        if (body == null) next.Remove(name); else next[name] = body;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllLines(tmp, next.Select(p => p.Key + "=" + p.Value));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        if (body == null) items.Remove(name); else items[name] = body;
    }
}
