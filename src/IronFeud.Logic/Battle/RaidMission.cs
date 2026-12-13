using System;
using System.Collections.Generic;
using System.Numerics;
using IronFeud.Logic.AI;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;

namespace IronFeud.Logic.Battle;

public enum MissionState { Running, Won, Lost }

/// <summary>How an AI flies the whole raid (headless runs): everyone to A then B, or the leader alone to B.</summary>
public enum RaidPlan { Together, Split }

/// <summary>
/// The first mission (docs/packages/01-first-mission.md): a lance of three raids two sites that lie far apart, each
/// with a structure to shoot down, before an enemy lance arrives. Won when both structures are down and the leader
/// still stands; lost when the leader is out. Owns its <see cref="BattleSim"/>: step the mission, not the battle.
/// The leader is the player (no AI) or, for headless runs, an AI flying a <see cref="RaidPlan"/>.
/// </summary>
public sealed class RaidMission
{
    /// <summary>Seconds until the reinforcements come in.</summary>
    public float TimeLimit = 240f;

    /// <summary>Structure strength at each site.</summary>
    public const float TargetHp = 450f;

    public const float GuardLeash = 220f, HuntLeash = 260f;

    /// <summary>Lancemates' slots behind the leader (x to its right, y behind), metres.</summary>
    public static readonly Vector2[] Slots = { new(-28f, 24f), new(28f, 24f) };

    public static readonly MechModel[] DefaultLance = { MechModel.Sicklefoot, MechModel.Bascinet, MechModel.Harrow };

    public readonly BattleSim Battle;
    public readonly BattleUnit Leader;
    public readonly List<BattleUnit> Lancemates = new();
    public readonly Structure[] Targets;
    public readonly List<BattleUnit> Reinforcements = new();

    public MissionState State { get; private set; }

    /// <summary>Why it ended, for the banner.</summary>
    public string Outcome { get; private set; } = "";
    public bool Reinforced { get; private set; }
    public float TimeLeft => MathF.Max(0f, TimeLimit - Battle.Time);

    /// <summary>Something the leader's pilot is told (radio): text, and the unit or place it is about.</summary>
    public event Action<string, BattleUnit?>? Notice;

    private readonly Dictionary<BattleUnit, BattleUnit?> _calls = new();
    private readonly HashSet<Structure> _reported = new();
    private bool _warned;
    private float _nextHunt;

    /// <summary>Who flies what (package 02): the garrison is green, the relief lance is regulars, the raiders are good.</summary>
    public PilotSkill GuardSkill = PilotSkill.Cadet, ReliefSkill = PilotSkill.Soldier;

