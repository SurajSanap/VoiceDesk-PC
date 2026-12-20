using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// Only a final user utterance or submitted text enters this parser. UI labels never do.
public enum LiveIntent { Other, Find, Next, Previous, Again, Press, Calculate, Stop }

public sealed class LiveRequest
{
    public readonly LiveIntent Intent;
    public readonly string Target;
    LiveRequest(LiveIntent intent, string target = "") { Intent = intent; Target = target; }

    static string Words(string text)
    {
        return Regex.Replace(text.ToLowerInvariant().Trim(), @"\s+", " ");
    }

    public static LiveRequest Parse(string source)
    {
        var other = new LiveRequest(LiveIntent.Other);
        if (String.IsNullOrWhiteSpace(source) || source.Length > 400 || source.Any(Char.IsControl)) return other;
        var s = Regex.Replace(Words(source).TrimEnd('?', '.', '!'), @"^(?:please |can you |could you )", "");
        switch (s)
        {
            case "cancel": case "stop": case "stop listening": case "never mind": return new LiveRequest(LiveIntent.Stop);
            case "next": case "next one": case "show the next one": return new LiveRequest(LiveIntent.Next);
            case "back": case "previous": case "previous one": return new LiveRequest(LiveIntent.Previous);
            case "again": case "show it again": case "point to it": return new LiveRequest(LiveIntent.Again);
            case "do it": case "click it": case "press it": case "click that": case "press that":
                return new LiveRequest(LiveIntent.Press);
        }

        s = Regex.Replace(s, @"\b(twenty|thirty|forty|fifty)-(?=[a-z])", "$1 ");
        var math = Regex.Match(s, @"^(?:calculate|compute|what is) (.+?)\s*(\+|\-|\*|×|(?<![a-z])x(?![a-z])|/|÷| plus | minus | times | multiplied by | divided by )\s*(.+)$");
        if (math.Success)
        {
            string a = Number(math.Groups[1].Value.Trim()), b = Number(math.Groups[3].Value.Trim());
            if (a == null || b == null) return other;
            string op = math.Groups[2].Value.Trim();
            op = (op == "+" || op == "plus") ? "+" : (op == "-" || op == "minus") ? "-" :
                (op == "/" || op == "÷" || op == "divided by") ? "/" : "*";
            if (op == "/" && b == "0") return other;
            return new LiveRequest(LiveIntent.Calculate, "C" + a + op + b + "=");
        }

        var match = Regex.Match(s, @"^(show me|show|highlight|find|point to|where is|where's|where do i find|click|press) (?:the )?(.{1,80}?)$");
        if (!match.Success) return other;
        string name = Regex.Replace(match.Groups[2].Value, @" (button|tab|menu item)$", "").Trim();
        if (name.Length == 0) return other;
        string verb = match.Groups[1].Value;
        return new LiveRequest(verb == "click" || verb == "press" ? LiveIntent.Press : LiveIntent.Find, name);
    }

    static string Number(string value)
    {
        if (Regex.IsMatch(value, @"^(0|[1-9][0-9]{0,4})$")) return value;
        if (value == "zero") return "0";
        int n = Array.IndexOf(Command.Numbers, value.Replace('-', ' '));
        return n > 0 ? n.ToString(CultureInfo.InvariantCulture) : null;
    }

    public static string SafeLabel(string value)
    {
        if (String.IsNullOrWhiteSpace(value) || value.Length > 100 ||
            value.Any(c => Char.IsControl(c) || Char.GetUnicodeCategory(c) == UnicodeCategory.Format ||
                Char.GetUnicodeCategory(c) == UnicodeCategory.LineSeparator ||
                Char.GetUnicodeCategory(c) == UnicodeCategory.ParagraphSeparator)) return "";
        return value.Trim();
    }

    public static int Score(string name, string query)
    {
        if (String.IsNullOrWhiteSpace(query) || SafeLabel(name) == "") return 0;
        string a = Words(name), b = Words(query);
        if (a == b) return 4;
        string[] wanted = Tokens(b), available = Tokens(a);
        if (wanted.Length == 0 || !wanted.All(t => available.Contains(t))) return 0;
        if (available.SequenceEqual(wanted)) return 3;
        return available.Take(wanted.Length).SequenceEqual(wanted) ? 2 : 1;
    }

    static string[] Tokens(string text)
    {
        return Regex.Split(text, @"[^\p{L}\p{M}\p{Nd}]+").Where(x => x.Length != 0).ToArray();
    }
}

public static class CalculatorKeys
{
    static readonly Dictionary<char,string> Keys = new Dictionary<char,string> {
        {'C',"clearButton"}, {'+',"plusButton"}, {'-',"minusButton"}, {'*',"multiplyButton"},
        {'/',"divideButton"}, {'=',"equalButton"}
    };

    public static string Id(char key)
    {
        if (key >= '0' && key <= '9') return "num" + key + "Button";
        string id;
        return Keys.TryGetValue(key, out id) ? id : null;
    }

    public static char Key(string id)
    {
        foreach (char key in "0123456789C+-*/=") if (id == Id(key)) return key;
        return '\0';
    }

    public static string Display(string keys)
    {
        return String.Join("  ", keys.Select(c => c == 'C' ? "Clear" : c == '*' ? "×" : c == '/' ? "÷" : c.ToString()));
    }

    public static bool Valid(string keys)
    {
        return !String.IsNullOrEmpty(keys) && keys.Length <= 13 &&
            (keys.Length == 1 ? Id(keys[0]) != null :
            Regex.IsMatch(keys, @"\AC(0|[1-9][0-9]{0,4})[+\-*/](0|[1-9][0-9]{0,4})=\z") && !keys.EndsWith("/0="));
    }
}
