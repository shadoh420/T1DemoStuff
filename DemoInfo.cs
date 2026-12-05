// Who, where and what happened in a recording: the server, its missions, every player seen (observers
// included) and a per-match stat sheet in the layout of the Tribes stats pages, built from the same
// server messages the game prints.
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using ArenaPrototype.MapCompatibility.Tribes.Wire;

sealed class DemoPlayerStats
{
    public string Name { get; set; }
    public int Team { get; set; } = -1;                       // the team played longest; -1 observer only
    public Dictionary<string, uint> TeamMs { get; set; } = new(); // "-1" is observer time
    public uint FlagMs { get; set; }
    public Dictionary<string, int[]> Weapons { get; set; } = new(); // category -> [kills, deaths]
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int Suicides { get; set; }
    public int TeamKills { get; set; }
    public int TeamKilled { get; set; }
    public int CarrierKills { get; set; }
    public int Grabs { get; set; }
    public int Pickups { get; set; }
    public int Drops { get; set; }
    public int Returns { get; set; }
    public int StandoffReturns { get; set; }
    public int Assists { get; set; }
    public int Caps { get; set; }
    public int DuelWins { get; set; }
    public int DuelLosses { get; set; }
    public int Rating { get; set; }
    // The 1.11 scoreboard (base Client::onKilled, dm.cs): every death and each team kill made count as deaths;
    // efficiency is floor(100 K / (K + D)) once K + D > 4; score is kills less suicides and team kills.
    public int BoardDeaths { get; set; }
    public int Efficiency { get; set; }
    public int Score { get; set; }
    internal int MortarDeaths;
    internal int NoKillerDeaths;
    internal bool Present;
    internal int SpanTeam;
    internal uint SpanStart;
}

sealed class DemoMatch
{
    public string Mission { get; set; }
    public string Type { get; set; }
    public uint StartMs { get; set; }
    public uint EndMs { get; set; }
    public bool Started { get; set; }                         // a "Match started." message began it
    public Dictionary<string, int> Caps { get; set; } = new();  // team -> flag or tower captures
    public Dictionary<string, int> Rounds { get; set; } = new(); // team -> round or game wins
    public Dictionary<string, int> Scores { get; set; } = new(); // team -> score the server reported
    public List<DemoPlayerStats> Players { get; set; } = new();
}

record DemoPlayerSeen(string Name, uint FirstMs, uint LastMs, List<int> Teams);

sealed class DemoMission
{
    public uint Ms { get; set; }
    public string Name { get; set; }
    public string Type { get; set; }
}

sealed class DemoInfo
{
    public string RecordingFormat { get; set; }
    public string ServerVersion { get; set; }
    public string Host { get; set; }
    public string Mods { get; set; }
    public string ServerText { get; set; }
    public string ModInfo { get; set; }
    public string Recorder { get; set; }
    public List<string> TeamNames { get; set; } = new();
    public List<DemoMission> Missions { get; set; } = new();
    public List<DemoPlayerSeen> Players { get; set; } = new();
    public List<DemoMatch> Matches { get; set; } = new();
    public string StatsHtml { get; set; }
    // For --facts only (not in the index the page loads).
    [JsonIgnore] public List<FactEvent> Events { get; set; } = new();
    [JsonIgnore] public List<FactMessage> Messages { get; set; } = new();
    [JsonIgnore] public List<FactPrint> Prints { get; set; } = new();
}

// One counted fact, in time order: what the stat sheet tallied and when. Match is the index into Matches of the
// sheet it counted toward; null for warm-up before "Match started." and for missions with no sheet.
// Types: join, leave, rename (Other is the old name), team, kill, teamkill, suicide, death (no killer), carrierkill,
// grab, pickup, drop, cap, assist, return (Detail "standoff"), flagreset, objective, round, duel (Player won, Other
// lost, Detail the mod's bracketed time and stats if any), score (Other is the
// score; Detail "server" when the server sent it, else counted from captures). Flag events name the flag's team,
// or for Find and Retrieve the flag in Detail; a Hunters cap has Other the score and Detail the number of flags. carry: a span of the 3D flag-carrier bit, at its start, Detail the ms
// held; in a match with no take messages these spans are the grabs and pickups, which then have Detail "3d".
record FactEvent(uint Ms, int? Match, string Type, string Player = null, string Other = null, int? Team = null, string Detail = null, int? Client = null);
// A server message (types 0 and 1) as received, sender slot and ~w sound suffix included: lets stats be rebuilt
// when the wording rules improve, without the recording.
record FactMessage(uint Ms, int From, int Type, string Text);
// A centre ("cp") or bottom ("bp") print as received, formatting tags included: some mods announce only there
// (Team Rabbit's grabs, Arena's rounds).
record FactPrint(uint Ms, string Kind, string Text);

// A death message: Kind is Kill, TeamKill, Suicide or Death (no killer).
record DeathMessage(string Kind, string Category, string Killer, string Victim);