    /// <param name="lance">Leader first, then the two lancemates.</param>
    /// <param name="leaderAi">Null: the leader is flown from outside (the player).</param>
    /// <param name="guards">Skill of the garrison (cadets by default).</param>
    /// <param name="difficulty">Factor on the damage the leader's mech takes (1 = as it comes).</param>
    public RaidMission(uint seed, MechModel[]? lance = null, Personality? leaderAi = null, RaidPlan plan = RaidPlan.Split, PilotSkill? guards = null, float difficulty = 1f)
    {
        if (guards != null) GuardSkill = guards;
        lance ??= DefaultLance;
        Battle = new BattleSim(ArenaMap.Raid(seed), seed * 31u + 5u) { TrackOutcome = false };
        Vector3 start = ArenaMap.RaidStart;
        float heading = MathUtil.Heading(ArenaMap.RaidSiteA - start);
        Vector3 Slot(Vector2 s) => start + MathUtil.Right(heading) * s.X - MathUtil.Forward(heading) * s.Y;

        Leader = Battle.AddUnit("Lead", 0, MechChassis.Design(lance[0]), start, heading, leaderAi);
        Leader.IncomingDamage = difficulty;
        for (int i = 1; i < lance.Length; i++)
            Lancemates.Add(Battle.AddUnit($"Wing-{i}", 0, MechChassis.Design(lance[i]), Slot(Slots[(i - 1) % Slots.Length]), heading, Personality.Balanced));

        Vector3 a = ArenaMap.RaidSiteA, b = ArenaMap.RaidSiteB;
        Targets = new[]
        {
            Battle.AddStructure("Objective A", 1, a.X, a.Z, 16f, 16f, 14f, TargetHp),
            Battle.AddStructure("Objective B", 1, b.X, b.Z, 16f, 16f, 14f, TargetHp),
        };
        // Site A is held in strength, site B by a picket: A is a fight for the lance's weight, B a run for its speed.
        Guard("Guard A-1", MechModel.Pavise, a + new Vector3(35f, 0f, -30f), a, Personality.Balanced);
        Guard("Guard A-2", MechModel.Brigandine, a + new Vector3(-40f, 0f, -25f), a, Personality.Brawler);
        Guard("Guard B-1", MechModel.Bodkin, b + new Vector3(30f, 0f, 30f), b, Personality.Balanced);

        FormUp();
        if (leaderAi == null) return;
        // An AI in the leader's seat: split sends it alone to the far site while the wing takes the near one.
        if (plan == RaidPlan.Split)
        {
            Leader.Ai!.Give(PilotOrder.Raze(Targets[1], PilotOrder.Raze(Targets[0])));
            foreach (var m in Lancemates) m.Ai!.Give(PilotOrder.Raze(Targets[0], PilotOrder.Raze(Targets[1])));
        }
        else
        {
            Leader.Ai!.Give(PilotOrder.Raze(Targets[0], PilotOrder.Raze(Targets[1])));
            foreach (var m in Lancemates) m.Ai!.Give(PilotOrder.Raze(Targets[0], PilotOrder.Raze(Targets[1])));
        }
    }

    private void Guard(string name, MechModel model, Vector3 at, Vector3 site, Personality p)
    {
        var u = Battle.AddUnit(name, 1, MechChassis.Design(model), Battle.Map.ClampDestination(at), MathUtil.Heading(ArenaMap.RaidStart - site), p, skill: GuardSkill);
        u.Ai!.Give(PilotOrder.Guard(site, GuardLeash));
    }

    public void Step(float h)
    {
        Battle.Step(h);
        if (State != MissionState.Running) return;

        foreach (var t in Targets)
            if (t.Destroyed && _reported.Add(t)) Notice?.Invoke($"{t.Name} destroyed", null);

        // Radio: a lancemate that starts calling for support tells the leader who is on it.
        foreach (var m in Lancemates)
        {
            var pest = m.IsOut ? null : m.Ai?.HelpWanted;
            if (pest != null && _calls.GetValueOrDefault(m) != pest) Notice?.Invoke($"{m.Name} calls for support: {pest.Name} is on it", m);
            _calls[m] = pest;
        }

        if (!_warned && TimeLeft <= 60f)
        {
            _warned = true;
            Notice?.Invoke("Enemy reinforcements one minute out", null);
        }
        if (!Reinforced && Battle.Time >= TimeLimit) Reinforce();
        if (Reinforced && Battle.Time >= _nextHunt) Hunt();

        if (Leader.IsOut) End(MissionState.Lost, "your mech is out");
        else if (Array.TrueForAll(Targets, t => t.Destroyed)) End(MissionState.Won, "both objectives destroyed");
    }

    private void End(MissionState state, string why)
    {
        State = state;
        Outcome = why;
    }

