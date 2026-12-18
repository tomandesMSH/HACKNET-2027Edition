using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Hacknet;

namespace HACKNET_2027Edition;

/// <summary>
/// Builds a plain-text snapshot of what the player can currently see, so the AI can
/// give advice about the exact situation. It deliberately leaves out hidden data the
/// player hasn't discovered (admin passwords, firewall solutions, unknown accounts).
/// </summary>
internal static class GameContext
{
    private const int MaxFilesPerFolder = 40;
    private const int MaxNodes = 60;
    private const int MaxTerminalLines = 30;
    private const int MaxTextLength = 1500;

    public static string Build(OS os)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<game_state>");
        Section(sb, "Player", () => Player(os));
        Section(sb, "Connected node", () => ConnectedNode(os));
        Section(sb, "Current folder", () => CurrentFolder(os));
        Section(sb, "Active mission", () => Mission(os));
        Section(sb, "Trace", () => Trace(os));
        Section(sb, "Programs in the player's /bin", () => Bin(os));
        Section(sb, "Known nodes on the network map", () => Nodes(os));
        Section(sb, "Recent terminal output (newest first)", () => Terminal(os));
        sb.AppendLine("</game_state>");
        return sb.ToString();
    }

    // Each section is isolated: a null or a changed field in one part of the game
    // must never stop the rest of the snapshot from being built.
    private static void Section(StringBuilder sb, string title, Func<string> build)
    {
        string body;
        try { body = build(); }
        catch (Exception e) { body = "(unavailable: " + e.GetType().Name + ")"; }
        if (string.IsNullOrEmpty(body)) return;
        sb.Append("## ").AppendLine(title);
        sb.AppendLine(body.TrimEnd());
    }

    private static string Player(OS os)
    {
        var sb = new StringBuilder();
        var me = os.thisComputer;
        if (me != null) sb.AppendLine($"Home node: {me.name} ({me.ip})");
        if (os.currentFaction != null)
            sb.AppendLine($"Faction: {os.currentFaction.name} (rating {os.currentFaction.playerValue})");
        sb.AppendLine($"Labyrinths DLC section: {(os.IsInDLCMode ? "yes" : "no")}");
        sb.AppendLine($"RAM free: {os.ramAvaliable} of {os.totalRam}");
        if (os.exes != null && os.exes.Count > 0)
            sb.AppendLine("Running programs: " + string.Join(", ", os.exes.Select(e => e.IdentifierName)));
        if (os.shells != null && os.shells.Count > 0)
            sb.AppendLine("Open shells on: " + string.Join(", ", os.shellIPs ?? new List<string>()));
        return sb.ToString();
    }

    private static string ConnectedNode(OS os)
    {
        var c = os.connectedComp;
        if (c == null || c == os.thisComputer) return "Not connected to any remote node (on the player's own machine).";

        var sb = new StringBuilder();
        sb.AppendLine($"{c.name} ({c.ip}), type: {NodeType(c.type)}");
        bool isAdmin = c.adminIP == os.thisComputer.ip;
        sb.AppendLine($"Player has admin: {(isAdmin ? "yes" : "no")}");
        if (c.currentUser.name != null && c.userLoggedIn)
            sb.AppendLine($"Logged in as: {c.currentUser.name}");
        sb.AppendLine($"Open ports required for porthack: {Math.Max(c.portsNeededForCrack + 1, 0)}");

        if (c.ports != null)
        {
            var ports = new List<string>();
            for (int i = 0; i < c.ports.Count; i++)
            {
                int code = c.ports[i];
                int shown = c.GetDisplayPortNumberFromCodePort(code);
                string service = PortExploits.services != null && PortExploits.services.TryGetValue(code, out var s) ? s : "unknown";
                bool open = c.isPortOpen(code);
                ports.Add($"{shown} {service} [{(open ? "OPEN" : "closed")}]");
            }
            sb.AppendLine("Ports: " + (ports.Count == 0 ? "none" : string.Join("; ", ports)));
        }

        if (c.hasProxy)
            sb.AppendLine($"Proxy: {(c.proxyActive ? "ACTIVE (must be overloaded with shells)" : "disabled")}");
        if (c.firewall != null)
            sb.AppendLine($"Firewall: {(c.firewall.solved ? "solved" : "ACTIVE (use analyze, then solve <password>)")}");
        if (c.traceTime > 0)
            sb.AppendLine($"Has a trace timer: {c.traceTime:0} seconds");
        if (c.HasTracker)
            sb.AppendLine("Has a tracker (traces after disconnect if logs aren't cleaned)");

        if (c.daemons != null && c.daemons.Count > 0)
            sb.AppendLine("Services: " + string.Join(", ", c.daemons.Select(d => d.name)));

        var knownUsers = c.users?.Where(u => u.known).Select(u => $"{u.name}/{u.pass}").ToList();
        if (knownUsers != null && knownUsers.Count > 0)
            sb.AppendLine("Accounts the player has found: " + string.Join(", ", knownUsers));
        return sb.ToString();
    }

    private static string CurrentFolder(OS os)
    {
        Folder f = Programs.getCurrentFolder(os);
        if (f == null) return null;
        var sb = new StringBuilder();
        var where = os.connectedComp ?? os.thisComputer;
        sb.AppendLine($"Path on {where?.name}: /{PathOf(os)}");
        if (f.folders.Count > 0)
            sb.AppendLine("Folders: " + string.Join(", ", f.folders.Select(x => x.name)));
        if (f.files.Count > 0)
            sb.AppendLine("Files: " + string.Join(", ", f.files.Take(MaxFilesPerFolder).Select(x => x.name))
                          + (f.files.Count > MaxFilesPerFolder ? $" ... (+{f.files.Count - MaxFilesPerFolder} more)" : ""));
        return sb.ToString();
    }

    private static string PathOf(OS os)
    {
        var names = new List<string>();
        for (int depth = 1; depth <= os.navigationPath.Count; depth++)
        {
            var folder = Programs.getFolderAtDepth(os, depth);
            if (folder != null) names.Add(folder.name);
        }
        return string.Join("/", names);
    }

    private static string Mission(OS os)
    {
        var m = os.currentMission;
        if (m == null) return "No active mission.";
        var sb = new StringBuilder();
        sb.AppendLine($"Email from: {m.email.sender}");
        sb.AppendLine($"Subject: {m.email.subject}");
        sb.AppendLine("Body: " + Clip(m.email.body));
        if (m.email.attachments != null && m.email.attachments.Count > 0)
            sb.AppendLine("Attachments: " + Clip(string.Join(" | ", m.email.attachments)));

        if (m.goals != null && m.goals.Count > 0)
        {
            sb.AppendLine("Goals:");
            foreach (var g in m.goals)
            {
                bool done;
                try { done = g.isComplete(); } catch { done = false; }
                sb.AppendLine($"- [{(done ? "done" : "todo")}] {DescribeGoal(g)}");
            }
        }
        if (os.branchMissions != null && os.branchMissions.Count > 0)
            sb.AppendLine("Other open branches: " + string.Join("; ", os.branchMissions.Select(b => b.email.subject)));
        return sb.ToString();
    }

    // Goals are many small classes (FileDeletionMission, GetAdminMission, ...).
    // Describe any of them by its type name plus its simple public fields.
    private static string DescribeGoal(object goal)
    {
        var t = goal.GetType();
        var parts = new List<string>();
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            object v;
            try { v = f.GetValue(goal); } catch { continue; }
            string text = DescribeValue(v);
            if (!string.IsNullOrEmpty(text)) parts.Add($"{f.Name}={text}");
        }
        string name = t.Name.Replace("Mission", "");
        return parts.Count == 0 ? name : $"{name} ({string.Join(", ", parts)})";
    }

    private static string DescribeValue(object v)
    {
        switch (v)
        {
            case null: return null;
            case OS _: return null;
            case string s: return s.Length == 0 ? null : Clip(s, 200);
            case bool b: return b ? "true" : "false";
            case int or float or double or byte: return v.ToString();
            case Computer c: return $"{c.name} ({c.ip})";
            case Folder f: return $"folder '{f.name}'";
            case FileEntry fe: return $"file '{fe.name}'";
            case Daemon d: return $"service '{d.name}'";
            case IEnumerable e:
                var items = e.Cast<object>().Take(5).Select(DescribeValue).Where(x => x != null).ToList();
                return items.Count == 0 ? null : "[" + string.Join(", ", items) + "]";
            default: return null;
        }
    }

    private static string Trace(OS os)
    {
        if (os.traceTracker == null || !os.traceTracker.active) return "No trace running.";
        return "A TRACE IS RUNNING against the player right now. Disconnect (dc) before it completes!";
    }

    private static string Bin(OS os)
    {
        var bin = os.thisComputer?.files?.root?.searchForFolder("bin");
        if (bin == null) return "(no /bin folder)";
        return bin.files.Count == 0 ? "(empty)" : string.Join(", ", bin.files.Select(f => f.name));
    }

    private static string Nodes(OS os)
    {
        var map = os.netMap;
        if (map?.visibleNodes == null) return null;
        var sb = new StringBuilder();
        foreach (int i in map.visibleNodes.Take(MaxNodes))
        {
            if (i < 0 || i >= map.nodes.Count) continue;
            var c = map.nodes[i];
            if (c == os.thisComputer) continue;
            bool admin = c.adminIP == os.thisComputer.ip;
            sb.AppendLine($"- {c.name} ({c.ip}){(admin ? " [ADMIN]" : "")}");
        }
        return sb.ToString();
    }

    private static string Terminal(OS os)
    {
        string recent = os.terminal?.GetRecentTerminalHistoryString();
        if (string.IsNullOrEmpty(recent)) return null;
        var lines = recent.Split(new[] { "\r\n" }, StringSplitOptions.None)
                          .Where(l => !string.IsNullOrWhiteSpace(l))
                          .Take(MaxTerminalLines);
        return string.Join("\n", lines);
    }

    private static string NodeType(byte type) => type switch
    {
        Computer.CORPORATE => "corporate",
        Computer.HOME => "home",
        Computer.SERVER => "server",
        Computer.EOS => "eOS device",
        _ => "other",
    };

    private static string Clip(string s, int max = MaxTextLength)
    {
        if (string.IsNullOrEmpty(s)) return s;
        s = s.Replace("\r", "");
        return s.Length <= max ? s : s.Substring(0, max) + " ...";
    }
}
