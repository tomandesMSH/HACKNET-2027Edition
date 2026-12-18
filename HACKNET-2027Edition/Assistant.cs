using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HACKNET_2027Edition;

/// <summary>
/// Talks to any OpenAI-compatible chat completions API (OpenRouter by default,
/// or a local server such as Ollama or LM Studio). Keeps a short conversation
/// history so follow-up questions work, and sends the game snapshot with each question.
/// </summary>
internal sealed class Assistant
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(120) };

    private readonly Settings _settings;
    private readonly string _systemPrompt;
    private readonly List<JObject> _history = new();
    private readonly object _lock = new();

    public Assistant(Settings settings)
    {
        _settings = settings;
        _systemPrompt = LoadGuide().Replace("{COMMAND}", settings.CommandName);
    }

    public void Reset()
    {
        lock (_lock) _history.Clear();
    }

    public async Task<string> AskAsync(string question, string gameState, bool hintMode)
    {
        var userText = new StringBuilder()
            .AppendLine(gameState)
            .AppendLine(hintMode ? "Hint mode: give only a short nudge, not the full solution or exact commands." : "")
            .Append("Player: ").Append(question)
            .ToString();
        var userMessage = Message("user", userText);

        var messages = new JArray { Message("system", _systemPrompt) };
        lock (_lock) foreach (var m in _history) messages.Add(m);
        messages.Add(userMessage);

        var body = new JObject
        {
            ["model"] = _settings.Model,
            ["messages"] = messages,
            ["max_tokens"] = 2000,
            ["temperature"] = 0.4,
        };
        // OpenRouter tries these models in order if the first is unavailable or rate limited.
        var fallbacks = _settings.FallbackModels.Where(m => m != _settings.Model).ToList();
        if (fallbacks.Count > 0 && _settings.BaseUrl.Contains("openrouter.ai"))
            body["models"] = new JArray(new[] { _settings.Model }.Concat(fallbacks));

        using var request = new HttpRequestMessage(HttpMethod.Post, _settings.BaseUrl.TrimEnd('/') + "/chat/completions")
        {
            Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"),
        };
        if (!string.IsNullOrEmpty(_settings.ApiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        // Optional OpenRouter attribution headers; they identify the app, not the player.
        request.Headers.TryAddWithoutValidation("X-Title", "HACKNET-2027Edition");

        using var response = await Http.SendAsync(request).ConfigureAwait(false);
        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new ApiException((int)response.StatusCode, ExtractError(json));

        var parsed = JObject.Parse(json);
        if (parsed["error"] != null) throw new ApiException(0, ExtractError(json));

        string answer = CleanAnswer((string)parsed.SelectToken("choices[0].message.content") ?? "");
        if (answer.Length == 0) answer = "(no answer - try asking again)";

        lock (_lock)
        {
            _history.Add(userMessage);
            _history.Add(Message("assistant", answer));
            int maxMessages = Math.Max(1, _settings.MaxTurns) * 2;
            while (_history.Count > maxMessages) _history.RemoveRange(0, 2);
        }
        return answer;
    }

    public static string DescribeError(Exception e, string commandName)
    {
        e = e is AggregateException ae ? ae.Flatten().InnerException ?? e : e;
        return e switch
        {
            ApiException { Status: 401 } =>
                $"AI: no valid API key. Run tools/set-api-key.ps1 or set ApiKey in BepInEx/config/hacknet-2027edition.cfg, then restart Hacknet.",
            ApiException { Status: 429 } =>
                "AI: the free model is busy or you hit today's free limit. Wait a bit and try again.",
            ApiException { Status: 402 } =>
                "AI: this model needs credits. Use a free model (its name ends in :free) in hacknet-2027edition.cfg.",
            ApiException api => "AI: the service returned an error: " + api.Message,
            TaskCanceledException => "AI: the request timed out. Try again.",
            HttpRequestException => "AI: couldn't reach the AI service. Check your internet connection (or that your local server is running).",
            _ => "AI: request failed (" + e.GetType().Name + "): " + e.Message,
        };
    }

    private static JObject Message(string role, string content) => new() { ["role"] = role, ["content"] = content };

    // Reasoning models sometimes include their thinking inline; the player only needs the answer.
    private static string CleanAnswer(string text) =>
        Regex.Replace(text, @"<think>.*?</think>", "", RegexOptions.Singleline).Trim();

    private static string ExtractError(string json)
    {
        try
        {
            var o = JObject.Parse(json);
            return (string)o.SelectToken("error.message") ?? (string)o["error"] ?? json;
        }
        catch { return json.Length > 200 ? json.Substring(0, 200) : json; }
    }

    private static string LoadGuide()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HACKNET_2027Edition.HacknetGuide.md");
        if (stream == null) return "You are an AI helper for the player of the game Hacknet, inside its in-game terminal.";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

internal sealed class ApiException : Exception
{
    public int Status { get; }
    public ApiException(int status, string message) : base(message) { Status = status; }
}
