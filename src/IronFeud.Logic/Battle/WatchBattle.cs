using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.AI;
using IronFeud.Logic.Mech;

namespace IronFeud.Logic.Battle;

public enum WatchKind { Duel, Pairs, Lance }

/// <summary>
/// The AI-versus-AI battles of the watch modes, built here so that the game and a headless replay field exactly the
/// same battle: map, seed, round, line-up and personalities decide everything that happens in it.
/// </summary>
public static class WatchBattle
{
    public static readonly string[] Maps = { "nml", "hills", "flat" };

    public static ArenaMap Map(string map, uint seed) => map == "nml" ? ArenaMap.NoMansLand(seed) : ArenaMap.Arena(seed, hills: map == "hills");

    /// <summary>The battle's own random seed: the round shifts it, so every restart plays out differently.</summary>
    public static uint BattleSeed(uint seed, uint round) => seed * 31u + round;

    public static BattleSim Create(WatchKind kind, string map, uint seed, uint round, IReadOnlyDictionary<string, Personality>? personalities = null,
        IReadOnlyDictionary<string, PilotSkill>? skills = null)
    {
        var battle = new BattleSim(Map(map, seed), BattleSeed(seed, round));
        Spawn(battle, kind, round, personalities, skills);
        return battle;
    }

    /// <summary>
    /// Alpha starts at +z facing -z, Bravo at -z facing +z. <paramref name="personalities"/> replaces a unit's
    /// personality by its name (the watch modes let the viewer change them); <paramref name="skills"/> sets a unit's
    /// skill by its name, or a whole side's by "Alpha" / "Bravo" (specialists otherwise).
    /// </summary>
    public static void Spawn(BattleSim b, WatchKind kind, uint round, IReadOnlyDictionary<string, Personality>? personalities = null,
        IReadOnlyDictionary<string, PilotSkill>? skills = null)
    {
        void Ai(string name, int team, ChassisClass c, float x, float z, Personality p, MechModel model = MechModel.Bascinet) =>
            b.AddUnit(name, team, MechChassis.Create(c, model), new Vector3(x, 0f, z), team == 0 ? 0f : MathF.PI,
                personalities != null && personalities.TryGetValue(name, out var chosen) ? chosen : p,
                skill: skills == null ? null : skills.TryGetValue(name, out var own) ? own : skills.GetValueOrDefault(name.Split('-')[0]));

        const ChassisClass M = ChassisClass.Medium;
        const MechModel BR = MechModel.Brigandine;
        const float z = ArenaMap.ArenaSpawnZ, z2 = z + 17f, x = 30f;
        switch (kind)
        {
            case WatchKind.Duel:
                Ai("Alpha-1", 0, M, 0f, z, Personality.Balanced);
                Ai("Bravo-1", 1, M, 0f, -z, Personality.Brawler, BR);
                break;
            case WatchKind.Pairs:
                Ai("Alpha-1", 0, M, x, z, Personality.Brawler);
                Ai("Alpha-2", 0, M, -x, z2, Personality.Sniper, BR);
                Ai("Bravo-1", 1, M, -x, -z, Personality.Balanced, BR);
                Ai("Bravo-2", 1, M, x, -z2, Personality.Sniper);
                break;
            case WatchKind.Lance:
                // One of each class per side: light skirmisher, medium, heavy line, assault anchor, each its class's
                // dedicated design. Both sides field the same lance on a point-symmetric map: a fair match (mirrored model
                // mixes tilted it ~59-41). The light and medium designs alternate with each restart, the heavy every second one.
                bool first = round % 2 == 1;
                MechModel light = first ? MechModel.Sicklefoot : MechModel.Bodkin, medium = first ? MechModel.Bascinet : BR;
                foreach (var (team, sign, name) in new[] { (0, 1f, "Alpha"), (1, -1f, "Bravo") })
                {
                    Ai($"{name}-1", team, ChassisClass.Light, -45f * sign, sign * z, Personality.Balanced, light);
                    Ai($"{name}-2", team, M, -15f * sign, sign * z, Personality.Balanced, medium);
                    Ai($"{name}-3", team, ChassisClass.Heavy, 15f * sign, sign * z2, Personality.Balanced, round % 4 < 2 ? MechModel.Harrow : MechModel.Pavise);
                    Ai($"{name}-4", team, ChassisClass.Assault, 45f * sign, sign * z2, Personality.Sniper, MechModel.Barbican);
                }
                break;
        }
    }
}

/// <summary>
/// A moment in a watched battle, written by the viewer (B in a watch mode) and enough to play that battle again
/// headless up to that moment: one line of text in <c>bookmarks.log</c>.
/// </summary>
public sealed record Bookmark(WatchKind Kind, string Map, uint Seed, uint Round, float Time, string Unit, float X, float Z, IReadOnlyDictionary<string, Personality> Personalities)
{
    /// <summary>Pilot skills that were not the default, by unit name or side (see <see cref="WatchBattle.Spawn"/>).</summary>
    public IReadOnlyDictionary<string, PilotSkill> Skills { get; init; } = new Dictionary<string, PilotSkill>();

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public BattleSim Battle() => WatchBattle.Create(Kind, Map, Seed, Round, Personalities, Skills);

    /// <summary>How to start the game at this moment.</summary>
    public string Command => string.Format(Inv, "godot --path . -- --watch={0} --map={1} --seed={2} --round={3} --select={4} --at={5:0}",
        Kind switch { WatchKind.Duel => "1v1", WatchKind.Pairs => "2v2", _ => "lance" }, Map, Seed, Round, Unit, MathF.Max(0f, Time - 10f));

    public string Format() => string.Format(Inv, "kind={0} map={1} seed={2} round={3} t={4:0.00} unit={5} x={6:0.0} z={7:0.0} personalities={8} skills={9}",
        Kind, Map, Seed, Round, Time, Unit, X, Z, string.Join(",", Personalities.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}:{p.Value.Name}")),
        string.Join(",", Skills.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}:{p.Value.Name}")));

    public static Bookmark Parse(string line)
    {
        var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split('=', 2)).Where(s => s.Length == 2).ToDictionary(s => s[0], s => s[1]);
        var personalities = new Dictionary<string, Personality>();
        foreach (string pair in f.GetValueOrDefault("personalities", "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] p = pair.Split(':');
            personalities[p[0]] = Personality.All.First(x => x.Name == p[1]);
        }
        var skills = new Dictionary<string, PilotSkill>();
        foreach (string pair in f.GetValueOrDefault("skills", "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] p = pair.Split(':');
            if (PilotSkill.Named(p[1]) is { } skill) skills[p[0]] = skill;
        }
        return new Bookmark(Enum.Parse<WatchKind>(f["kind"]), f["map"], uint.Parse(f["seed"], Inv), uint.Parse(f["round"], Inv),
            float.Parse(f["t"], Inv), f["unit"], float.Parse(f["x"], Inv), float.Parse(f["z"], Inv), personalities) { Skills = skills };
    }
}
