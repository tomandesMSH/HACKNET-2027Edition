# HACKNET-2027Edition: a free AI helper for Hacknet

A [Hacknet](https://store.steampowered.com/app/365450/Hacknet/) mod that adds an `ai` command to the in-game terminal. Ask a question, and an open-source AI model answers right in the terminal. It already knows how Hacknet works, and it sees what's on your screen: the node you're connected to, its ports, proxy and firewall, your current mission and its goals, the files around you, the tools in your `/bin`, and your recent terminal output.

```
> ai how do I get into this node?
AI: thinking...
---------------------- AI ----------------------
You need 2 open ports and you have SSHcrack and FTPBounce:
> SSHcrack 22
> FTPBounce 21
Then run:
> porthack
------------------------------------------------
```

By default it uses free open-weight models through [OpenRouter](https://openrouter.ai): Google Gemma 4 31B, with GLM 5.3 and Nemotron 3 Ultra as backups. It costs nothing. It also works with any OpenAI-compatible server, including models running on your own PC with [Ollama](https://ollama.com) or [LM Studio](https://lmstudio.ai).

## Commands

| Command | What it does |
|---|---|
| `ai <question>` | Ask about your current situation |
| `ai hint [question]` | Get a small nudge instead of the full answer |
| `ai reset` | Forget the conversation so far |
| `ai context` | Show exactly what game info the AI can see |
| `ai help` | List the commands |

The AI remembers your last few questions in a session, so follow-ups like "and then?" work. Answers arrive in the background, so you can keep playing while it thinks.

## Install

1. **Install Hacknet Pathfinder** (the community mod loader), v5.3.4 or later, from its [releases page](https://github.com/Arkhist/Hacknet-Pathfinder/releases). Use `PathfinderInstaller.exe`, or unzip `Pathfinder.Release.zip` into the Hacknet folder and run `PathfinderPatcher.exe`.
2. **Install the mod.** Put `HACKNET-2027Edition.dll` into `Hacknet/BepInEx/plugins/HACKNET-2027Edition/`. Get it from the releases page, or [build it](#build-from-source).
3. **Start Hacknet once.** This creates the settings file `Hacknet/BepInEx/config/hacknet-2027edition.cfg`. Then quit.
4. **Get a free OpenRouter key.** Sign in at [openrouter.ai](https://openrouter.ai), then go to [Keys](https://openrouter.ai/keys) and click **Create Key**. No payment is needed for models whose names end in `:free`.
5. **Save the key.** Run `tools/set-api-key.ps1`. It asks for the key without showing it, checks that it works, and saves it. Or paste the key after `ApiKey =` in `hacknet-2027edition.cfg`, or set it as the `HACKNET_2027EDITION_API_KEY` environment variable.
6. Start Hacknet, load a session, and type `ai help`.

**Free-tier limits:** OpenRouter limits how many free requests you can make per day and per minute. If you hit a limit, the terminal tells you; wait a bit and try again. Free models are also sometimes added or retired. When the main one is busy or gone, the mod tries the backups automatically, and you can change them in the settings.

### Your existing save

Modded Hacknet keeps its saves apart from the normal game, in `Documents/My Games/HacknetPathfinder/Accounts`, and Pathfinder turns Steam Cloud saving off. If the menu says "No Accounts", copy `Accounts.txt` and your `save_<name>.xml` into that folder from wherever your newest save is:
- `Documents/My Games/Hacknet/Accounts` (local saves)
- `Steam/userdata/<id>/365450/remote` (Steam Cloud)

Your original saves are left alone, and progress made while modded stays in the Pathfinder folder.

## Settings

`Hacknet/BepInEx/config/hacknet-2027edition.cfg`:

| Setting | Default | Meaning |
|---|---|---|
| `ApiKey` | empty | Your key. Leave it empty to use `HACKNET_2027EDITION_API_KEY`, or for a local server that needs no key. |
| `BaseUrl` | `https://openrouter.ai/api/v1` | Any OpenAI-compatible API |
| `Model` | `google/gemma-4-31b-it:free` | The model to use |
| `FallbackModels` | `z-ai/glm-5.3:free,nvidia/nemotron-3-ultra-550b-a55b:free` | OpenRouter only: models to try when the main one is unavailable |
| `MemoryTurns` | `6` | How many past questions the AI remembers in a session |
| `CommandName` | `ai` | The terminal command |

### Run a model on your own PC instead

This needs no account and no internet, and has no limits. You need a graphics card with about 8 GB of video memory for a good 7-8B model.

1. Install [Ollama](https://ollama.com), then run `ollama pull qwen3:8b`.
2. In `hacknet-2027edition.cfg`, set `BaseUrl = http://localhost:11434/v1` and `Model = qwen3:8b`. Leave `ApiKey` empty.

## Privacy

When you use `ai`, the mod sends your question plus a snapshot of your game to the AI service you configured: node names and IPs, ports, mission emails and goals, file names, your `/bin` tools, your in-game username and recent terminal lines. Run `ai context` to see exactly what is sent. The snapshot only includes what you could see on screen. Hidden data such as admin passwords and firewall solutions is never read. Nothing is sent unless you type `ai`. With a local model, nothing leaves your PC.

Your API key stays on your computer, in your config file or environment. Never commit `hacknet-2027edition.cfg` or share it.

## Build from source

Requirements: the .NET SDK (any recent version), plus Hacknet with Pathfinder installed. The build references the game's and the loader's own assemblies from your install; none are included in this repository, and the mod has no other dependencies.

```
cd HACKNET-2027Edition
dotnet build -c Release                  # output in HACKNET-2027Edition/bin/Release
dotnet build -c Release -p:Deploy=true   # also copies the mod into Hacknet/BepInEx/plugins/HACKNET-2027Edition
```

If Hacknet isn't in the default Steam folder, create `Local.props` (gitignored) in the repo root:

```xml
<Project>
  <PropertyGroup>
    <HacknetDir>D:\SteamLibrary\steamapps\common\Hacknet\</HacknetDir>
  </PropertyGroup>
</Project>
```

The game knowledge the AI starts with is in [`HACKNET-2027Edition/HacknetGuide.md`](HACKNET-2027Edition/HacknetGuide.md). Edit it to change how the AI answers, then rebuild.

**Self-test:** launch Hacknet with the environment variable `HACKNET_2027EDITION_SELFTEST=1`. The mod then sends one test question at startup and writes the result to `BepInEx/LogOutput.log`.

## Credits

- [Hacknet](https://hacknet-os.com/) by Team Fractal Alligator. You need your own copy; this repository contains no game files.
- [Hacknet Pathfinder](https://github.com/Arkhist/Hacknet-Pathfinder) and BepInEx, the mod loader.
- The open models' creators, and [OpenRouter](https://openrouter.ai) for hosting free models.
- Built with the help of Claude (Claude Code). This is a fan-made mod, not affiliated with Team Fractal Alligator.

## License

MIT, see [LICENSE](LICENSE).