    /// <summary>The relief lance comes in at the north-east edge and goes for the raiders.</summary>
    private void Reinforce()
    {
        Reinforced = true;
        Vector3 at = ArenaMap.RaidEntry;
        float heading = MathUtil.Heading(ArenaMap.RaidSiteA - at);
        var models = new[] { MechModel.Harrow, MechModel.Bascinet, MechModel.Brigandine, MechModel.Sicklefoot };
        for (int i = 0; i < models.Length; i++)
        {
            Vector3 p = at + MathUtil.Right(heading) * ((i - 1.5f) * 26f);
            Reinforcements.Add(Battle.AddUnit($"Relief-{i + 1}", 1, MechChassis.Design(models[i]), Battle.Map.ClampDestination(p), heading, Personality.Balanced, skill: ReliefSkill));
        }
        Notice?.Invoke("Enemy reinforcements have arrived", Reinforcements[0]);
        Hunt();
    }

    /// <summary>
    /// The relief lance is told where the raiders are (the garrison reports them): every few seconds each of its
    /// pilots is sent to the nearest raider still standing, and fights from there on its own judgement.
    /// </summary>
    private void Hunt()
    {
        _nextHunt = Battle.Time + 5f;
        foreach (var r in Reinforcements)
        {
            if (r.IsOut) continue;
            BattleUnit? prey = null;
            float best = float.MaxValue;
            foreach (var u in Battle.Units)
            {
                if (u.Team != 0 || u.IsOut) continue;
                float d = MathUtil.PlanarDistance(u.Position, r.Position);
                if (d < best) { best = d; prey = u; }
            }
            if (prey == null) continue;
            if (r.Ai!.Order.Kind == OrderKind.Guard) r.Ai.Order.Point = prey.Position;
            else r.Ai.Give(PilotOrder.Guard(prey.Position, HuntLeash));
        }
    }

    // ---------- the leader's orders to the wing ----------

    private IEnumerable<BattleUnit> Wing()
    {
        foreach (var m in Lancemates) if (!m.IsOut && m.Ai != null) yield return m;
    }

    /// <summary>What a lancemate falls back to once an attack order is done: the order it was under before.</summary>
    private static PilotOrder Standing(AiPilot ai) => ai.Order.Kind is OrderKind.Attack or OrderKind.Raze ? ai.Order.Then ?? PilotOrder.Free : ai.Order;

    /// <summary>Form on me: each lancemate keeps its slot behind the leader.</summary>
    public string FormUp()
    {
        int i = 0;
        foreach (var m in Lancemates)
        {
            if (!m.IsOut) m.Ai?.Give(PilotOrder.Follow(Leader, Slots[i % Slots.Length]));
            i++;
        }
        return "Form on me";
    }

    /// <summary>Hold this position: each lancemate stays where its slot is now.</summary>
    public string HoldHere()
    {
        foreach (var m in Wing())
            m.Ai!.Give(PilotOrder.Hold(m.Ai.Order.Kind == OrderKind.Follow ? m.Ai.Destination : m.Position));
        return "Hold this position";
    }

    /// <summary>Back to their own judgement.</summary>
    public string Release()
    {
        foreach (var m in Wing()) m.Ai!.Give(PilotOrder.Free);
        return "You are free";
    }

    /// <summary>Attack my target: that enemy until it is down, then back to what they were doing.</summary>
    public string Attack(BattleUnit target)
    {
        foreach (var m in Wing()) m.Ai!.Give(PilotOrder.Attack(target, Standing(m.Ai)));
        return $"Attack {target.Name}";
    }

    /// <summary>Shoot that structure down, then back to what they were doing.</summary>
    public string Raze(Structure target)
    {
        if (target.Destroyed) return $"{target.Name} is already down";
        foreach (var m in Wing()) m.Ai!.Give(PilotOrder.Raze(target, Standing(m.Ai)));
        return $"Take {target.Name}";
    }

    /// <summary>The standing objective the leader is further from: the one to send the wing to.</summary>
    public Structure? OtherObjective()
    {
        Structure? far = null;
        float best = -1f;
        foreach (var t in Targets)
        {
            float d = MathUtil.PlanarDistance(t.Center, Leader.Position);
            if (!t.Destroyed && d > best) { best = d; far = t; }
        }
        return far;
    }
}
