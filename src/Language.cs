using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

// This parser runs on user input only. It cannot name executables, call tools,
// grant approval, or reduce a partially understood request to a smaller plan.
public static class Language
{
    static readonly string[] Hindi = (
        "एक दो तीन चार पाँच छह सात आठ नौ दस ग्यारह बारह तेरह चौदह पंद्रह सोलह सत्रह अठारह उन्नीस बीस " +
        "इक्कीस बाईस तेईस चौबीस पच्चीस छब्बीस सत्ताईस अट्ठाईस उनतीस तीस इकतीस बत्तीस तैंतीस चौंतीस पैंतीस " +
        "छत्तीस सैंतीस अड़तीस उनतालीस चालीस इकतालीस बयालीस तैंतालीस चवालीस पैंतालीस छियालीस सैंतालीस " +
        "अड़तालीस उनचास पचास इक्यावन बावन तिरपन चौवन पचपन छप्पन सत्तावन अट्ठावन उनसठ साठ"
    ).Normalize().Split(' ');
    static readonly string[] Roman = (
        "ek do teen chaar paanch chhe saat aath nau das gyarah barah terah chaudah pandrah solah satrah atharah unnis bees " +
        "ikkis bais teis chaubis pachis chhabbis sattais atthais untis tees ikattis battis taintis chauntis paintis " +
        "chhattis saintis adtis untalis chalis iktalis bayalis taintalis chawalis paintalis chhiyalis saintalis " +
        "adtalis unchas pachas ikyavan bavan tirpan chauvan pachpan chhappan sattavan atthavan unsath"
    ).Split(' ');

    public static string Normalize(string source)
    {
        if (String.IsNullOrWhiteSpace(source) || source.Length > 400 ||
            Regex.IsMatch(source, @"[\p{C}\p{Zl}\p{Zp}]")) return source;

        string line = Regex.Replace(source.Normalize(NormalizationForm.FormC).Trim().ToLowerInvariant(), @"\p{Zs}+", " ");
        line = Regex.Replace(line, "[०-९]", digit => ((char)('0' + digit.Value[0] - '०')).ToString());
        string[] parts = Regex.Split(line, @",? (?:and then|then|and|aur phir|aur|phir|और फिर|और|फिर) ");
        if (parts.Length > 5) return source;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 100) return source;
            string value = Step(parts[i]);
            if (value == null || Command.Parse(value) == null) return source;
            parts[i] = value;
        }
        string plan = String.Join(" then ", parts);
        return Plan.Parse(plan) == null ? source : plan;
    }

    static string Step(string text)
    {
        // Strip only recognized, bounded utterance framing, never substrings.
        text = Regex.Replace(text, @"[.?!।]\z", "");
        text = Regex.Replace(text, @"\A(?:(?:can|could|would) you )?(?:please |कृपया |ज़रा |जरा |zara )?", "");
        text = Regex.Replace(text, @",? please\z", "");
        if (Command.Parse(text) != null) return text;
        switch (text)
        {
            case "what's the time": case "what is the time": case "current time":
            case "time batao": case "kitne baje hain": case "kitne baje hai": case "kitna time hua hai":
            case "अभी कितने बजे हैं": case "कितने बजे हैं": case "कितने बजे है":
            case "टाइम बताओ": case "समय बताओ": case "मुझे समय बताओ": return "what time is it";
            case "what's the date": case "what's today's date": case "what is today's date":
            case "aaj kya tarikh hai": case "aaj kaun sa din hai": case "date batao":
            case "आज कौन सा दिन है": case "आज क्या तारीख है": case "तारीख बताओ":
            case "आज की तारीख बताओ": case "आज की डेट क्या है": return "what day is it";
            case "check my battery": case "battery level": case "what is my battery level":
            case "battery kitni hai": case "kitni battery bachi hai": case "battery kitni bachi hai":
            case "बैटरी कितनी है": case "कितनी बैटरी बची है": case "बैटरी कितनी बची है":
            case "बैटरी बताओ": return "battery status";
        }

        Match app = Regex.Match(text,
            @"\A(?:(?:open|launch|start) (?:the )?(\S+)(?: app)?|(\S+|नोट पैड) (?:खोलो|खोल दो|खोलिए|ओपन करो|ओपन कर दो|kholo|khol do|open karo|open kar do))\z");
        if (app.Success)
        {
            switch (app.Groups[1].Value + app.Groups[2].Value)
            {
                case "notepad": case "नोटपैड": case "नोट पैड": case "नोटपेड": return "open notepad";
                case "calculator": case "calc": case "कैलकुलेटर": case "कैल्कुलेटर": return "open calculator";
                case "clock": case "ghadi": case "घड़ी": case "क्लॉक": return "open clock";
            }
        }

        Match timer = Regex.Match(text,
            @"\A(?:(?:start|set) (?:a )?(.+?)[ -]minute timer|(?:start|set) (?:a )?timer for (.+?) (?:minutes?|mins?)|" +
            @"(.+?) (?:मिनट|minute|minutes) (?:का |ka |के लिए |ke liye )?(?:टाइमर|timer) (?:लगाओ|लगा दो|सेट करो|सेट कर दो|चालू करो|lagao|laga do|set karo|set kar do|chalu karo))\z");
        if (timer.Success)
        {
            int minutes = Number(timer.Groups[1].Value + timer.Groups[2].Value + timer.Groups[3].Value);
            return minutes > 0 && minutes <= 60 ?
                "start a " + minutes.ToString(CultureInfo.InvariantCulture) + " minute timer" : null;
        }

        Match alarm = Regex.Match(text, @"\A(?:set (?:an )?alarm (?:for|at)|wake me up at) (.+?) ?([ap]\.? ?m)\z");
        if (alarm.Success)
            return "set an alarm for " + alarm.Groups[1].Value + " " + alarm.Groups[2].Value;

        Match local = Regex.Match(text,
            @"\A(सुबह|शाम|रात|subah|shaam|sham|raat) (\S+) (?:बजे|baje) (?:का |ka |के लिए |ke liye )?(?:अलार्म|alarm) (?:लगाओ|लगा दो|सेट करो|सेट कर दो|lagao|laga do|set karo|set kar do)\z");
        if (!local.Success) return null;
        string[] time = local.Groups[2].Value.Split(':');
        if (time.Length > 2 || (time.Length == 2 && !Regex.IsMatch(time[1], @"\A[0-5][0-9]\z"))) return null;
        int hour = Number(time[0]);
        bool morning = local.Groups[1].Value == "सुबह" || local.Groups[1].Value == "subah";
        // Do not infer AM/PM for midnight, noon, or ambiguous late-night hours.
        if (hour < (morning ? 1 : 4) || hour > 11) return null;
        return "set an alarm for " + hour.ToString(CultureInfo.InvariantCulture)
            + (time.Length == 2 ? ":" + time[1] : "") + (morning ? " am" : " pm");
    }

    static int Number(string token)
    {
        if (Regex.IsMatch(token, @"\A[0-9]{1,2}\z")) return Int32.Parse(token, CultureInfo.InvariantCulture);
        if (token == "पांच" || token == "panch") return 5;
        if (token == "छः" || token == "छह" || token == "che") return 6;
        if (token == "चार" || token == "char") return 4;
        if (token == "पन्द्रह" || token == "pandra") return 15;
        if (token == "pachchis") return 25;
        int n = Array.IndexOf(Command.Numbers, token);
        if (n > 0) return n;
        n = Array.IndexOf(Hindi, token);
        return n >= 0 ? n + 1 : Array.IndexOf(Roman, token) + 1;
    }
}
