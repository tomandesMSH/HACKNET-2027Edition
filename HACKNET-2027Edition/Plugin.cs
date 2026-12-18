using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using Hacknet;
using Pathfinder.Command;

namespace HACKNET_2027Edition;

internal sealed class Settings
{
    public string ApiKey;
    public string BaseUrl;
    public string Model;
    public List<string> FallbackModels;
    public int MaxTurns;
    public string CommandName;
}

[BepInPlugin(Guid, Name, Version)]
[BepInDependency("com.Pathfinder.API", BepInDependency.DependencyFlags.HardDependency)]
public sealed class Hacknet2027EditionPlugin : BepInEx.Hacknet.HacknetPlugin
{
    public const string Guid = "hacknet-2027edition";
    public const string Name = "HACKNET-2027Edition";
    public const string Version = "1.1.0";

    private Settings _settings;
    private Assistant _assistant;
    private int _busy; // 1 while a request is in flight

    public override bool Load()
    {
        // Hacknet targets .NET 4.0, whose default TLS versions modern APIs reject.
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

        string apiKey = Config.Bind("AI", "ApiKey", "",
            "Your API key (for OpenRouter: https://openrouter.ai/keys). Leave empty to use the HACKNET_2027EDITION_API_KEY " +
            "environment variable, or for a local server that needs no key. This file stays on your computer; never share or commit it.").Value;
        if (string.IsNullOrWhiteSpace(apiKey))
            apiKey = Environment.GetEnvironmentVariable("HACKNET_2027EDITION_API_KEY") ?? "";

        _settings = new Settings
        {
            ApiKey = apiKey.Trim(),
            BaseUrl = Config.Bind("AI", "BaseUrl", "https://openrouter.ai/api/v1",
                "Any OpenAI-compatible API. Examples: https://openrouter.ai/api/v1 (default), " +
                "http://localhost:11434/v1 (Ollama), http://localhost:1234/v1 (LM Studio).").Value.Trim(),
            Model = Config.Bind("AI", "Model", "google/gemma-4-31b-it:free",
                "Model ID. On OpenRouter, IDs ending in :free cost nothing. For Ollama use e.g. qwen3:8b.").Value.Trim(),
            FallbackModels = Config.Bind("AI", "FallbackModels",
                    "z-ai/glm-5.3:free,nvidia/nemotron-3-ultra-550b-a55b:free",
                    "OpenRouter only: comma-separated models to try if the main one is busy or gone.").Value
                .Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList(),
            MaxTurns = Config.Bind("AI", "MemoryTurns", 6,
                "How many previous questions and answers the AI remembers within a session.").Value,
            CommandName = Config.Bind("AI", "CommandName", "ai",
                "The terminal command that calls the AI. Restart Hacknet after changing it.").Value.Trim().ToLowerInvariant(),
        };
        if (_settings.CommandName.Length == 0 || _settings.CommandName.Contains(" ")) _settings.CommandName = "ai";

        _assistant = new Assistant(_settings);
        CommandManager.RegisterCommand(_settings.CommandName, OnCommand);
        Log.LogInfo($"{Name} {Version} loaded: model {_settings.Model} at {_settings.BaseUrl}. Type '{_settings.CommandName} help' in the terminal.");

        // Diagnostics: set HACKNET_2027EDITION_SELFTEST=1 before launching Hacknet to send one
        // test question at startup and write the outcome to BepInEx/LogOutput.log.
        if (Environment.GetEnvironmentVariable("HACKNET_2027EDITION_SELFTEST") == "1")
            Task.Run(SelfTest);
        return true;
    }

    public override bool Unload()
    {
        CommandManager.UnregisterCommand(_settings.CommandName);
        return base.Unload();
    }

