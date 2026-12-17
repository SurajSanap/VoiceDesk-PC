using System;
using System.Globalization;
using System.Text.RegularExpressions;

public enum Operation { Time, Clock, Calculator, Alarm }

public sealed class Command
{
    public readonly Operation Kind;
    public readonly string Target;
    private Command(Operation kind, string target = null) { Kind = kind; Target = target; }

    public static readonly string[] Hours = "one two three four five six seven eight nine ten eleven twelve".Split(' ');
    public static readonly string[] Simple = { "open clock", "open calculator", "what time is it" };

    public static Command Parse(string text)
    {
        if (String.IsNullOrWhiteSpace(text) || text.Length > 100) return null;
        string s = Regex.Replace(text.Trim().ToLowerInvariant(), @"\s+", " ");
        if (s == Simple[0]) return new Command(Operation.Clock);
        if (s == Simple[1]) return new Command(Operation.Calculator);
        if (s == Simple[2] || s == Simple[2]+"?") return new Command(Operation.Time);
        Match m = Regex.Match(s, @"^set an alarm for ([a-z]+|0?[1-9]|1[012])(?::([0-5][0-9]))? ([ap])\.? ?m\.?$");
        if (!m.Success) return null;
        int hour;
        if (!Int32.TryParse(m.Groups[1].Value, out hour))
            hour = Array.IndexOf(Hours, m.Groups[1].Value) + 1;
        if (hour == 0) return null;
        hour = hour % 12 + (m.Groups[3].Value == "p" ? 12 : 0);
        return new Command(Operation.Alarm, hour.ToString("00", CultureInfo.InvariantCulture)
            + ":" + (m.Groups[2].Success ? m.Groups[2].Value : "00"));
    }

    public string Execute(Func<string,bool> approve, Func<Command,string> run)
    {
        if (Kind == Operation.Time) return DateTime.Now.ToString("T");
        string action = Kind == Operation.Alarm
            ? "Open Windows Clock and fill a new alarm at " + Target + " (24-hour local time)?\nReview and save it yourself in Clock."
            : "Open " + Kind + "?";
        return approve(action) ? run(this) : "Canceled. No action taken.";
    }
}
