using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml;
using System.Xml.Linq;

// One request can return one proposed plan. This layer never dispatches commands.
public sealed class Planner
{
    readonly bool gemini;
    readonly string marker = Guid.NewGuid().ToString("N") + " ";
    int sent, consumed;
    public readonly string Endpoint;
    public readonly string Model;
    public readonly string Prompt;
    const int Limit = 65536;

    public Planner(bool useGemini, string request)
    {
        if (String.IsNullOrWhiteSpace(request) || request.Length > 400 || request.Any(Char.IsControl))
            throw new ArgumentException("Enter a single-line request of up to 400 characters.");
        gemini = useGemini;
        Model = gemini ? "gemini-3.6-flash" : "gpt-4.1-mini";
        Endpoint = gemini ? "https://generativelanguage.googleapis.com/v1beta/models/" + Model + ":generateContent"
            : "https://api.openai.com/v1/responses";
        Prompt = "Translate the user request into a single line using only these exact commands: "
            + "open notepad, open calculator, open clock, what time is it, what day is it, battery status, "
            + "open file explorer, open sound settings, open display settings, open bluetooth settings, open wifi settings, "
            + "start a 25 minute timer (replace 25 with 1 to 60), set an alarm for 7:30 AM (replace time, include AM or PM). "
            + "Join at most five distinct commands with ' then '. Alarm must come last. "
            + "Reject unsupported, ambiguous or partially unsupported requests by returning NONE. "
            + "Do not add actions. No markup or commentary. Prefix the line with this exact ID and a space: "
            + marker.Trim() + "\nUser request: " + request;
    }

    public string Payload()
    {
        var json = new JavaScriptSerializer();
        if (gemini)
            return json.Serialize(new { contents = new[] { new { parts = new[] { new { text = Prompt } } } } });
        return json.Serialize(new { model = Model, input = Prompt, store = false, max_output_tokens = 200 });
    }

    public async Task<string> Suggest(string key, CancellationToken token)
    {
        if (Interlocked.Exchange(ref sent, 1) != 0 || String.IsNullOrWhiteSpace(key)
            || key.Length > 512 || key.Any(c => c <= 32 || c >= 127)) throw new InvalidOperationException();
        using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }))
        using (var message = new HttpRequestMessage(HttpMethod.Post, Endpoint))
        {
            client.MaxResponseContentBufferSize = Limit;
            client.Timeout = TimeSpan.FromSeconds(30);
            message.Headers.Add(gemini ? "x-goog-api-key" : "Authorization", gemini ? key : "Bearer " + key);
            message.Content = new StringContent(Payload(), Encoding.UTF8, "application/json");
            using (var response = await client.SendAsync(message, token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                byte[] bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                return Read(bytes);
            }
        }
    }

    static XElement Field(XElement parent, string name, string type)
    {
        var item = parent.Elements(name).Single();
        if ((string)item.Attribute("type") != type) throw new InvalidDataException();
        return item;
    }

    static XElement Only(XElement parent, string array)
    {
        return Field(Field(parent, array, "array"), "item", "object");
    }

    static string Text(XElement parent, string name)
    {
        return Field(parent, name, "string").Value;
    }

    public string Read(byte[] bytes)
    {
        if (Interlocked.Exchange(ref consumed, 1) != 0 || bytes == null || bytes.Length > Limit)
            throw new InvalidDataException();
        using (var reader = JsonReaderWriterFactory.CreateJsonReader(bytes,
            new XmlDictionaryReaderQuotas { MaxDepth = 16, MaxStringContentLength = 8192 }))
        {
            var root = XElement.Load(reader);
            XElement part;
            if (gemini)
            {
                var candidate = Only(root, "candidates");
                if (Text(candidate, "finishReason") != "STOP") throw new InvalidDataException();
                part = Only(Field(candidate, "content", "object"), "parts");
                if (part.Elements().Count() != 1) throw new InvalidDataException();
            }
            else
            {
                var message = Only(root, "output");
                if (Text(root, "status") != "completed" || Text(message, "type") != "message"
                    || Text(message, "role") != "assistant") throw new InvalidDataException();
                part = Only(message, "content");
                if (Text(part, "type") != "output_text") throw new InvalidDataException();
            }
            string line = Text(part, "text").Trim();
            if (!line.StartsWith(marker, StringComparison.Ordinal) || line.Any(Char.IsControl))
                throw new InvalidDataException();
            string source = line.Substring(marker.Length);
            if (Plan.Parse(source) == null) throw new InvalidDataException();
            return source;
        }
    }
}
