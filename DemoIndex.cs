using ArenaPrototype.MapCompatibility.Tribes.Wire;
using System.Text.RegularExpressions;

record Mark(uint Ms, string Kind, string Text);
record Point(uint Ms, float X, float Y, float Z, int Ghost);
record DemoIndex(uint Duration, string Version, int Packets, int Decoded, string Warning, List<Mark> Marks, List<Point> Route)
{
    public static DemoIndex Read(byte[] bytes)
    {
        var rec = TribesRecording.Parse(bytes);
        if (rec.Packets.Count == 0 && rec.Moves.Count == 0)
            throw new InvalidDataException("This recording contains no packets or moves.");
        var stream = new TribesClientStream(rec.VersionMinor > 0);
        var marks = new List<Mark>();
        var route = new List<Point>();
        uint time = 0;
        string warning = null;
        string PlayerName(string id) =>
            warning == null && int.TryParse(id, out int slot) && stream.Players.TryGetValue(slot, out var player)
            && !string.IsNullOrWhiteSpace(player.Name) ? player.Name : id;
        stream.MessageReceived += line => {
            int split = line.IndexOf(": ", StringComparison.Ordinal);
            string source = split < 0 ? "" : line[..split];
            string text = split < 0 ? line : line[(split + 2)..];
            string kind = source.EndsWith("/2") || source.EndsWith("/3") ? "Chat" : "Message";
            if (kind == "Chat") text = PlayerName(source.Split('/')[0]) + ": " + text;
            if (kind != "Chat" && Regex.IsMatch(text, @"\bmid[ -]?air\b", RegexOptions.IgnoreCase))
                kind = "Midair mention";
            marks.Add(new(time, kind, text));
        };
        stream.RemoteCallReceived += call => {
            if (call.Length < 2) return;
            string from = PlayerName(call[1]);
            string to = call.Length > 2 ? PlayerName(call[2]) : "";
            switch (call[0].ToLowerInvariant())
            {
                case "minfo": case "missionname": marks.Add(new(time, "Mission", call[1])); break;
                case "bp": case "cp": marks.Add(new(time, "Notice", call[1])); break;
                case "midairdisc" when call.Length >= 3: marks.Add(new(time, "Midair", $"Disc: {from} → {to}")); break;
                case "midairnade" when call.Length >= 3: marks.Add(new(time, "Midair", $"Grenade: {from} → {to}")); break;
                case "flagcaptured" when call.Length >= 3: marks.Add(new(time, "Capture", $"{to} captured a flag (team {call[1]})")); break;
                case "killtrak" when call.Length >= 4: AddKill(call[1], call[2], call[3]); break;
                case "killupdate" when call.Length >= 4: AddKill(call[2], call[1], call[3]); break;
            }
        };
        void AddKill(string killer, string victim, string weapon)
        {
            string name = PlayerName(victim);
            if (killer == "0" || killer == victim) marks.Add(new(time, "Death", $"{name} died ({weapon})"));
            else marks.Add(new(time, "Kill", $"{PlayerName(killer)} → {name} ({weapon})"));
        }
        int count = 0, recovered = 0;
        var lives = new Dictionary<int, (TribesGhost Ghost, bool Dead)>();
        foreach (var packet in rec.Packets)
        {
            time = packet.TimeMs;
            int before = marks.Count;
            if (warning != null)
            {
                try
                {
                    stream.ReadMessagePrefix(packet.Data);
                    recovered += marks.Count - before;
                }
                catch (TribesDecodeException) { marks.RemoveRange(before, marks.Count - before); }
                continue;
            }
            try { stream.ReadPacket(packet.Data); }
            catch (TribesDecodeException e)
            {
                marks.RemoveRange(before, marks.Count - before);
                warning = $"World decoding stopped at {time / 1000.0:F2}s: {e.Message}.";
                continue;
            }
            count++;
            foreach (var g in stream.Ghosts)
            {
                if (g?.Player == null) continue;
                if (lives.TryGetValue(g.Index, out var last) && last.Ghost == g && !last.Dead && g.Player.Dead)
                {
                    string name = stream.Players.TryGetValue(2048 + g.ControlClient, out var player) ? player.Name : g.Name;
                    marks.Add(new(time, "Death", string.IsNullOrWhiteSpace(name) ? $"Player ghost {g.Index} died" : name + " died"));
                }
                lives[g.Index] = (g, g.Player.Dead);
            }
            if (route.Count > 0 && (long)time - route[^1].Ms < 200) continue;
            var c = stream.PlayerControl;
            if (stream.ControlGhost >= 0 && stream.ControlGhost < stream.Ghosts.Length &&
                stream.Ghosts[stream.ControlGhost]?.Player != null && c?.HasPosition == true)
                route.Add(new(time, c.X, c.Y, c.Z, stream.ControlGhost));
        }
        bool firing = false;
        foreach (var move in rec.Moves)
        {
            if (!firing && move.Trigger != 0) marks.Add(new(move.TimeMs, "Trigger", "Fire button pressed"));
            firing = move.Trigger != 0;
        }
        uint end = Math.Max(rec.Packets.Count == 0 ? 0 : rec.Packets.Max(p => p.TimeMs),
                            rec.Moves.Count == 0 ? 0 : rec.Moves.Max(m => m.TimeMs));
        if (warning != null) warning += $" Recovered {recovered} later messages. The event list is partial.";
        return new(end, $"{rec.VersionMajor}.{rec.VersionMinor}", rec.Packets.Count, count, warning,
            marks.OrderBy(m => m.Ms).ToList(), route);
    }
}
