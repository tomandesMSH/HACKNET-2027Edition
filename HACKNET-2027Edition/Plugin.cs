using System.Collections.Generic;
using System.Text;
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

    public override bool Load()
    {
        _settings = new Settings
        {
            CommandName = Config.Bind("AI", "CommandName", "ai",
                "The terminal command that calls the AI. Restart Hacknet after changing it.").Value.Trim().ToLowerInvariant(),
        };
        if (_settings.CommandName.Length == 0 || _settings.CommandName.Contains(" ")) _settings.CommandName = "ai";

        CommandManager.RegisterCommand(_settings.CommandName, OnCommand);
        Log.LogInfo($"{Name} {Version} loaded. Type '{_settings.CommandName} help' in the terminal.");
        return true;
    }

    public override bool Unload()
    {
        CommandManager.UnregisterCommand(_settings.CommandName);
        return base.Unload();
    }

    private void OnCommand(OS os, string[] args)
    {
        string first = args.Length > 1 ? args[1].ToLowerInvariant() : "";
        switch (first)
        {
            case "context":
                // Shows exactly what is sent to the AI, so players can see what it knows.
                os.write(TerminalText.Sanitize(GameContext.Build(os)));
                return;
            default:
                PrintHelp(os);
                return;
        }
    }

    private void PrintHelp(OS os)
    {
        string c = _settings.CommandName;
        os.write("-------------- HACKNET-2027Edition --------------");
        os.write($"{c} <question>   ask about your current situation");
        os.write($"{c} context      show the game info the AI can see");
        os.write($"Example: {c} how do I get into this node?");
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