sealed class DemoInfoBuilder
{
    // Stock playerdeath.cs: %1 killer, %2 victim, %3/%4 pronouns.
    static readonly (string Cat, string Text)[] Templates =
    {
        ("Env", "%2 falls to %3 death."), ("Env", "%2 forgot to tie %3 bungie cord."), ("Env", "%2 bites the dust in a forceful manner."), ("Env", "%2 fall down go boom."),
        ("Impact", "%1 makes quite an impact on %2."), ("Impact", "%2 becomes the victim of a fly-by from %1."), ("Impact", "%2 leaves a nasty dent in %1's fender."), ("Impact", "%1 says, 'Hey %2, you scratched my paint job!'"),
        ("CG", "%1 ventilates %2 with %3 chaingun."), ("CG", "%1 gives %2 an overdose of lead."), ("CG", "%1 fills %2 full of holes."), ("CG", "%1 guns down %2."),
        ("Trt", "%2 dies of turret trauma."), ("Trt", "%2 is chewed to pieces by a turret."), ("Trt", "%2 walks into a stream of turret fire."), ("Trt", "%2 ends up on the wrong side of a turret."),
        ("Plas", "%2 feels the warm glow of %1's plasma."), ("Plas", "%1 gives %2 a white-hot plasma injection."), ("Plas", "%1 asks %2, 'Got plasma?'"), ("Plas", "%1 gives %2 a plasma transfusion."),
        ("Disc", "%2 catches a Frisbee of Death thrown by %1."), ("Disc", "%1 blasts %2 with a well-placed disc."), ("Disc", "%1's spinfusor caught %2 by surprise."), ("Disc", "%2 falls victim to %1's Stormhammer."),
        ("Xplosv", "%1 blows %2 up real good."), ("Xplosv", "%2 gets a taste of %1's explosive temper."), ("Xplosv", "%1 gives %2 a fatal concussion."), ("Xplosv", "%2 never saw it coming from %1."),
        ("Laser", "%1 adds %2 to %3 list of sniper victims."), ("Laser", "%1 fells %2 with a sniper shot."), ("Laser", "%2 becomes a victim of %1's laser rifle."), ("Laser", "%2 stayed in %1's crosshairs for too long."),
        ("Mortar", "%1 mortars %2 into oblivion."), ("Mortar", "%2 didn't see that last mortar from %1."), ("Mortar", "%1 inflicts a mortal mortar wound on %2."), ("Mortar", "%1's mortar takes out %2."),
        ("Blaster", "%2 gets a blast out of %1."), ("Blaster", "%2 succumbs to %1's rain of blaster fire."), ("Blaster", "%1's puny blaster shows %2 a new world of pain."), ("Blaster", "%2 meets %1's master blaster."),
        ("ELF", "%2 gets zapped with %1's ELF gun."), ("ELF", "%1 gives %2 a nasty jolt."), ("ELF", "%2 gets a real shock out of meeting %1."), ("ELF", "%1 short-circuits %2's systems."),
        ("Env", "%2 didn't stay away from the moving parts."), ("Env", "%2 is crushed."), ("Env", "%2 gets smushed flat."), ("Env", "%2 gets caught in the machinery."),
        ("Env", "%2 is a victim among the wreckage."), ("Env", "%2 is killed by debris."), ("Env", "%2 becomes a victim of collateral damage."), ("Env", "%2 got too close to the exploding stuff."),
        ("Env", "%2 takes a missile up the keister."), ("Env", "%2 gets shot down."), ("Env", "%2 gets real friendly with a rocket."), ("Env", "%2 feels the burn from a warhead."),
        ("Suicide", "%1 ends it all."), ("Suicide", "%1 takes %2 own life."), ("Suicide", "%1 kills %2 own dumb self."), ("Suicide", "%1 decides to see what the afterlife is like."),
        ("Env", "%2 dies."),
        ("TeamKill", "%1 mows down %3 teammate, %2"), ("TeamKill", "%1 killed %3 teammate, %2 with a mine."),
    };
    // Stock's, then the mods' own (ModDeathMessages.cs) whatever mod the server runs: a match also needs both names in
    // the roster. Fixed is a template's longest fixed text, a cheap test before its regex.
    static readonly (string Cat, string Fixed, Regex Re)[] Patterns = Templates.Concat(ModDeathMessages.Templates.Select(m => (m.Cat, m.Text))).Select(t => (t.Cat,
        Regex.Split(t.Text, "%[1-4]").OrderByDescending(s => s.Length).First(), new Regex("^" +
        Regex.Replace(Regex.Escape(t.Text), @"%([1-4])", m => m.Groups[1].Value switch
        {
            "1" => "(?<k>.+?)",
            "2" => t.Cat == "Suicide" ? "(?:his|her|its|their)" : "(?<v>.+?)",
            _ => "(?:his|her|its|their)",
        }) + "$", RegexOptions.CultureInvariant))).ToArray();
    // Kill weights of the Tribes stats pages ($OldRatings*): deaths cost 2, mortar deaths 1.
    static readonly Dictionary<string, int> KillWeight = new()
    { ["CG"] = 25, ["Disc"] = 25, ["Plas"] = 15, ["Laser"] = 20, ["Mortar"] = 15, ["Xplosv"] = 25, ["ELF"] = 25, ["Blaster"] = 5, ["Impact"] = 25 };
    public static readonly string[] Columns = { "CG", "Plas", "Disc", "Xplosv", "Laser", "Mortar", "Trt" };
    // Deathmatch players spawn with a blaster (dm.cs).
    static readonly string[] DmColumns = Columns.Append("Blaster").ToArray();
    public static string[] ColumnsFor(bool dm) => dm ? DmColumns : Columns;

    readonly TribesClientStream _stream;
    readonly int _povId;
    readonly DemoInfo _info = new();
    readonly Dictionary<string, DemoPlayerSeen> _seen = new(StringComparer.Ordinal);
    readonly HashSet<string> _names = new(StringComparer.Ordinal);
    readonly Dictionary<(uint, string), string> _deathTexts = new();
    DemoMatch _match;
    // Every DemoMatch gets the next sequence number; events carry it until Finish maps it to the Matches index.
    int _seq;
    readonly Dictionary<int, int> _matchIndex = new();
    readonly List<(FactEvent Event, int Seq)> _events = new();
    Dictionary<int, (string Name, int Team, int Connection)> _slots = new();
    DemoMatch NewMatch(uint ms) { _seq++; return new DemoMatch { StartMs = ms }; }
    void Fact(uint ms, string type, string player = null, string other = null, int? team = null, string detail = null, int? client = null) =>
        _events.Add((new FactEvent(ms, null, type, player, other, team, detail, client), _seq));
    Dictionary<string, DemoPlayerStats> _stats = new(StringComparer.Ordinal);
    int _rosterVersion = -1, _missionResets = -1;
    // Flag state per team: 0 at base, 1 carried, 2 in the field; who carries it and who carried it this run.
    readonly Dictionary<int, (int State, string Carrier, uint Since, List<string> Run)> _flags = new();

    public DemoInfoBuilder(TribesClientStream stream, int povId, string format)
    {
        _stream = stream; _povId = povId;
        _info.RecordingFormat = format;
    }

    string PovName => _stream.Players.TryGetValue(_povId, out var me) && !string.IsNullOrWhiteSpace(me.Name) ? me.Name : null;
    int TeamOf(string name)
    {
        foreach (var p in _stream.Players.Values) if (p.Name == name) return p.Team;
        return -1;
    }
    int TeamByName(string name)
    {
        foreach (var kv in _stream.Teams)
            if (!string.IsNullOrWhiteSpace(kv.Value.Name) && kv.Value.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) return kv.Key;
        return -1;
    }
    string Who(string name) => name.Equals("You", StringComparison.OrdinalIgnoreCase) ? PovName ?? name : name;
    DemoPlayerStats Stat(string name)
    {
        if (!_stats.TryGetValue(name, out var s)) _stats[name] = s = new DemoPlayerStats { Name = name, SpanTeam = -1 };
        return s;
    }
    static string Key(int team) => team.ToString(CultureInfo.InvariantCulture);

