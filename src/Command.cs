using System;
using System.Globalization;
using System.Text.RegularExpressions;

public enum Operation { Time, Date, Clock, Calculator, Alarm, Notepad, Timer, Battery, Explorer, Sound, Bluetooth, Display, Wifi }

public sealed class Command
{
    public readonly Operation Kind;
    public readonly string Target;
    private Command(Operation kind, string target = null) { Kind = kind; Target = target; }

    public static readonly string[] Hours = "one two three four five six seven eight nine ten eleven twelve".Split(' ');
    public static readonly string[] Simple = { "open clock", "open calculator", "what time is it", "open notepad", "what day is it", "battery status",
        "open file explorer", "open sound settings", "open bluetooth settings", "open display settings", "open wifi settings" };
    public static readonly string[] More = { "launch clock", "launch calculator", "tell me the time", "launch notepad", "what is the date", "how much battery is left" };
    public static readonly string[] Numbers = BuildNumbers();

    static string[] BuildNumbers()
    {
        var values = new string[61];
        Array.Copy(Hours, 0, values, 1, Hours.Length);
        Array.Copy("thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' '), 0, values, 13, 7);
        string[] tens = { "", "", "twenty", "thirty", "forty", "fifty", "sixty" };
        for (int n = 20; n <= 60; n++)
            values[n] = tens[n / 10] + (n % 10 == 0 ? "" : " " + values[n % 10]);
        return values;
    }

    public static Command Parse(string text)
    {
        if (String.IsNullOrWhiteSpace(text) || text.Length > 100) return null;
        string s = Regex.Replace(text.Trim().ToLowerInvariant(), @"\s+", " ");
        if (s.StartsWith("please ", StringComparison.Ordinal)) s = s.Substring(7);
        if (s.EndsWith("?") && s.StartsWith("how much battery")) s = s.Substring(0, s.Length-1);
        int alias = Array.IndexOf(More, s);
        if (alias >= 0) s = Simple[alias];
        s = Regex.Replace(s, @"^set (?:a )?timer for (.+) minutes?$", "start a $1 minute timer");
        s = Regex.Replace(s, @"^(?:wake me up at|set alarm for) ", "set an alarm for ");
        if (s == Simple[0]) return new Command(Operation.Clock);
        if (s == Simple[1]) return new Command(Operation.Calculator);
        if (s == Simple[2] || s == Simple[2]+"?") return new Command(Operation.Time);
        if (s == Simple[3]) return new Command(Operation.Notepad);
        if (s == Simple[4] || s == Simple[4]+"?") return new Command(Operation.Date);
        if (s == Simple[5]) return new Command(Operation.Battery);
        if (s == Simple[6]) return new Command(Operation.Explorer);
        if (s == Simple[7]) return new Command(Operation.Sound);
        if (s == Simple[8]) return new Command(Operation.Bluetooth);
        if (s == Simple[9]) return new Command(Operation.Display);
        if (s == Simple[10] || s == "open wi-fi settings") return new Command(Operation.Wifi);
        Match timer = Regex.Match(s, @"^start a ([0-9]{1,2}|[a-z]+(?: [a-z]+)?) minute timer$");
        if (timer.Success)
        {
            int minutes;
            if (!Int32.TryParse(timer.Groups[1].Value, out minutes))
                minutes = Array.IndexOf(Numbers, timer.Groups[1].Value);
            return minutes < 1 || minutes > 60 ? null : new Command(Operation.Timer, minutes.ToString(CultureInfo.InvariantCulture));
        }
        Match m = Regex.Match(s, @"^set an alarm for ([a-z]+|0?[1-9]|1[012])(?::([0-5][0-9])| ((?:oh )?[a-z]+(?: [a-z]+)?))? ([ap])\.? ?m\.?$");
        if (!m.Success) return null;
        int hour;
        if (!Int32.TryParse(m.Groups[1].Value, out hour))
            hour = Array.IndexOf(Hours, m.Groups[1].Value) + 1;
        if (hour == 0) return null;
        hour = hour % 12 + (m.Groups[4].Value == "p" ? 12 : 0);
        string minute = m.Groups[2].Success ? m.Groups[2].Value : "00";
        if (m.Groups[3].Success)
        {
            string words = m.Groups[3].Value;
            bool oh = words.StartsWith("oh ", StringComparison.Ordinal);
            int value = Array.IndexOf(Numbers, oh ? words.Substring(3) : words);
            if (value < 1 || value >= 60 || oh != (value < 10)) return null;
            minute = value.ToString("00", CultureInfo.InvariantCulture);
        }
        return new Command(Operation.Alarm, hour.ToString("00", CultureInfo.InvariantCulture)
            + ":" + minute);
    }

    public bool IsQuery { get { return Kind == Operation.Time || Kind == Operation.Date || Kind == Operation.Battery; } }

    public string Describe()
    {
        if (Kind == Operation.Battery) return "Check battery and power source";
        if (IsQuery) return "Show local " + Kind;
        if (Kind == Operation.Timer) return "Start a " + Target + " minute timer in VoiceDesk";
        if (Kind == Operation.Alarm) return "Prepare " + Target + " in Clock (24-hour local time). You must save it.";
        if (Kind == Operation.Explorer) return "Open File Explorer";
        if (Kind == Operation.Wifi) return "Open Wi-Fi settings";
        if (Kind == Operation.Sound || Kind == Operation.Bluetooth || Kind == Operation.Display)
            return "Open " + Kind + " settings";
        return "Open " + Kind;
    }
}
