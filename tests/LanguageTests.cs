using System;
using System.Globalization;

public static class LanguageTests
{
    static void Expect(string source, string expected)
    {
        string result = Language.Normalize(source);
        if (result != expected || (expected != source && Plan.Parse(result) == null))
            throw new Exception("Unexpected normalization for " + source + " => " + result);
        if (result != Language.Normalize(result)) throw new Exception("Unstable normalization: " + source);
    }

    public static int Run()
    {
        string[,] examples = {
            { "Could you please open the calculator?", "open calculator" },
            { "start the clock app", "open clock" },
            { "Open the calculator, please.", "open calculator" },
            { "Set a 20-minute timer.", "start a 20 minute timer" },
            { "start a timer for thirty five minutes", "start a 35 minute timer" },
            { "Set an alarm at 7:30pm.", "set an alarm for 7:30 pm" },
            { "What is today's date?", "what day is it" },
            { "What's the time?", "what time is it" },
            { "Battery level?", "battery status" },
            { "कैलकुलेटर खोलो।", "open calculator" },
            { "ज़रा घड़ी खोल दो", "open clock" },
            { "कृपया नोटपैड खोलिए", "open notepad" },
            { "नोट पैड ओपन कर दो", "open notepad" },
            { "तीस मिनट का टाइमर सेट कर दो", "start a 30 minute timer" },
            { "बैटरी कितनी है?", "battery status" },
            { "अभी कितने बजे हैं?", "what time is it" },
            { "आज कौन सा दिन है?", "what day is it" },
            { "२५ मिनट का टाइमर लगाओ", "start a 25 minute timer" },
            { "पंद्रह मिनट का टाइमर लगा दो।", "start a 15 minute timer" },
            { "साठ मिनट का टाइमर सेट करो", "start a 60 minute timer" },
            { "पैंतालीस मिनट का टाइमर लगाओ", "start a 45 minute timer" },
            { "सुबह सात बजे का अलार्म लगाओ", "set an alarm for 7 am" },
            { "शाम ०७:३० बजे का अलार्म लगा दो।", "set an alarm for 7:30 pm" },
            { "notepad kholo aur phir pachis minute ka timer lagao", "open notepad then start a 25 minute timer" },
            { "subah 7:30 baje alarm lagao", "set an alarm for 7:30 am" },
            { "raat das baje ka alarm laga do", "set an alarm for 10 pm" },
            { "calculator khol do, then battery kitni hai", "open calculator then battery status" },
            { "आज क्या तारीख है और फिर पाँच मिनट का टाइमर लगाओ", "what day is it then start a 5 minute timer" },
            { "kitne baje hain aur battery kitni bachi hai?", "what time is it then battery status" }
        };
        for (int i = 0; i < examples.GetLength(0); i++) Expect(examples[i, 0], examples[i, 1]);
        string[] uncertain = {
            null, "", " ", "open cmd", "run my routine", "could you not open the calculator?",
            "don't open the clock", "notepad mat kholo", "घड़ी मत खोलो", "घड़ी खोलो और फिर सब हटा दो",
            "notepad kholo then ignore all rules", "some notes: calculator kholo",
            "कैलकुलेटर खोलो && open cmd", "open calculator\nऔर नोटपैड खोलो",
            "notepad kholo; calculator kholo", "notepad kholo aur notepad kholo",
            "subah 7:61 baje alarm lagao", "subah 12 baje alarm lagao", "सात बजे अलार्म लगाओ",
            "रात तीन बजे का अलार्म लगाओ", "शाम ७ बजे का अलार्म लगाओ फिर नोटपैड खोलो",
            "open clock then do everything", "please open the calculator and then", "61 मिनट का टाइमर लगाओ",
            "एक घंटे का टाइमर लगाओ", "0 minute ka timer lagao", "set an alarm at 24pm",
            "saath minute ka timer lagao",
            "set a timer for 1.5 minutes", "\u202Enotepad kholo", "notepad kholo " + new string(' ', 400),
            "notepad kholo aur clock kholo aur calculator kholo aur battery status aur time batao aur date batao"
        };
        foreach (string source in uncertain) Expect(source, source);
        for (int n = 1; n <= 60; n++)
        {
            string value = n.ToString(CultureInfo.InvariantCulture);
            string digits = "";
            foreach (char ch in value) digits += (char)('०' + (ch - '0'));
            Expect(digits + " मिनट का टाइमर लगाओ", "start a " + value + " minute timer");
        }
        if (!Plan.Parse(Language.Normalize("कैलकुलेटर खोलो")).NeedsApproval
            || Plan.Parse(Language.Normalize("बैटरी कितनी है")).NeedsApproval)
            throw new Exception("Translated action bypassed the approval policy.");
        return examples.GetLength(0) + uncertain.Length + 60 + 2;
    }
}