    // Call once per packet and before each message: follows mission changes and the roster.
    public void Sync(uint ms)
    {
        if (_stream.MissionResets != _missionResets)
        {
            _missionResets = _stream.MissionResets;
            StartMatch(ms, null, null);
        }
        if (_stream.RosterVersion == _rosterVersion) return;
        _rosterVersion = _stream.RosterVersion;
        // By client slot, so a rename in place reads as a rename, not a leave and a join.
        // A slot taken by a new connection since the last sync is a leave and a join, not a rename.
        var slots = new Dictionary<int, (string Name, int Team, int Connection)>();
        foreach (var (id, p) in _stream.Players)
        {
            if (string.IsNullOrWhiteSpace(p.Name)) continue;
            if (_slots.TryGetValue(id, out var was) && was.Connection != p.Connection)
            {
                Fact(ms, "leave", was.Name, team: was.Team, client: id);
                _slots.Remove(id);
            }
            if (!_slots.TryGetValue(id, out was)) Fact(ms, "join", p.Name, team: p.Team, client: id);
            else
            {
                if (was.Name != p.Name) Fact(ms, "rename", p.Name, was.Name, client: id);
                if (was.Team != p.Team) Fact(ms, "team", p.Name, team: p.Team, client: id);
            }
            slots[id] = (p.Name, p.Team, p.Connection);
        }
        foreach (var (id, was) in _slots) if (!slots.ContainsKey(id)) Fact(ms, "leave", was.Name, team: was.Team, client: id);
        _slots = slots;
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in _stream.Players.Values)
        {
            if (string.IsNullOrWhiteSpace(p.Name)) continue;
            present.Add(p.Name); _names.Add(p.Name);
            if (!_seen.TryGetValue(p.Name, out var seen)) _seen[p.Name] = seen = new DemoPlayerSeen(p.Name, ms, ms, new List<int>());
            if (!seen.Teams.Contains(p.Team)) seen.Teams.Add(p.Team);
            var s = Stat(p.Name);
            if (s.Present && s.SpanTeam == p.Team) continue;
            if (s.Present) CloseSpan(s, ms);
            s.Present = true; s.SpanTeam = p.Team; s.SpanStart = ms;
        }
        foreach (var s in _stats.Values)
            if (s.Present && !present.Contains(s.Name)) { CloseSpan(s, ms); s.Present = false; }
        foreach (var n in present) _seen[n] = _seen[n] with { LastMs = ms };
    }

    void CloseSpan(DemoPlayerStats s, uint ms)
    {
        uint from = Math.Max(s.SpanStart, _match?.StartMs ?? 0);
        if (ms > from) s.TeamMs[Key(s.SpanTeam)] = (s.TeamMs.TryGetValue(Key(s.SpanTeam), out uint t) ? t : 0) + (ms - from);
        s.SpanStart = ms;
    }

    void StartMatch(uint ms, string mission, string type, bool dropCurrent = false)
    {
        if (dropCurrent) foreach (var s in _stats.Values) { if (s.Present) CloseSpan(s, ms); }
        else EndMatch(ms);
        _match = NewMatch(ms);
        _match.Mission = mission; _match.Type = type;
        var carry = _stats.Values.Where(s => s.Present).Select(s => (s.Name, s.SpanTeam)).ToList();
        _stats = new Dictionary<string, DemoPlayerStats>(StringComparer.Ordinal);
        foreach (var (name, team) in carry) { var s = Stat(name); s.Present = true; s.SpanTeam = team; s.SpanStart = ms; }
        _flags.Clear();
        _objFlags.Clear();
        _carrying.Clear(); _carries.Clear(); _flagInField = _hadTake = false;
        _teamScore.Clear();
        _hadServerScore = false;
    }

    void EndMatch(uint ms)
    {
        if (_match == null) return;
        foreach (var s in _stats.Values) if (s.Present) CloseSpan(s, ms);
        foreach (var (team, f) in _flags) if (f.State == 1) Stat(f.Carrier).FlagMs += ms - f.Since;
        _flags.Clear();
        foreach (var f in _objFlags.Values) if (f.Carrier != null) Stat(f.Carrier).FlagMs += ms - f.Since;
        _objFlags.Clear();
        foreach (var name in _carrying.Keys.ToList()) OnCarry(ms, name, false);
        // No take messages this match (Team Rabbit announces none): the sheet's grabs, pickups and flag time come from
        // the carry bit instead.
        if (!_hadTake)
            foreach (var c in _carries)
            {
                var s = Stat(c.Name);
                if (c.Pickup) s.Pickups++; else s.Grabs++;
                s.FlagMs += c.Held;
                Fact(c.Start, c.Pickup ? "pickup" : "grab", c.Name, detail: "3d");
            }
        _match.EndMs = ms;
        // Team scores as the timeline has them (score packets, and captures since a stale 1.11 one), when the server
        // sent any during this match, unless it announced them in messages (team deathmatch).
        if (_match.Scores.Count == 0 && _hadServerScore)
            foreach (var (t, score) in _teamScore) if (t >= 0 && score != 0) _match.Scores[Key(t)] = score;
        foreach (var s in _stats.Values)
        {
            s.Team = s.TeamMs.Where(kv => kv.Key != "-1").OrderByDescending(kv => kv.Value).Select(kv => int.Parse(kv.Key, CultureInfo.InvariantCulture)).DefaultIfEmpty(-1).First();
            int r = s.Weapons.Sum(kv => KillWeight.TryGetValue(kv.Key, out int w) ? w * kv.Value[0] : 0)
                - 2 * (s.Deaths - s.MortarDeaths) - s.MortarDeaths - 5 * s.Suicides - 5 * s.TeamKills
                + 125 * s.Assists + 175 * s.Caps + 45 * s.CarrierKills + 10 * (s.Grabs + s.Pickups + s.Returns) + 25 * s.StandoffReturns;
            // Drops cost nothing: the stats pages list $OldRatingsDrops but their ratings do not apply it.
            s.Rating = r;
            s.BoardDeaths = s.Deaths + s.Suicides + s.TeamKills;
            // Deviation: exact whole-number percent. dm.cs's floor((K / (K + D)) * 100) in floating point can land 1%
            // lower (4/1 may read 79 in 1.11), depending on the build's rounding, which is not reproduced here.
            s.Efficiency = s.Kills + s.BoardDeaths > 4 ? 100 * s.Kills / (s.Kills + s.BoardDeaths) : 0;
            s.Score = s.Kills - (s.Suicides - s.NoKillerDeaths) - s.TeamKills;
        }
        _match.Players = _stats.Values.Where(s => s.TeamMs.Count > 0 || s.Kills + s.Deaths + s.Suicides + s.Caps + s.Grabs + s.Pickups + s.Drops + s.Returns + s.DuelWins + s.DuelLosses > 0).ToList();
        // A sheet only for a match where something happened; every mission still shows in Missions.
        if (_match.Players.Any(p => p.Kills + p.Suicides + p.TeamKills + p.Caps + p.Grabs + p.DuelWins > 0) || _match.Rounds.Count > 0 || _match.Caps.Count > 0)
        {
            _matchIndex[_seq] = _info.Matches.Count;
            _info.Matches.Add(_match);
        }
        _match = null;
    }

    public void OnRemoteCall(uint ms, string[] call)
    {
        Sync(ms);
        switch (call[0].ToLowerInvariant())
        {
            case "svinfo":
                _info.ServerVersion ??= call.Length > 1 ? call[1] : null;
                _info.Host ??= call.Length > 2 ? call[2] : null;
                _info.Mods ??= call.Length > 3 ? string.Join(" ", call[3].Split(' ', StringSplitOptions.RemoveEmptyEntries)) : null;
                _info.ServerText ??= call.Length > 4 ? call[4] : null;
                break;
            case "modinfo": _info.ModInfo ??= call.Length > 1 ? call[1] : null; break;
            case "minfo": case "missionname": if (call.Length > 1) SetMission(call[1], null); break;
        }
    }

    // A centre/bottom print: "Mission: <name> Mission Type: <type>".
    public void OnNotice(uint ms, string kind, string text)
    {
        Sync(ms);
        _info.Prints.Add(new FactPrint(ms, kind, text));
        var m = Regex.Match(Regex.Replace(text, "<[^>]*>", ""), @"Mission:\s*(.+?)\s+Mission Type:\s*([^\n]+)");
        if (m.Success) SetMission(m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim());
    }

    void SetMission(string name, string type)
    {
        _match ??= NewMatch(0);
        _match.Mission ??= name;
        if (type != null) _match.Type ??= type;
        var last = _info.Missions.LastOrDefault();
        if (last == null || !last.Name.Equals(_match.Mission, StringComparison.OrdinalIgnoreCase))
            _info.Missions.Add(new DemoMission { Ms = _match.StartMs, Name = _match.Mission, Type = _match.Type });
        else last.Type ??= _match.Type;
    }

    // A death message classified by the stock templates; null when it is not one.
    public DeathMessage Classify(string text)
    {
        foreach (var (cat, fixedText, re) in Patterns)
        {
            if (!text.Contains(fixedText, StringComparison.Ordinal)) continue;
            var m = re.Match(text);
            if (!m.Success) continue;
            string k = m.Groups["k"].Success ? m.Groups["k"].Value : null, v = m.Groups["v"].Success ? m.Groups["v"].Value : null;
            if ((k != null && !_names.Contains(k)) || (v != null && !_names.Contains(v))) continue;
            return cat switch
            {
                "Suicide" => new DeathMessage("Suicide", cat, null, k),
                "TeamKill" => new DeathMessage("TeamKill", cat, k, v),
                _ => k == null ? new DeathMessage("Death", cat, null, v) : new DeathMessage("Kill", cat, k, v),
            };
        }
        return null;
    }

    // A stock death message at ms reporting this victim's death (not one naming them as the killer).
    // victim null: a stock death message for anyone.
    public bool IsDeathText(uint ms, string text, string victim) =>
        _deathTexts.TryGetValue((ms, text), out var v) && (victim == null || string.Equals(v?.Trim(), victim.Trim(), StringComparison.OrdinalIgnoreCase));

    // A server message (types 0 and 1); returns the death it reports, if any.
    public DeathMessage OnMessage(uint ms, string text, int msgType)
    {
        Sync(ms);
        _now = ms;
        _match ??= NewMatch(ms);
        if (text == "Match started.")
        {
            // Warm-up does not count: restart the sheet with the players as they stand.
            StartMatch(ms, _match.Mission, _match.Type, dropCurrent: true);
            _match.Started = true;
            return null;
        }
        if (DuelMessage(ms, text)) return null;
        if (msgType != 0) { FlagMessage(ms, text, msgType); return null; }
        var d = Classify(text);
        if (d != null)
        {
            _deathTexts[(ms, text)] = d.Victim;
            Apply(d, ms);
            return d;
        }
        // Carrier kills are inferred from the kill and the drop; the server's bonus line would count them twice.
        if (text.EndsWith(" gets a bonus for killing the enemy flag carrier!", StringComparison.Ordinal)) return null;
        // Team deathmatch (dm.cs DMTEAM::echoScores, every 40 s): "Blood Eagle: -3, Diamond Sword: -5".
        var scores = Regex.Matches(text, @"(?:^|, )([^,]+?): (-?\d+)(?=,|$)");
        if (scores.Count > 1 && scores.Sum(s => s.Length) == text.Length && scores.All(s => TeamByName(s.Groups[1].Value) >= 0))
        {
            foreach (Match s in scores) _match.Scores[Key(TeamByName(s.Groups[1].Value))] = int.Parse(s.Groups[2].Value, CultureInfo.InvariantCulture);
            return null;
        }
        FlagMessage(ms, text, msgType);
        return null;
    }

    // Duel mods (DuelMOD.cs and its copies, type 1 to all when a duelist dies): "W has triumphed over L!", some adding
    // " (01:47)" or health, ammo and accuracy in brackets. Both must be players: the team-duel variant names teams.
    static readonly Regex DuelResult = new(@"^(.+) has triumphed over (.+?)!(?: *\((.*)\))?$", RegexOptions.CultureInvariant);
    bool DuelMessage(uint ms, string text)
    {
        var m = DuelResult.Match(text);
        if (!m.Success) return false;
        string winner = Who(m.Groups[1].Value), loser = Who(m.Groups[2].Value);
        if (!_names.Contains(winner) || !_names.Contains(loser)) return false;
        Stat(winner).DuelWins++; Stat(loser).DuelLosses++;
        Fact(ms, "duel", winner, loser, detail: m.Groups[3].Success ? m.Groups[3].Value : null);
        return true;
    }

    // A server message as received, for the facts export.
    public void OnRawMessage(uint ms, int from, int msgType, string text) => _info.Messages.Add(new FactMessage(ms, from, msgType, text));

    void Apply(DeathMessage d, uint ms)
    {
        Fact(ms, d.Kind.ToLowerInvariant(), d.Killer ?? d.Victim, d.Killer != null ? d.Victim : null, detail: d.Category);
        void Weapon(string name, int slot) { var s = Stat(name); if (!s.Weapons.TryGetValue(d.Category, out var kd)) s.Weapons[d.Category] = kd = new int[2]; kd[slot]++; }
        switch (d.Kind)
        {
            // As on the Tribes stats pages, a death with no killer (turret, fall, crush) counts as a suicide.
            case "Suicide": Stat(d.Victim).Suicides++; break;
            case "Death": var dv = Stat(d.Victim); dv.Suicides++; dv.NoKillerDeaths++; break;
            case "TeamKill": Stat(d.Killer).TeamKills++; Stat(d.Victim).TeamKilled++; break;
            case "Kill":
                Stat(d.Killer).Kills++; Weapon(d.Killer, 0);
                var v = Stat(d.Victim); v.Deaths++; Weapon(d.Victim, 1);
                if (d.Category == "Mortar") v.MortarDeaths++;
                // A flag carrier kill: the victim carries a flag, or dropped one just before this message.
                if (_flags.Values.Any(f => f.State == 1 && f.Carrier == d.Victim) ||
                    (_lastDrop.TryGetValue(d.Victim, out uint dropMs) && _now - dropMs <= 1000))
                { Stat(d.Killer).CarrierKills++; Fact(ms, "carrierkill", d.Killer, d.Victim); }
                else _lastKill[d.Victim] = (d.Killer, _now);
                break;
        }
    }
    readonly Dictionary<string, uint> _lastDrop = new(StringComparer.Ordinal);
    readonly Dictionary<string, (string Killer, uint Ms)> _lastKill = new(StringComparer.Ordinal);
    uint _now;

    // A kill that only a mod's own wording reports, paired by name with a death.
    public void OnOtherKill(uint ms, string killer, string victim)
    {
        Apply(new DeathMessage("Kill", "Other", killer, victim), ms);
    }

    // A round, game or match win ("Intensive has won the game"); returns the team or -1.
    public int OnRoundWin(uint ms, string team)
    {
        int t = TeamByName(team);
        Fact(ms, "round", team: t, detail: team);
        if (t >= 0 && _match != null) _match.Rounds[Key(t)] = (_match.Rounds.TryGetValue(Key(t), out int n) ? n : 0) + 1;
        return t;
    }

    readonly Dictionary<int, int> _teamScore = new();
    bool _hadServerScore;
    public void OnTeamScore(uint ms, int team, int score, bool fromServer = false)
    {
        if (!_teamScore.TryGetValue(team, out int was) || was != score)
            Fact(ms, "score", other: score.ToString(CultureInfo.InvariantCulture), team: team, detail: fromServer ? "server" : null);
        _teamScore[team] = score;
        if (fromServer && score != 0) _hadServerScore = true;
    }

    // A tower capture or destroyed objective (the message in Detail).
    public void OnObjective(uint ms, int team, string who, string text)
    {
        Fact(ms, "objective", Who(who), team: team, detail: text);
        TallyObjective(team);
    }

    // A tower or objective capture for the capper's team.
    void TallyObjective(int team)
    {
        if (team >= 0 && _match != null) _match.Caps[Key(team)] = (_match.Caps.TryGetValue(Key(team), out int n) ? n : 0) + 1;
    }

    // The 3D carry bit (a player ghost's flag image), by name: who holds a flag since when, and this match's spans.
    // A carry starting while a dropped flag lies in the field is a pickup.
    // ponytail: one flag in the field at most; a mode with two flags and no take messages would need per-flag tracking.
    readonly Dictionary<string, (uint Since, bool Pickup)> _carrying = new(StringComparer.Ordinal);
    readonly List<(uint Start, string Name, uint Held, bool Pickup)> _carries = new();
    bool _flagInField, _hadTake;
    public void OnCarry(uint ms, string name, bool carrying)
    {
        if (carrying) _carrying.TryAdd(name, (ms, _flagInField));
        else if (_carrying.Remove(name, out var c))
        {
            _carries.Add((c.Since, name, ms - c.Since, c.Pickup));
            Fact(c.Since, "carry", name, detail: (ms - c.Since).ToString(CultureInfo.InvariantCulture));
            _flagInField = true;
        }
    }

    void FlagMessage(uint ms, string text, int msgType)
    {
        Match m;
        (int State, string Carrier, uint Since, List<string> Run) F(int team) => _flags.TryGetValue(team, out var f) ? f : (0, null, 0, new List<string>());
        void EndCarry(int team) { var f = F(team); if (f.State == 1 && f.Carrier != null) Stat(f.Carrier).FlagMs += ms - f.Since; }
        if (ObjectiveFlagMessage(ms, text)) return;
        // Hunters (FlagHunter.cs and its copies): flags returned to the Nexus. "You returned", "Teammate/Enemy X has
        // returned" in team mode, "X has returned" in free-for-all. Each return is a cap.
        if ((m = Regex.Match(text, @"^(?:You|(.+?) has) returned (\d+) flags? for a score of (\d+)!")).Success)
        {
            string who = m.Groups[1].Success ? m.Groups[1].Value : PovName;
            if (who != null && !_names.Contains(who) && Regex.Match(who, "^(?:Teammate|Enemy) (.+)$") is { Success: true } p) who = p.Groups[1].Value;
            if (who == null || !_names.Contains(who)) return;
            Stat(who).Caps++;
            Fact(ms, "cap", who, m.Groups[3].Value, detail: m.Groups[2].Value);
            TallyObjective(TeamOf(who));
            return;
        }
        if ((m = Regex.Match(text, @"^(.+?) took the (.+) flag!")).Success)
        {
            int team = TeamByName(m.Groups[2].Value); if (team < 0) return;
            string who = Who(m.Groups[1].Value); var f = F(team);
            _hadTake = true;
            if (f.State == 2) Stat(who).Pickups++; else { Stat(who).Grabs++; f.Run = new List<string>(); }
            Fact(ms, f.State == 2 ? "pickup" : "grab", who, team: team);
            f.Run.Add(who);
            _flags[team] = (1, who, ms, f.Run);
        }
        else if ((m = Regex.Match(text, @"^(.+?) dropped the (.+) flag!")).Success)
        {
            int team = TeamByName(m.Groups[2].Value); if (team < 0) return;
            string who = Who(m.Groups[1].Value);
            EndCarry(team); Stat(who).Drops++;
            Fact(ms, "drop", who, team: team);
            _lastDrop[who] = ms;
            // Killed first, the flag dropped after: that kill was a carrier kill.
            if (_lastKill.Remove(who, out var k) && ms - k.Ms <= 1000) { Stat(k.Killer).CarrierKills++; Fact(ms, "carrierkill", k.Killer, who); }
            _flags[team] = (2, null, ms, F(team).Run);
        }
        else if ((m = Regex.Match(text, @"^(.+?) captured the (.+) flag!")).Success)
        {
            int team = TeamByName(m.Groups[2].Value); if (team < 0) return;
            string who = Who(m.Groups[1].Value);
            EndCarry(team); Stat(who).Caps++;
            Fact(ms, "cap", who, team: team);
            foreach (var helper in F(team).Run.Distinct()) if (helper != who) { Stat(helper).Assists++; Fact(ms, "assist", helper, team: team); }
            int capTeam = TeamOf(who);
            if (capTeam >= 0 && _match != null) _match.Caps[Key(capTeam)] = (_match.Caps.TryGetValue(Key(capTeam), out int n) ? n : 0) + 1;
            _flags.Remove(team);
        }
        else if ((m = Regex.Match(text, @"^(.+?) returned the (.+) flag!")).Success)
        {
            int team = TeamByName(m.Groups[2].Value); if (team < 0) return;
            string who = Who(m.Groups[1].Value); var s = Stat(who);
            s.Returns++;
            // A standoff return: the returner's team holds the other flag at the same moment.
            bool standoff = _flags.Any(kv => kv.Key != team && kv.Value.State == 1 && kv.Value.Carrier != null && TeamOf(kv.Value.Carrier) == team);
            if (standoff) s.StandoffReturns++;
            Fact(ms, "return", who, team: team, detail: standoff ? "standoff" : null);
            EndCarry(team); _flags.Remove(team);
        }
        else if ((m = Regex.Match(text, @"^The (.+) flag was returned to base")).Success)
        {
            int team = TeamByName(m.Groups[1].Value); if (team >= 0) { EndCarry(team); _flags.Remove(team); Fact(ms, "flagreset", team: team); }
        }
        else if (text.StartsWith("Your flag was returned to base", StringComparison.Ordinal))
        {
            int team = _stream.Players.TryGetValue(_povId, out var me) ? me.Team : -1;
            if (team >= 0) { EndCarry(team); _flags.Remove(team); Fact(ms, "flagreset", team: team); }
        }
        // Stock's third auto-return wording (its typo included), sent to the recorder: the other team's flag, known with two teams.
        else if (text.StartsWith("The enemy flag was returned to thier base", StringComparison.Ordinal))
        {
            int mine = _stream.Players.TryGetValue(_povId, out var me) ? me.Team : -1;
            var others = _stream.Teams.Keys.Where(t => t >= 0 && t != mine).ToList();
            if (mine >= 0 && others.Count == 1) { EndCarry(others[0]); _flags.Remove(others[0]); Fact(ms, "flagreset", team: others[0]); }
        }
    }

    // Find and Retrieve (flag-original.cs): named flags ("the East Flag") are taken, dropped and conveyed to base.
    // Ends in "." where a CTF team flag line ends in "!"; a drop names no team flag.
    readonly Dictionary<string, (bool Dropped, string Carrier, uint Since)> _objFlags = new(StringComparer.Ordinal);
    bool ObjectiveFlagMessage(uint ms, string text)
    {
        Match m;
        void EndCarry(string flag) { if (_objFlags.TryGetValue(flag, out var f) && f.Carrier != null) Stat(f.Carrier).FlagMs += ms - f.Since; }
        if ((m = Regex.Match(text, @"^(.+?) took (.+?)(?: from the .+ team)?\.(?:~w\S*)?$")).Success)
        {
            string who = Who(m.Groups[1].Value), flag = m.Groups[2].Value;
            bool pickup = _objFlags.TryGetValue(flag, out var f) && f.Dropped;
            _hadTake = true;
            if (pickup) Stat(who).Pickups++; else Stat(who).Grabs++;
            Fact(ms, pickup ? "pickup" : "grab", who, detail: flag);
            _objFlags[flag] = (false, who, ms);
            return true;
        }
        if ((m = Regex.Match(text, @"^(.+?) dropped (.+)!$")).Success &&
            !(Regex.Match(m.Groups[2].Value, @"^the (.+) flag$") is { Success: true } cf && TeamByName(cf.Groups[1].Value) >= 0))
        {
            string who = Who(m.Groups[1].Value), flag = m.Groups[2].Value;
            EndCarry(flag); Stat(who).Drops++; _lastDrop[who] = ms;
            Fact(ms, "drop", who, detail: flag);
            if (_lastKill.Remove(who, out var k) && ms - k.Ms <= 1000) { Stat(k.Killer).CarrierKills++; Fact(ms, "carrierkill", k.Killer, who); }
            _objFlags[flag] = (true, null, ms);
            return true;
        }
        if ((m = Regex.Match(text, @"^(.+?) conveyed (.+) to base\.")).Success)
        {
            string who = Who(m.Groups[1].Value), flag = m.Groups[2].Value;
            EndCarry(flag); Stat(who).Caps++; _objFlags.Remove(flag);
            Fact(ms, "cap", who, detail: flag);
            TallyObjective(TeamOf(who));
            return true;
        }
        // "... was not put in a flag stand in time!", "You didn't get <flag> to a flag stand in time!" (flag-original.cs)
        if (text.Contains("returned to its initial position", StringComparison.Ordinal) || text.Contains("a flag stand in time", StringComparison.Ordinal))
        {
            foreach (var flag in _objFlags.Keys.Where(f => text.Contains(f, StringComparison.Ordinal)).ToList()) { EndCarry(flag); _objFlags.Remove(flag); Fact(ms, "flagreset", detail: flag); }
            return true;
        }
        // Rabbit and Team Rabbit's single flag, and the second line of "The flag was dropped outside the mission area" (flag.cs).
        if (text.StartsWith("The flag was returned to base", StringComparison.Ordinal) || text.StartsWith("and was returned to base", StringComparison.Ordinal))
        {
            foreach (var flag in _objFlags.Keys) EndCarry(flag);
            _objFlags.Clear(); _flagInField = false;
            Fact(ms, "flagreset");
            return true;
        }
        return false;
    }

    public DemoInfo Finish(uint endMs)
    {
        Sync(endMs);
        foreach (var p in _stream.Players.Values)
            if (p.Name != null && _seen.TryGetValue(p.Name, out var seen)) _seen[p.Name] = seen with { LastMs = endMs };
        EndMatch(endMs);
        _info.Recorder = PovName;
        int maxTeam = _stream.Teams.Count > 0 ? Math.Min(7, _stream.Teams.Keys.Max()) : -1;
        for (int t = 0; t <= maxTeam; t++)
            _info.TeamNames.Add(_stream.Teams.TryGetValue(t, out var ti) && !string.IsNullOrWhiteSpace(ti.Name) ? ti.Name : $"Team {t}");
        _info.Players = _seen.Values.OrderBy(p => p.Teams.Max()).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        _info.StatsHtml = DemoStatsPage.Html(_info);
        // A late-paired kill (OnOtherKill) is logged after later events: stable sort by time.
        _info.Events = _events.Select(e => e.Event with { Match = _matchIndex.TryGetValue(e.Seq, out int i) ? i : null })
            .OrderBy(e => e.Ms).ToList();
        return _info;
    }
}