    private async Task SelfTest()
    {
        try
        {
            string answer = await _assistant.AskAsync("In one short line: what does the porthack command do?",
                "<game_state>(self-test, no game loaded)</game_state>", false).ConfigureAwait(false);
            Log.LogInfo("SELFTEST answer: " + TerminalText.Sanitize(answer));
        }
        catch (Exception e)
        {
            Log.LogInfo("SELFTEST error: " + Assistant.DescribeError(e, _settings.CommandName));
            Log.LogDebug(e);
        }
        finally
        {
            _assistant.Reset();
        }
    }

    private void OnCommand(OS os, string[] args)
    {
        string first = args.Length > 1 ? args[1].ToLowerInvariant() : "";
        bool hint = false;
        string question;

        switch (first)
        {
            case "":
            case "help":
            case "-h":
            case "--help":
                PrintHelp(os);
                return;
            case "reset":
                _assistant.Reset();
                os.write("AI: conversation cleared.");
                return;
            case "context":
                // Shows exactly what is sent to the AI, so players can see what it knows.
                os.write(TerminalText.Sanitize(GameContext.Build(os)));
                return;
            case "hint":
                hint = true;
                question = string.Join(" ", args.Skip(2)).Trim();
                if (question.Length == 0) question = "I'm stuck. What should I do next?";
                break;
            default:
                question = string.Join(" ", args.Skip(1)).Trim();
                break;
        }

        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
        {
            os.write("AI: still working on your last question...");
            return;
        }

        // Hacknet runs each command on its own thread; take the snapshot here,
        // then let the request run in the background so the game stays responsive.
        string state;
        try { state = GameContext.Build(os); }
        catch (Exception e) { state = "<game_state>(could not read game state: " + e.GetType().Name + ")</game_state>"; }

        os.write(hint ? "AI: thinking of a hint..." : "AI: thinking...");

        Task.Run(async () =>
        {
            try
            {
                string answer = await _assistant.AskAsync(question, state, hint).ConfigureAwait(false);
                WriteAnswer(os, answer);
            }
            catch (Exception e)
            {
                Log.LogWarning(e);
                os.write(TerminalText.Sanitize(Assistant.DescribeError(e, _settings.CommandName)));
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }

    private static void WriteAnswer(OS os, string answer)
    {
        os.write("---------------------- AI ----------------------");
        foreach (var line in TerminalText.Sanitize(answer).Split('\n'))
            os.write(line.Length == 0 ? " " : line);
        os.write("------------------------------------------------");
    }

    private void PrintHelp(OS os)
    {
        string c = _settings.CommandName;
        os.write("-------------- HACKNET-2027Edition --------------");
        os.write($"{c} <question>   ask about your current situation");
        os.write($"{c} hint [q]     get a small nudge instead of the answer");
        os.write($"{c} reset        forget the conversation so far");
        os.write($"{c} context      show the game info the AI can see");
        os.write($"Example: {c} how do I get into this node?");
        os.write($"Model: {_settings.Model}");
        os.write("------------------------------------------------");
    }
}

internal static class TerminalText
{
    /// <summary>
    /// Hacknet's fonts only contain basic characters; anything else can crash text drawing.
    /// Replace common typography and markdown leftovers with plain ASCII.
    /// </summary>
    public static string Sanitize(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = text.Replace("\r", "").Replace("**", "").Replace("```", "").Replace("`", "")
                   .Replace("### ", "").Replace("## ", "").Replace("# ", "");
        var sb = new StringBuilder(text.Length);
        foreach (char ch in text)
        {
            switch (ch)
            {
                case '‘': case '’': sb.Append('\''); break;
                case '“': case '”': sb.Append('"'); break;
                case '–': case '—': case '−': sb.Append('-'); break;
                case '…': sb.Append("..."); break;
                case '•': sb.Append('-'); break;
                case '→': sb.Append("->"); break;
                case '\t': sb.Append("  "); break;
                case '\n': sb.Append('\n'); break;
                default:
                    sb.Append(ch >= 32 && ch < 127 ? ch : '?');
                    break;
            }
        }
        return sb.ToString();
    }
}