static class DemoStatsPage
{
    static string E(string s) => WebUtility.HtmlEncode(s ?? "");
    static string Clock(uint ms) => ms >= 3_600_000 ? $"{ms / 3_600_000}:{ms / 60000 % 60:00}:{ms / 1000 % 60:00}" : $"{ms / 60000:00}:{ms / 1000 % 60:00}";
    static string T(uint ms) => ms == 0 ? "0" : $"<span class=\"bold\">{Clock(ms)}</span>";
    static string Kd(int[] kd) => kd == null ? "0/0" : $"{kd[0]}/{kd[1]}";

    // The stylesheet of the Tribes stats pages (stats\style.css), trimmed to the classes used here.
    const string Style = @"body{width:99%;font-family:tahoma,serif;font-size:12px;color:#000;margin:0;background:#fff}
span.bold{font-weight:bold}span.value{font-weight:bold}div.spacer{padding-top:20px}
div.content{margin:4px;padding:1px;background:#ccd8ea}div.body{margin:4px;padding:10px 1px 1px 10px}
table{border-collapse:separate;border-spacing:1px;min-width:500px;margin-bottom:14px}table.stats{font-size:10px}
th{background:#000;font-size:14px;color:#fff;font-weight:bold;text-align:left}tr.title{background:#abc0df}
tr.alt0{background:#f5f5f5}tr.alt1{background:#dcdcdc}tr.total{background:#C2C5D6}td{text-align:center}td.t{text-align:left}
h2{font-size:15px;margin:18px 4px 4px}p.note{margin:4px;color:#444}";

    public static string Html(DemoInfo info)
    {
        var b = new StringBuilder();
        string Team(int t) => t < 0 ? "Observers" : t < info.TeamNames.Count ? info.TeamNames[t] : $"Team {t}";
        b.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Demo Stats</title><style>").Append(Style).Append("</style></head><body><div class=\"spacer\"></div><div class=\"content\">");
        void Row(string label, string value) { if (!string.IsNullOrWhiteSpace(value)) b.Append($"<span class=\"label\">{E(label)}:</span> <span class=\"value\">{value}</span><br />"); }
        Row("Server version", E(info.ServerVersion ?? "unknown (the server did not announce it)"));
        Row("Server", E(info.Host));
        Row("Mods", E(info.Mods));
        Row("Recorded by", E(info.Recorder));
        Row("Recording format", E(info.RecordingFormat));
        // Each match below names its mission and lists its players; here only what no match section shows.
        var matchMissions = info.Matches.Select(m => m.Mission).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Row("Other missions", E(string.Join(", ", info.Missions.Where(m => !matchMissions.Contains(m.Name ?? ""))
            .Select(m => $"{m.Name}{(m.Type != null ? $" ({m.Type})" : "")} at {Clock(m.Ms)}"))));
        var inMatch = info.Matches.SelectMany(m => m.Players).Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var others = info.Players.Where(p => !inMatch.Contains(p.Name)).ToList();
        Row("Players seen", E(info.Players.Count.ToString(CultureInfo.InvariantCulture)));
        Row("Not in a match", E(string.Join(", ", others.Select(p => p.Name + (p.Teams.All(t => t < 0) ? " (observer)" : "")))));
        b.Append("</div>");

        int n = 0;
        foreach (var m in info.Matches)
        {
            n++;
            var teams = m.Players.Select(p => p.Team).Distinct().OrderBy(t => t < 0 ? 99 : t).ToList();
            b.Append($"<h2>{(info.Matches.Count > 1 ? $"{n}. " : "")}{E(m.Mission ?? "Unknown mission")}{(m.Type != null ? " · " + E(m.Type) : "")}</h2><div class=\"content\">");
            Row("Length", $"<span class=\"bold\">{Clock(m.EndMs - m.StartMs)}</span>" + (m.Started ? " from \"Match started.\"" : " (whole mission: no match start was recorded)")
                + (info.Matches.Count > 1 ? $" at {Clock(m.StartMs)}" : ""));
            // One result line: the server's score, else round wins, else captures (the Totals rows hold the rest).
            var playTeams = teams.Where(t => t >= 0).ToList();
            // Deathmatch (dm.cs) has no flags; with one team it is free-for-all, ranked by efficiency.
            // Free-for-all as dm.cs decides it: the mission has one team ($numTeams), however many play.
            bool dm = string.Equals(m.Type, "DM", StringComparison.OrdinalIgnoreCase), ffa = dm && info.TeamNames.Count <= 1;
            if (ffa)
            {
                // dm.cs "The Best Player(s)": the top efficiency, ties included, when above 0.
                int top = m.Players.Select(p => p.Efficiency).DefaultIfEmpty(0).Max();
                Row("Result", top > 0 ? E(string.Join(", ", m.Players.Where(p => p.Efficiency == top).Select(p => p.Name))) + $" with an efficiency of {top}%" : "no player with an efficiency above 0%");
            }
            else
            {
                var (tally, unit) = m.Scores.Count > 0 ? (m.Scores, "score") : m.Rounds.Count > 0 ? (m.Rounds, "round wins") : (m.Caps, "captures");
                Row("Result", E(string.Join(" · ", playTeams.Select(t => $"{Team(t)} {tally.GetValueOrDefault(t.ToString(CultureInfo.InvariantCulture))}"))) + $" ({unit})");
            }
            b.Append("</div><div class=\"body\">");

            b.Append($"<table class=\"time\"><tr><th colspan=\"{(dm ? 2 : 3) + playTeams.Count}\">Time Info</th></tr><tr class=\"title\"><td class=\"t\">Name</td><td>OBs Time</td>");
            foreach (var t in playTeams) b.Append($"<td>{E(Team(t))}</td>");
            b.Append(dm ? "</tr>" : "<td>Flag</td></tr>");
            foreach (var t in teams)
            {
                int alt = 1;
                foreach (var p in m.Players.Where(p => p.Team == t))
                {
                    b.Append($"<tr class=\"alt{alt ^= 1}\"><td class=\"t\">{E(p.Name)}</td><td>{T(p.TeamMs.GetValueOrDefault("-1"))}</td>");
                    foreach (var pt in playTeams) b.Append($"<td>{T(p.TeamMs.GetValueOrDefault(pt.ToString(CultureInfo.InvariantCulture)))}</td>");
                    b.Append(dm ? "</tr>" : $"<td>{T(p.FlagMs)}</td></tr>");
                }
            }
            b.Append("</table>");

            // Duel mods' results, as wins/losses, only where there were any.
            bool duels = m.Players.Any(p => p.DuelWins + p.DuelLosses > 0);
            b.Append($"<table class=\"stats\"><tr><th colspan=\"{(dm ? 16 : 20) + (duels ? 1 : 0)}\">Match Stats</th></tr><tr class=\"title\"><td class=\"t\">Player</td><td>Rating</td><td>K/D</td>");
            foreach (var c in DemoInfoBuilder.ColumnsFor(dm)) b.Append($"<td>{c}</td>");
            b.Append(dm ? "<td>Suic</td><td>TK</td><td>Deaths</td><td>Efficiency</td><td>Score</td>"
                : "<td>Suic</td><td>TK</td><td>CKill</td><td>Grb</td><td>Pckup</td><td>Drp</td><td>Ret</td><td>Stdoff Ret</td><td>Assists</td><td>Cap</td>");
            b.Append(duels ? "<td>Duels W/L</td></tr>" : "</tr>");
            foreach (var t in playTeams)
            {
                var rows = m.Players.Where(p => p.Team == t).ToList();
                if (ffa) rows = rows.OrderByDescending(p => p.Efficiency).ThenByDescending(p => p.Kills).ToList();
                int alt = 1;
                foreach (var p in rows) StatRow(b, $"alt{alt ^= 1}", E(p.Name), p, dm, duels);
                var tot = new DemoPlayerStats();
                foreach (var p in rows)
                {
                    tot.BoardDeaths += p.BoardDeaths; tot.Score += p.Score;
                    tot.Rating += p.Rating; tot.Kills += p.Kills; tot.Deaths += p.Deaths; tot.Suicides += p.Suicides; tot.TeamKills += p.TeamKills; tot.TeamKilled += p.TeamKilled;
                    tot.CarrierKills += p.CarrierKills; tot.Grabs += p.Grabs; tot.Pickups += p.Pickups; tot.Drops += p.Drops; tot.Returns += p.Returns;
                    tot.StandoffReturns += p.StandoffReturns; tot.Assists += p.Assists; tot.Caps += p.Caps;
                    tot.DuelWins += p.DuelWins; tot.DuelLosses += p.DuelLosses;
                    foreach (var (c, kd) in p.Weapons) { if (!tot.Weapons.TryGetValue(c, out var a)) tot.Weapons[c] = a = new int[2]; a[0] += kd[0]; a[1] += kd[1]; }
                }
                if (!ffa) StatRow(b, "total", E(Team(t)) + " Totals", tot, dm, duels);
            }
            b.Append("</table></div>");
        }
        b.Append("<p class=\"note\">Built from the server messages in the recording. Kills reported only in a mod's own wording count in K/D without a weapon."
            + (info.Matches.Any(m => string.Equals(m.Type, "DM", StringComparison.OrdinalIgnoreCase))
                ? " Deathmatch Kills, Deaths, Efficiency and Score count as the 1.11 scoreboard does: deaths include suicides and team kills made." : "")
            + "</p></body></html>");
        return b.ToString();
    }

    static void StatRow(StringBuilder b, string cls, string name, DemoPlayerStats p, bool dm, bool duels)
    {
        b.Append($"<tr class=\"{cls}\"><td class=\"t\">{name}</td><td>{p.Rating}</td><td>{p.Kills}/{p.Deaths}</td>");
        foreach (var c in DemoInfoBuilder.ColumnsFor(dm)) b.Append($"<td>{Kd(p.Weapons.GetValueOrDefault(c))}</td>");
        b.Append($"<td>{p.Suicides}</td><td>{p.TeamKills}/{p.TeamKilled}</td>");
        // Kills are in K/D; Deaths is the scoreboard's (suicides and team kills included).
        b.Append(dm ? $"<td>{p.BoardDeaths}</td><td>{(cls == "total" ? "" : p.Efficiency + "%")}</td><td>{p.Score}</td>"
            : $"<td>{p.CarrierKills}</td><td>{p.Grabs}</td><td>{p.Pickups}</td><td>{p.Drops}</td><td>{p.Returns}</td><td>{p.StandoffReturns}</td><td>{p.Assists}</td><td>{p.Caps}</td>");
        b.Append(duels ? $"<td>{p.DuelWins}/{p.DuelLosses}</td></tr>" : "</tr>");
    }
}
