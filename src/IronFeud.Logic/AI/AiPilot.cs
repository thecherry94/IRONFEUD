using System;
using System.Collections.Generic;
using System.Numerics;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Logic.Mech.Weapons;

namespace IronFeud.Logic.AI;

public enum AiAction { Engage, Cool, Flank, Retreat, Search }

/// <summary>
/// What a mech is for in a team, from its weight class: lights skirmish (never park, circle and weave, hard to track),
/// mediums fight from cover but relocate when hit or after 8-12 s on a spot, heavies hold a line from hull-down spots,
/// assaults anchor it (the pilot treats the two alike so far: they differ through their chassis).
/// </summary>
public enum AiRole { Skirmisher, Flex, Line, Anchor }

/// <summary>What a pilot remembers about an enemy. Position and velocity are ground-plane estimates.</summary>
public sealed class Contact
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float LastSeen;

    /// <summary>Start of the current stretch of visibility (reaction time counts from here).</summary>
    public float FirstSeen;
    public bool Visible;

    /// <summary>Torso centre and cockpit height above the ground, as last observed.</summary>
    public float AimHeight = 7f, EyeHeight = 8.3f;

    /// <summary>Torso size as last observed (radius of its hit sphere): how big the target looks.</summary>
    public float Radius = 2.4f;

    /// <summary>Heading its torso faced when last seen: its thin rear armour is on the opposite side.</summary>
    public float Facing;

    /// <summary>Bearing (heading from the contact) of its rear, the way a flanker wants to get round to.</summary>
    public float RearBearing => Facing + MathF.PI;

    /// <summary>Known through the lance radar (a teammate sees it), not by this pilot's own eyes.</summary>
    public bool Shared;

    /// <summary>Heading its legs pointed when last seen. The torso swings in a moment; the legs turn slowly.</summary>
    public float Hull;
}

/// <summary>
/// The arena prototype's utility AI (docs/combat-ai.md). It writes only <see cref="MechInput"/>, perceives through
/// line of sight, radar range and being shot, and aims with Gaussian error. Thinks every 0.35 s (staggered), steers
/// and aims every tick. All state the debug overlay needs is public.
/// </summary>
public sealed partial class AiPilot
{
    public const float ThinkInterval = 0.35f;
    // Distances are the prototype's ×2 (its mechs walked at 4 m/s; ours run at 11-36 m/s).
    public const float SensorRange = 600f, RadarRange = 260f, ContactMemory = 15f;

    /// <summary>Full period of the evasive weave (seconds).</summary>
    public const float EvadePeriod = 2f;

    /// <summary>Aim error against a target our lance has marked.</summary>
    public const float MarkedAimFactor = 0.75f;

    public const int LogLength = 9;
    public static readonly int ActionCount = Enum.GetValues<AiAction>().Length;
    private static readonly float[] SteerOffsets = { 0f, 0.3f, -0.3f, 0.6f, -0.6f, 0.9f, -0.9f, 1.3f, -1.3f, 1.8f, -1.8f, 2.4f, -2.4f };

    public Personality Personality;

    /// <summary>How good this pilot is (see <see cref="PilotSkill"/>); Specialist unless set.</summary>
    public PilotSkill Skill = PilotSkill.Specialist;

    /// <summary>Set from the chassis class on the first tick.</summary>
    public AiRole Role { get; private set; } = AiRole.Flex;

    /// <summary>
    /// The heavy or assault this medium escorts (set by the squad coordinator). An escort fights freely until
    /// something threatens its ward (close in, or at its back; lights first), then hunts it from beside the ward.
    /// </summary>
    public BattleUnit? Ward
    {
        get => _ward;
        internal set
        {
            if (value == _ward) return;
            _ward = value;
            if (value != null) Note($"escorting {value.Name}");
        }
    }

    /// <summary>The enemy currently judged the biggest threat to <see cref="Ward"/> (debug).</summary>
    public BattleUnit? Threat { get; private set; }

    public const float ThreatRange = 100f;
    private BattleUnit? _ward;

    public static AiRole RoleFor(ChassisClass c) => c switch
    {
        ChassisClass.Light => AiRole.Skirmisher,
        ChassisClass.Medium => AiRole.Flex,
        ChassisClass.Heavy => AiRole.Line,
        _ => AiRole.Anchor,
    };

    /// <summary>Damage from which a weapon counts as a heavy gun: precious shots, fired only at predictable targets.</summary>
    public const float HeavyShot = 30f;
    public AiAction Action { get; private set; } = AiAction.Search;

    /// <summary>Human-readable reason for the last action change.</summary>
    public string Why { get; private set; } = "";

    /// <summary>Utility of each action at the last think, commitment bonus included (index = (int)AiAction).</summary>
    public readonly float[] Scores = new float[ActionCount];
    public readonly Dictionary<BattleUnit, Contact> Contacts = new();
    public BattleUnit? Target { get; private set; }
    public Vector3 Destination { get; private set; }

    /// <summary>Leg heading chosen by the steering probes.</summary>
    public float DesiredHeading { get; private set; }
    /// <summary>Which way round this pilot is circling (+1 / -1): drawn by the debug overlay, counted by the diagnostics.</summary>
    public int Orbit => _orbit;

    /// <summary>This pilot's clock, seconds (what <see cref="Contact.LastSeen"/> is measured on).</summary>
    public float Now => _now;

    /// <summary>A light keeping its distance from a target that is watching it (drawn by the overlay).</summary>
    public bool Harassing { get; private set; }

    /// <summary>Where the torso is pointed: lead point plus shell drop plus pilot error.</summary>
    public Vector3 AimPoint { get; private set; }

    /// <summary>Index into <see cref="ArenaMap.Cover"/>, or -1.</summary>
    public int CoverIndex { get; private set; } = -1;

    /// <summary>Current aim error standard deviation, radians.</summary>
    public float Sigma { get; private set; }
    public bool TwistingAway { get; private set; }
    public bool HoldingFire { get; private set; }

    /// <summary>Decision log, newest first.</summary>
    public IReadOnlyList<string> Log => _log;

    private readonly DeterministicRng _rng;
    private readonly List<string> _log = new();
    private float _jinkPeriod = 1.8f, _settledAt, _holdFor = 10f;
    private bool _relocate, _settled;
    private float _now, _thinkTimer, _lastThink, _noLos, _orbitUntil, _errYaw, _errPitch, _dmgRecent, _coverUntil, _lastHurt, _nextJamShare;
    private int _orbit, _detourSide;
    private BattleUnit? _lastAttacker;
    private Vector3? _roam;
    private Vector3 _home;
    private bool _started;

    public AiPilot(Personality personality, uint seed)
    {
        Personality = personality;
        _rng = new DeterministicRng(seed);
        _thinkTimer = _rng.NextFloat() * ThinkInterval;
        _orbit = _rng.NextFloat() < 0.5f ? 1 : -1;
    }

    public static string Name(AiAction a) => a.ToString().ToUpperInvariant();

    /// <summary>Being shot: remember who did it (their position is revealed at the next think) and how much it hurt.</summary>
    /// <param name="rear">The hit came from behind: the pilot knows its bearing (the damage display) and turns on it.</param>
    public void NotifyHit(BattleUnit? attacker, float damage, bool rear = false)
    {
        _dmgRecent += damage;
        _danger += damage;
        _lastHurt = _now;
        if (attacker != null)
        {
            _hurtBy = attacker;
            _damageBy[attacker] = _damageBy.GetValueOrDefault(attacker) + damage;
            // Hit by something close that isn't the target: re-think now, not at the next 0.35 s tick (in lance games a
            // light's point-blank burst killed 4 of 13 heavies busy with a far target before they turned on it).
            // A green pilot takes a moment to realise it (Skill.Notice).
            if (attacker != Target && _me != null && MathUtil.PlanarDistance(attacker.Position, _me.Position) < 150f) _thinkTimer = MathF.Min(_thinkTimer, Skill.Notice);
        }
        if (Role == AiRole.Flex) _relocate = true; // spotted: shoot and move
        if (attacker == null) return;
        _lastAttacker = attacker;
        if (!rear) return;
        _rearAttacker = attacker;
        _rearHitAt = _now;
        _rearDamage = (_now - _rearHitAt < 4f ? _rearDamage : 0f) + damage;
        if (!Contacts.ContainsKey(attacker))
            Contacts[attacker] = new Contact { Position = attacker.Position, LastSeen = _now, FirstSeen = _now };
    }

    /// <summary>
    /// The teammate with guided missiles this light spots for (set by the coordinator). While that teammate has a
    /// salvo nearly ready and its target is in its range but nobody else sees it, the light takes an observation post
    /// on that target (cockpit in sight, torso hidden) and holds it; otherwise it skirmishes as usual.
    /// </summary>
    public BattleUnit? SpotFor
    {
        get => _spotFor;
        internal set
        {
            if (value == _spotFor) return;
            _spotFor = value;
            if (value != null) Note($"spotting for {value.Name}");
        }
    }

    /// <summary>On an observation post right now (debug).</summary>
    public bool Spotting { get; private set; }

    /// <summary>
    /// Lights and mediums with a guided salvo inbound: flat out, weaving hard, no hops. The missiles steer on a track
    /// refreshed once a second, so a mech that keeps changing direction makes them dive on where it would have
    /// been (a hop's ballistic arc is the easiest course of all to predict).
    /// </summary>
    public bool Evading { get; private set; }

    /// <summary>Under missile threat and closing on a teammate's point defense (debug).</summary>
    public BattleUnit? Umbrella { get; private set; }

    private BattleUnit? _spotFor;
    private Vector3? _post;
    private float _postUntil, _umbrellaUntil;

    /// <summary>The enemy this pilot is calling for support against (the coordinator sends the nearest help).</summary>
    public BattleUnit? HelpWanted { get; private set; }

    /// <summary>The teammate whose call for help this pilot is answering (see <see cref="Answer"/>).</summary>
    public BattleUnit? Answering { get; private set; }

    // _hurtBy: who hit us last, kept for support calls (Perceive consumes _lastAttacker every think).
    private BattleUnit? _rearAttacker, _pest, _hurtBy, _me;

    /// <summary>Damage each enemy has done to us lately (decays over ~5 s): whoever is hurting us now.</summary>
    private readonly Dictionary<BattleUnit, float> _damageBy = new();
    private float _rearHitAt = -99f, _rearDamage, _answerUntil, _danger, _calledAt;

    /// <summary>Answer a teammate's call: escort it and hunt the pest for 20 s.</summary>
    public void Answer(BattleUnit caller, BattleUnit pest, float now)
    {
        Answering = caller;
        Ward = caller;
        _pest = pest;
        _answerUntil = now + 20f;
        if (!Contacts.ContainsKey(pest)) Contacts[pest] = new Contact { Position = pest.Position, LastSeen = now, FirstSeen = now };
        Note($"answering {caller.Name}'s call: {pest.Name} on its back");
    }

    /// <summary>
    /// Every think: call for support when in great danger, against whoever is causing it. Danger is damage taken
    /// recently (decaying over ~5 s) against torso armour: 30 % of it is a call (20 % had pilots calling all the time). A heavy or assault also calls
    /// once a light has put 15+ damage into its back within 4 s (the annoying flanker it can't shake). The call stops
    /// after 8 s of calm. An answer lapses after 20 s or when either side is out.
    /// </summary>
    private void UpdateHelp(BattleUnit me, float dt)
    {
        _danger *= MathF.Exp(-dt / 5f);
        float danger = _danger / me.Chassis.TorsoHp;
        BattleUnit? pest = null;
        string why = "";
        if (Role is AiRole.Line or AiRole.Anchor && _rearAttacker is { IsOut: false } r && r.Chassis.Class == ChassisClass.Light
            && _now - _rearHitAt < 4f && _rearDamage >= 15f)
        {
            pest = r;
            why = $"{r.Name} on my back";
        }
        else if (danger > 0.3f && _hurtBy is { IsOut: false } a && a.Team != me.Team)
        {
            pest = a;
            why = $"{a.Name} hurting me ({100f * danger:0}% torso in seconds)";
        }
        if (pest != null)
        {
            if (HelpWanted != pest) Note($"calling for support: {why}");
            HelpWanted = pest;
            _calledAt = _now;
        }
        else if (HelpWanted != null && (HelpWanted.IsOut || _now - _calledAt > 8f)) HelpWanted = null;

        // Comms: while answering, the caller's sighting of the pest is ours too.
        if (Answering?.Ai is { } caller && _pest != null && caller.Contacts.TryGetValue(_pest, out var theirs) && theirs.Visible
            && Contacts.TryGetValue(_pest, out var ours) && !ours.Visible)
        {
            ours.Position = theirs.Position;
            ours.LastSeen = _now;
        }
        if (Answering != null && (_now > _answerUntil || Answering.IsOut || _pest is not { IsOut: false }))
        {
            Answering = null;
            _pest = null;
            if (me.Chassis.Class != ChassisClass.Medium) Ward = null;
        }
    }

    public void Tick(BattleSim battle, BattleUnit me, float h)
    {
        _now = battle.Time;
        _me = me;
        if (!_started)
        {
            _started = true;
            _home = me.Position;
            Role = RoleFor(me.Chassis.Class);
            _jinkPeriod = 1.2f + _rng.NextFloat() * 1.2f;
            Destination = me.Position;
            DesiredHeading = me.Sim.Locomotion.Body.Psi;
            _lastThink = _now;
        }
        _thinkTimer -= h;
        if (_thinkTimer <= 0f)
        {
            _thinkTimer = ThinkInterval;
            Think(battle, me);
        }
        RefreshPopTarget(battle, me);
        var input = Control(battle, me);
        FlyJump(battle, me, ref input, h);
        me.Input = input;
    }

    // ---------- think (every 0.35 s) ----------

    private void Think(BattleSim b, BattleUnit me)
    {
        var p = Personality;
        float dtThink = _now - _lastThink;
        _lastThink = _now;

        Perceive(b, me);
        FollowOrder(b, me);
        UpdateHelp(me, dtThink);
        SelectTarget(b, me);

        Contact? k = Target != null ? Contacts[Target] : null;
        bool vis = k?.Visible == true;
        _noLos = vis ? 0f : _noLos + dtThink;
        float hp = HealthFactor(me);
        float heat = me.Sim.Weapons.Heat;
        float dist = k != null ? MathUtil.PlanarDistance(me.Position, k.Position) : 999f;
        float age = k != null ? _now - k.LastSeen : 99f;

        UpdateAdvantage(b, me, hp);
        Scores[(int)AiAction.Engage] = k != null ? (vis ? 0.55f : 0.25f) * p.Aggression + 0.25f * hp - 0.6f * MathF.Max(0f, heat - 0.55f)
                                                   + (Pressing ? 0.35f : 0f) : 0f;
        Scores[(int)AiAction.Cool] = heat > 0.5f ? (heat - 0.5f) * 2.4f + (_dmgRecent > 12f ? 0.15f : 0f) : 0f;
        Scores[(int)AiAction.Flank] = k != null && !vis && age < 4f
            ? MathF.Max(0.1f, 0.3f + 0.07f * MathF.Min(_noLos, 6f) - 0.06f * MathF.Max(0f, _noLos - 9f)) : 0f;
        // Not in the prototype: the urge to retreat fades after 10 s without damage, otherwise two hurt pilots
        // hide from each other forever.
        float nerve = MathF.Exp(-MathF.Max(0f, _now - _lastHurt - 10f) / 12f);
        Scores[(int)AiAction.Retreat] = hp < Skill.RetreatAt && !Pressing ? ((Skill.RetreatAt - hp) * 2.6f + 0.15f + (vis && dist < p.Range * 0.8f ? 0.15f : 0f)) * nerve : 0f;
        Scores[(int)AiAction.Search] = k == null ? 0.6f : age >= 4f ? 0.55f : 0f;
        Scores[(int)Action] += 0.12f; // commitment bonus: prevents flip-flopping

        var act = AiAction.Search;
        float top = -1f;
        for (int i = 0; i < ActionCount; i++)
            if (Scores[i] > top) { top = Scores[i]; act = (AiAction)i; }
        if (k == null && act is AiAction.Engage or AiAction.Flank) act = AiAction.Search;

        if (act != Action)
        {
            string why = act switch
            {
                AiAction.Engage => vis ? $"target visible at {dist:0} m" : "closing on last known position",
                AiAction.Cool => $"heat {heat * 100f:0}%",
                AiAction.Flank => $"no line of sight for {_noLos:0.0} s",
                AiAction.Retreat => $"structural integrity {hp * 100f:0}%",
                _ => k != null ? $"contact lost {age:0} s ago" : "no contacts",
            };
            Note($"{Name(Action)} → {Name(act)}: {why}");
            Why = why;
            Action = act;
            CoverIndex = -1;
        }

        // Skirmishers don't reverse on a timer: coming about costs a light its speed (measured: 19 reversals a minute,
        // below half speed 49 % of a fight, 74 % of its damage taken there). Their circle turns only when the way
        // round pays for it (SkirmishDestination).
        if (_now > _orbitUntil && Role != AiRole.Skirmisher)
        {
            _orbit = -_orbit;
            _orbitUntil = _now + 6f + _rng.NextFloat() * 6f;
        }

        // Mediums don't camp: after 8-12 s on one spot they relocate (as they do when hit).
        bool atSpot = MathUtil.PlanarDistance(me.Position, Destination) < 8f;
        if (atSpot && !_settled) { _settled = true; _settledAt = _now; _holdFor = 8f + _rng.NextFloat() * 4f; }
        else if (!atSpot) _settled = false;
        if (Role == AiRole.Flex && _settled && _now - _settledAt > _holdFor) _relocate = true;

        Destination = OrderedDestination(b, me, k) ?? PlanFree(b, me, k);
        DesiredHeading = Steer(b, me, Destination);
        bool evading = Role is AiRole.Skirmisher or AiRole.Flex && b.IncomingGuided(me) > 0;
        if (evading && !Evading) Note($"evading {b.IncomingGuided(me)} missiles");
        Evading = evading;
        PlanJump(b, me, k, dist, age);

        // Aim error grows with own speed, heat and how fast the target crosses the line of sight (≈ 0.12 s of tracking
        // lag): a light running across your nose at close range is genuinely hard to hit.
        Sigma = 0.006f + 0.014f * MathF.Abs(me.Sim.Locomotion.Body.V) / me.Chassis.VMax
                       + 0.03f * MathF.Max(0f, heat - 0.45f) + 0.12f * (k != null ? Crossing(me, k) : 0f);
        Sigma *= Personality.AimError * Skill.AimError * (1f + 1.5f * (1f - me.Sim.SensorQuality)); // damaged sensors blur the aim
        if (Target != null && b.Marked(me.Team, Target)) Sigma *= MarkedAimFactor; // the designator's ranging helps
        _errYaw = _rng.NextGaussian() * Sigma;
        _errPitch = _rng.NextGaussian() * Sigma * 0.6f;
        _dmgRecent *= 0.6f;
    }

    /// <summary>
    /// Line of sight from the cockpit to the enemy torso (600 m), radar inside 260 m (both scaled by the enemy's
    /// signature: lights are seen last), and being shot.
    /// </summary>
    private void Perceive(BattleSim b, BattleUnit me)
    {
        Vector3 eye = me.Volume(MechSection.Cockpit).Center;
        foreach (var e in b.Units)
        {
            if (e.Team == me.Team) continue;
            if (e.IsOut)
            {
                if (Contacts.Remove(e) && e == Target) Target = null;
                continue;
            }
            float d = MathUtil.PlanarDistance(me.Position, e.Position);
            float seenHeight = 0f, signature = b.SignatureOf(e, me.Team);
            bool vis = d < SensorRange * me.Sim.SensorQuality * signature && Sees(b.Map, eye, e, out seenHeight);
            Contacts.TryGetValue(e, out var k);
            if (vis)
            {
                if (k == null)
                {
                    k = new Contact { Position = e.Position, LastSeen = _now, FirstSeen = _now };
                    Contacts[e] = k;
                    Note($"contact: {e.Name} at {d:0} m");
                }
                else
                {
                    float dt = MathF.Max(0.05f, _now - k.LastSeen);
                    k.Velocity = Vector3.Lerp(k.Velocity, (e.Position - k.Position) / dt, 0.5f);
                    k.Position = e.Position;
                    k.LastSeen = _now;
                    if (!k.Visible) k.FirstSeen = _now;
                }
                k.Visible = true;
                Observe(k, e);
                k.AimHeight = seenHeight;
            }
            // Radar, at half range in or against a jammer's bubble; and a working jammer gives itself away.
            else if (d < RadarRange * signature * (b.Jammed(me.Team, e) || b.Jammed(me.Team, me) ? BattleSim.JamRadarFactor : 1f)
                     || e.Chassis.Ecm && !e.Sim.Shutdown && d < BattleSim.JammerRevealRadius)
            {
                if (k == null)
                {
                    k = new Contact { Position = e.Position, LastSeen = _now, FirstSeen = _now };
                    Contacts[e] = k;
                    Note($"radar contact: {e.Name} at {d:0} m");
                }
                else
                {
                    k.Position = e.Position;
                    k.LastSeen = _now;
                }
                k.Visible = false;
                Observe(k, e);
            }
            else if (k != null) k.Visible = false;
        }

        if (_lastAttacker is { IsOut: false } at && at.Team != me.Team && !(Contacts.TryGetValue(at, out var ka) && ka.Visible))
        {
            if (ka == null)
            {
                ka = new Contact { FirstSeen = _now };
                Contacts[at] = ka;
                Observe(ka, at);
                Note($"taking fire from {at.Name}");
            }
            ka.Position = at.Position;
            ka.LastSeen = _now;
        }
        _lastAttacker = null;

        // Lance radar: what a teammate sees, this pilot knows about (position, not sight: firing still needs its own
        // eyes; a missile lock can use the teammate's).
        // Jammed (this pilot or the lancemate), the link only gets through every JamShareInterval: stale, not cut.
        bool meJammed = b.Jammed(me.Team, me), jamTick = _now >= _nextJamShare;
        if (jamTick) _nextJamShare = _now + BattleSim.JamShareInterval;
        foreach (var mate in b.Units)
        {
            if (!b.TacticsOf(me.Team).HasFlag(TeamTactics.Radar)) break;
            if (mate == me || mate.Team != me.Team || mate.IsOut || mate.Ai == null) continue;
            if ((meJammed || b.Jammed(me.Team, mate)) && !jamTick) continue;
            foreach (var (e, theirs) in mate.Ai.Contacts)
            {
                if (e.IsOut || !theirs.Visible || theirs.Shared) continue;
                if (Contacts.TryGetValue(e, out var mine) && mine.Visible) continue;
                if (mine == null)
                {
                    mine = new Contact { Position = e.Position, LastSeen = _now, FirstSeen = _now };
                    Contacts[e] = mine;
                    Observe(mine, e);
                }
                mine.Position = theirs.Position;
                mine.Velocity = theirs.Velocity;
                mine.LastSeen = _now;
                mine.Shared = true;
            }
        }
        foreach (var k in Contacts.Values) if (k.Visible) k.Shared = false;

        // Marks: a target our designator marked is known to the whole lance, wherever it goes while the mark holds...
        foreach (var e in b.Units)
        {
            if (e.Team == me.Team || !b.Marked(me.Team, e) || (Contacts.TryGetValue(e, out var k) && k.Visible)) continue;
            if (k == null)
            {
                k = new Contact { FirstSeen = _now };
                Contacts[e] = k;
                Observe(k, e);
            }
            k.Position = e.Position;
            k.LastSeen = _now;
            k.Shared = true;
        }
        // ...and a marked pilot gets a warning with the designator's bearing (its own threat to deal with).
        if (me.MarkedBy is { IsOut: false } marker && b.Marked(marker.Team, me) && !(Contacts.TryGetValue(marker, out var km) && km.Visible))
        {
            if (km == null)
            {
                km = new Contact { FirstSeen = _now };
                Contacts[marker] = km;
                Observe(km, marker);
                Note($"marked by {marker.Name}");
            }
            km.Position = marker.Position;
            km.LastSeen = _now;
        }
    }

    /// <summary>
    /// Line of sight to the parts a pilot would recognise: torso centre, top of the torso, cockpit. A mech hull-down
    /// behind a crest is still seen (and shot at) by whatever shows; <paramref name="aimHeight"/> is the lowest
    /// visible part's height above the ground.
    /// </summary>
    private static bool Sees(ArenaMap map, Vector3 eye, BattleUnit e, out float aimHeight)
    {
        var torso = e.Volume(MechSection.Torso);
        float ground = e.Position.Y;
        aimHeight = torso.Center.Y - ground;
        if (map.LineClear(eye, torso.Center)) return true;
        Vector3 top = torso.Center + Vector3.UnitY * (0.7f * torso.Radius);
        aimHeight = top.Y - ground;
        if (map.LineClear(eye, top)) return true;
        Vector3 cockpit = e.Volume(MechSection.Cockpit).Center;
        aimHeight = cockpit.Y - ground;
        return map.LineClear(eye, cockpit);
    }

    private static void Observe(Contact k, BattleUnit e)
    {
        float ground = e.Position.Y;
        k.AimHeight = e.Volume(MechSection.Torso).Center.Y - ground;
        k.EyeHeight = e.Volume(MechSection.Cockpit).Center.Y - ground;
        k.Radius = e.Volume(MechSection.Torso).Radius;
        k.Facing = MathUtil.Heading(e.Sim.TorsoFacing);
        k.Hull = e.Sim.Locomotion.Body.Psi;
    }

    private void SelectTarget(BattleSim b, BattleUnit me)
    {
        b.TeamFocus.TryGetValue(me.Team, out var focus);
        BattleUnit? best = null;
        float bestScore = float.NegativeInfinity, held = float.NegativeInfinity, shotScore = float.NegativeInfinity;
        BattleUnit? threat = null, shot = null;
        float worst = 0.35f;
        bool pursued = Pursued(me);
        float reach = 0f;
        foreach (var m in me.Sim.Weapons.Mounts) if (!m.Offline) reach = MathF.Max(reach, m.Spec.EffectiveRange);
        // ECM shows: our own sensors jammed, or our target unlockable and unscannable without a mark.
        bool jammedMe = b.Jammed(me.Team, me), jammedTarget = Target is { IsOut: false } tj && b.Jammed(me.Team, tj) && !b.Marked(me.Team, tj);
        foreach (var key in new List<BattleUnit>(_damageBy.Keys))
            if ((_damageBy[key] *= MathF.Exp(-ThinkInterval / 5f)) < 0.5f || key.IsOut) _damageBy.Remove(key);
        foreach (var (e, k) in Contacts)
        {
            float age = _now - k.LastSeen;
            if (age > ContactMemory) continue;
            float danger = e == _pest ? 1f : ThreatToWard(e, k);
            if (danger > worst) { worst = danger; threat = e; }
            float d = MathUtil.PlanarDistance(me.Position, k.Position);
            // The kill on offer (its damage, the team focus) counts in full only for a target in sight and in reach:
            // an assault pressed a 1 % enemy out of sight 288 m off while a light took it apart from 139 m.
            float opportunity = k.Visible && (reach <= 0f || d <= reach) ? 1f : 0.3f;
            float s = (k.Visible ? 0.6f : 0f) - d / 500f + (focus == e ? 0.5f * opportunity : 0f)
                      + (1f - KnownHealth(b, me, e)) * 0.4f * opportunity - age * 0.03f + (e == Target ? 0.15f : 0f)
                      + 1.2f * danger
                      // Whatever is at my back, or just shot me there, comes first.
                      + (d < 200f ? 0.6f * HitFacing.RearWeight(me.Sim.TorsoFacing, me.Position - k.Position) : 0f)
                      + (e == _rearAttacker && _now - _rearHitAt < 6f ? Skill.Awareness : 0f)
                      // Whoever is hurting us now, from any side (8 damage in the last few seconds is worth +0.6).
                      + Skill.Awareness * MathF.Min(1.2f, 0.075f * _damageBy.GetValueOrDefault(e))
                      // Anything within 150 m is a threat by being there (up to +0.8 point blank): the kill on offer far
                      // away waits. Hit by a light at 100-250 m, heavies took 1.7-2.4 s to turn on it and 5 of 23 died.
                      + (d < 150f ? 0.8f * (1f - d / 150f) : 0f)
                      // Something out of reach of every gun we have can wait (and we can take cover from it).
                      - (reach > 0f && d > reach ? 0.6f : 0f)
                      + SkirmisherPreference(b, me, e, k, d, pursued)
                      // A target our designator has marked is the lance's call: easier to lock, see and hit.
                      + (b.Marked(me.Team, e) ? 0.3f : 0f)
                      // Kill the jammer: an enemy ECM blinding us, or shielding what we're after, goes up the list.
                      + (e.Chassis.Ecm && k.Visible && (jammedMe || jammedTarget) ? 0.6f : 0f)
                      // Machine guns shred exposed internals: a mech with a stripped section is the better target for them.
                      + (HasWeapon(me, w => w.VsStructure > 1.2f) && b.Scan(me.Team, e) is { AnyExposed: true } ? 0.4f : 0f)
                      // A spotter looks at what its heavy is shooting at, unless something closer is on it.
                      + (_spotFor?.Ai?.Target == e && !pursued ? 0.7f : 0f);
            if (s > bestScore) { bestScore = s; best = e; }
            if (e == Target) held = s;
            if (k.Visible && (reach <= 0f || d <= reach) && s > shotScore) { shotScore = s; shot = e; }
        }
        // Focus: the target in hand is kept unless another is clearly the better one. The reasons that should pull a
        // pilot off its target at once (shots landing, something at its back, a kill on offer, the lance's call, the
        // ward in danger) are worth more than the margin; drifting distances and angles are not. (Before: a light
        // went medium, light, heavy, assault and back within ten seconds and never finished a flank.)
        // Not held: a target it can no longer see or reach while another is there to shoot, and the lance's call
        // (focus fire is what wins a lance fight).
        if (best != Target && best != focus && Target is { IsOut: false } t && held > float.NegativeInfinity && bestScore < held + TargetMargin
            && Contacts.TryGetValue(t, out var tk) && _now - tk.LastSeen < SightGrace && (reach <= 0f || MathUtil.PlanarDistance(me.Position, tk.Position) <= reach)) best = Target;
        // Ordered onto a target: that one, while anything is known of it.
        bool ordered = Order.Kind == OrderKind.Attack && Order.Target is { IsOut: false } wanted && Contacts.TryGetValue(wanted, out var wk) && _now - wk.LastSeen <= ContactMemory;
        if (ordered) best = Order.Target;
        // The guns don't wait for a primary target that is behind a block: they take what is in sight and in reach.
        FireTarget = TargetMargin > 0f && best != null && shot != best && Contacts.TryGetValue(best, out var bk)
                     && (!bk.Visible || reach > 0f && MathUtil.PlanarDistance(me.Position, bk.Position) > reach) ? shot : null;
        if (threat != Threat && threat != null) Note($"{threat.Name} threatens {Ward?.Name}");
        Threat = threat;
        if (best == Target) return;
        string reason = ordered ? "ordered" : Target == null ? "first target" : Target.IsOut ? "target down" : best == null ? "nothing known"
            : !Contacts.TryGetValue(Target, out var was) || _now - was.LastSeen > ContactMemory ? "target forgotten"
            : _now - was.LastSeen >= SightGrace ? "target out of sight" : reach > 0f && MathUtil.PlanarDistance(me.Position, was.Position) > reach ? "target out of reach"
            : best == focus ? "lance's call" : "clearly better";
        SwitchReasons[reason] = SwitchReasons.GetValueOrDefault(reason) + 1;
        Target = best;
        TargetSwitches++;
        if (best != null) Note($"target → {best.Name}{(focus == best ? " (team focus)" : "")}");
    }

    /// <summary>
    /// Missile awareness: locked on (the warning) or a guided volley inbound, and a teammate with point defense within
    /// 350 m: get within ~50 m of it, on its side away from the threat, for 6 s (top-attack rounds beat cover; turrets
    /// cover nearby teammates). With no umbrella around, a pilot standing still under a lock moves (new position).
    /// </summary>
    private Vector3? UnderUmbrella(BattleSim b, BattleUnit me)
    {
        // Not lights: their speed (and jinking) is their defence; huddling under a turret kept flamethrower lights out
        // of flame range ~1/4 of the time.
        bool threatened = Role != AiRole.Skirmisher && b.TacticsOf(me.Team).HasFlag(TeamTactics.Umbrella) && (b.LockedOn(me) || b.IncomingGuided(me) > 0);
        if (threatened && Umbrella == null)
        {
            BattleUnit? best = null;
            float bestD = 350f;
            foreach (var u in b.Units)
            {
                if (u == me || u.Team != me.Team || u.IsOut || u.Chassis.PointDefense <= 0) continue;
                float d = MathUtil.PlanarDistance(u.Position, me.Position);
                if (d < bestD) { bestD = d; best = u; }
            }
            if (best != null)
            {
                Umbrella = best;
                _umbrellaUntil = _now + 6f;
                Note($"missile lock: closing on {best.Name}'s point defense");
            }
            else if (MathF.Abs(me.Sim.Locomotion.Body.V) < 2f && Role != AiRole.Skirmisher) _relocate = true;
        }
        if (Umbrella is not { IsOut: false } shelter || _now > _umbrellaUntil && !threatened)
        {
            Umbrella = null;
            return null;
        }
        Vector3 threat = Target?.Position ?? me.Position;
        Vector3 away = shelter.Position - threat;
        away.Y = 0f;
        away = away.LengthSquared() > 1f ? Vector3.Normalize(away) : Vector3.UnitZ;
        return b.Map.ClampDestination(shelter.Position + away * 40f + MathUtil.Right(MathUtil.Heading(away)) * (_orbit * 20f));
    }

    /// <summary>
    /// A spotter's observation post on <paramref name="k"/>, or null when there is no spotting to do: its heavy must
    /// be up, nearly ready to fire (rack under 3 s), engaging this target within its guided range, and nobody else
    /// must already see the target. The post: 300-460 m from the target round the current bearing, scored for the
    /// cockpit seeing its torso while our own torso stays hidden from its cockpit, then distance to travel; held
    /// ~5 s at a time. Once the light's mark on the target is fresh (over 3 s left) it doesn't hold the post: the
    /// heavy locks through the mark, and the light moves on instead of standing there to be found.
    /// </summary>
    private Vector3? SpotPost(BattleSim b, BattleUnit me, Contact k)
    {
        if (_spotFor is not { IsOut: false } heavy || heavy.Ai?.Target != Target || Target == null) return null;
        WeaponSpec? guided = null;
        float ready = 99f;
        foreach (var m in heavy.Sim.Weapons.Mounts)
            if (m.Spec.Guided && !m.Offline) { guided = m.Spec; ready = m.Cooldown; }
        if (guided == null || ready > 3f) return null;
        float range = MathUtil.PlanarDistance(heavy.Position, k.Position);
        if (range < guided.MinRange + 20f || range > guided.EffectiveRange) return null;
        bool othersSee = false;
        foreach (var u in b.Units)
            if (u != me && u.Team == me.Team && !u.IsOut && u.Ai != null && u.Ai.Contacts.TryGetValue(Target, out var c) && c.Visible && !c.Shared) othersSee = true;
        if (othersSee) return null;
        if (Target.MarkedBy == me && b.Marked(me.Team, Target) && Target.MarkedUntil - b.Time > 3f) return null;

        if (_post is { } held && _now < _postUntil) return held;
        var map = b.Map;
        float eye = me.Volume(MechSection.Cockpit).Center.Y - me.Position.Y, torso = me.Volume(MechSection.Torso).Center.Y - me.Position.Y;
        Vector3 targetTorso = k.Position + Vector3.UnitY * k.AimHeight, targetEye = k.Position + Vector3.UnitY * k.EyeHeight;
        float bearing = MathUtil.Heading(me.Position - k.Position);
        Vector3 best = me.Position;
        float bestScore = float.NegativeInfinity;
        foreach (float r in new[] { 300f, 380f, 460f })
        foreach (float off in new[] { 0f, 0.3f, -0.3f, 0.6f, -0.6f })
        {
            Vector3 c = map.ClampDestination(k.Position + MathUtil.Forward(bearing + off) * r);
            bool sees = map.LineClear(c + Vector3.UnitY * eye, targetTorso);
            bool hidden = !map.LineClear(targetEye, c + Vector3.UnitY * torso);
            float score = (sees ? 1f : -1f) + (sees && hidden ? 0.6f : 0f) - MathUtil.PlanarDistance(c, me.Position) / 300f;
            if (score > bestScore) { bestScore = score; best = c; }
        }
        if (bestScore < 0f) return null;
        if (_post == null || MathUtil.PlanarDistance(best, _post.Value) > 20f) Note($"observation post on {Target.Name} for {heavy.Name}");
        _post = best;
        _postUntil = _now + 5f;
        return best;
    }

    private static bool HasWeapon(BattleUnit me, Func<WeaponSpec, bool> what)
    {
        foreach (var m in me.Sim.Weapons.Mounts) if (!m.Offline && what(m.Spec)) return true;
        return false;
    }

    /// <summary>
    /// An enemy's health as the lance knows it: from a sensor lock's scan (shared across the team, fresh within 10 s),
    /// otherwise assumed healthy. The AI never reads an enemy's true damage.
    /// </summary>
    private static float KnownHealth(BattleSim b, BattleUnit me, BattleUnit e) => b.Scan(me.Team, e)?.Health ?? 1f;

    /// <summary>Preferred fighting range: the personality's, closed to 60 % while pressing an advantage.</summary>
    private float Range => Personality.Range * (Pressing ? 0.6f : 1f);

    /// <summary>
    /// Clearly winning the exchange: healthy, the target badly hurt (its damage shows), and not outnumbered. Then the
    /// pilot presses: engages harder, closes to 60 % of its range, chases a target backing off, never retreats.
    /// </summary>
    public bool Pressing { get; private set; }

    /// <summary>The estimate behind <see cref="Pressing"/>: own health minus the target's, plus 0.3 per fighter the sides differ by.</summary>
    public float Advantage { get; private set; }

    private void UpdateAdvantage(BattleSim b, BattleUnit me, float hp)
    {
        if (Target is not { IsOut: false } t || !Contacts.TryGetValue(t, out var k) || _now - k.LastSeen > 6f)
        {
            Advantage = 0f;
            if (Pressing) Note("no longer pressing");
            Pressing = false;
            return;
        }
        // Fighters on each side: the pilot knows the opposing lance from the briefing and sees wrecks go down. (Counting
        // only current contacts made nearly everyone feel ahead early on: pressing 36 % of the time.)
        int allies = 0, enemies = 0;
        foreach (var u in b.Units)
            if (!u.IsOut) { if (u.Team == me.Team) allies++; else enemies++; }
        Advantage = hp - KnownHealth(b, me, t) + 0.3f * (allies - enemies);
        // Hysteresis: start well ahead (0.5) with the target under 60 % and ourselves over 60 %, stop below 0.25, and
        // never while someone else is hurting us.
        float theirs = KnownHealth(b, me, t);
        bool hurtByOther = false;
        foreach (var (e, dmg) in _damageBy) if (e != t && dmg > 5f) hurtByOther = true;
        bool press = !hurtByOther && (Pressing ? Advantage > 0.25f : Advantage > 0.5f && theirs < 0.6f && hp > 0.6f);
        if (press && !Pressing) Note($"pressing the advantage on {t.Name} (me {100f * hp:0}%, it {100f * theirs:0}%)");
        else if (!press && Pressing) Note("no longer pressing");
        Pressing = press;
    }

    /// <summary>
    /// A fighting withdrawal instead of parking in a cover point: every ~6 s (or on arrival) pick a spot 60-140 m away
    /// that gains distance from the threats, is hidden from them if possible, sits at a new angle to them and near
    /// friends, with a clear path to it, then go. The pilot keeps firing when it can and comes back when its nerve
    /// recovers. Before, a retreating pilot sat in its cover point for ~20 s doing nothing.
    /// </summary>
    private Vector3 RetreatDestination(BattleSim b, BattleUnit me, Contact? k)
    {
        if (_retreatSpot is { } spot && MathUtil.PlanarDistance(me.Position, spot) > 12f && _now < _retreatUntil) return spot;
        var map = b.Map;
        Vector3 threat = k?.Position ?? me.Position + MathUtil.Forward(me.Sim.Locomotion.Body.Psi) * 100f;
        float away = MathUtil.Heading(me.Position - threat), dNow = MathUtil.PlanarDistance(me.Position, threat);
        float s = me.Chassis.Scale, hide = 0.85f * (me.Volume(MechSection.Torso).Center.Y - me.Position.Y);
        Vector3 best = map.ClampDestination(me.Position + MathUtil.Forward(away) * 80f);
        float bestScore = float.NegativeInfinity;
        foreach (float r in new[] { 60f, 100f, 140f })
        foreach (float off in new[] { 0f, 0.5f, -0.5f, 1f, -1f, 1.5f, -1.5f })
        {
            Vector3 c = map.ClampDestination(me.Position + MathUtil.Forward(away + off) * r);
            float score = (MathUtil.PlanarDistance(c, threat) - dNow) / 150f * 0.8f - r / 400f;
            int seen = 0, threats = 0;
            foreach (var (e, ce) in Contacts)
            {
                if (e.IsOut || _now - ce.LastSeen > 6f) continue;
                threats++;
                if (map.LineClear(ce.Position + Vector3.UnitY * ce.EyeHeight, c + Vector3.UnitY * hide)) seen++;
            }
            score += threats > 0 ? 1f - (float)seen / threats : 0.5f;
            score += 0.2f * MathF.Abs(MathUtil.WrapAngle(MathUtil.Heading(c - threat) - away));
            foreach (var a in b.Units)
                if (a != me && a.Team == me.Team && !a.IsOut && MathUtil.PlanarDistance(a.Position, c) < 90f) { score += 0.25f; break; }
            if (!map.PathClear(me.Position, MathUtil.Heading(c - me.Position), 2.4f * s, MathUtil.PlanarDistance(me.Position, c))) score -= 0.6f;
            if (score > bestScore) { bestScore = score; best = c; }
        }
        _retreatSpot = best;
        _retreatUntil = _now + 6f;
        Note($"falling back {MathUtil.PlanarDistance(me.Position, best):0} m");
        return best;
    }

    private Vector3? _retreatSpot;
    private float _retreatUntil;

    /// <summary>
    /// Lights hunt the big ones (heavies and assaults, whose backs they can get at), unless an enemy light or medium
    /// is within 160 m of them: then that pursuer is the problem to deal with first. (At 110 m, plus a flat bonus for
    /// big targets, a light kept chasing an assault across the map with an enemy light harassing it from 150 m.)
    /// </summary>
    /// A light's guns only count against a back: among those, it goes for the enemy whose back it can get at (how far
    /// round it already is) and that is looking at someone else, not the one whose torso is trained on it.
    private float SkirmisherPreference(BattleSim b, BattleUnit me, BattleUnit e, Contact k, float d, bool pursued)
    {
        if (Role != AiRole.Skirmisher) return 0f;
        bool big = e.Chassis.Class is ChassisClass.Heavy or ChassisClass.Assault;
        if (pursued) return !big && d < 160f ? 0.8f : 0f;
        if (!Doctrine.HasFlag(LightDoctrine.Targeting)) return big ? 0.5f : 0f;
        float toRear = MathUtil.WrapAngle(RearOf(e, k) - MathUtil.Heading(me.Position - k.Position));
        // ...and one the lance is already on: that one has somebody else to look at.
        bool engaged = false;
        foreach (var a in b.Units)
            if (a.Team == me.Team && a != me && !a.IsOut && MathUtil.PlanarDistance(a.Position, k.Position) < 260f) { engaged = true; break; }
        return (big ? 0.35f : 0f) + 0.25f * (1f + MathF.Cos(toRear)) - (Attends(k, me) ? 0.3f : 0f) + (engaged ? 0.5f : 0f);
    }

    /// <summary>
    /// A heavy or an assault cannot twist far enough to cover the back of its legs (83° and 66°; the pilot knows the
    /// model): behind the legs a light is out of reach of its guns and on its rear or side armour until the legs
    /// come round, and those it can outrun. A torso's back it cannot hold: measured, 4 visits a game of 1.7 s each,
    /// most ended inside a second by the torso swinging.
    /// </summary>
    private bool BehindTheLegs(BattleUnit? e) => e != null && Doctrine.HasFlag(LightDoctrine.LegRear) && e.Chassis.TwistMax < 1.6f;

    /// <summary>The bearing a flanker works round to: behind the legs of what cannot twist that far, else behind the torso.</summary>
    private float RearOf(BattleUnit? e, Contact k) => BehindTheLegs(e) ? k.Hull + MathF.PI : k.RearBearing;

    /// <summary>The tightest circle a mech holds flat out (1.25x its turning radius).</summary>
    private static float TightCircle(BattleUnit me) => 1.25f * me.Chassis.VMax / (me.Chassis.OmegaMax * (1f - me.Chassis.TurnSpeedPenalty));

    /// <summary>Its torso is trained on me (within 0.45 rad, as last seen): what a pilot sees of an enemy's attention.</summary>
    private bool Attends(Contact k, BattleUnit me) =>
        // Out of sight a moment ago it was still looking where it looked: a light that lost its line of sight took
        // the heavy facing it for unaware and ran in head-on from 200 m to 34 m.
        (k.Visible || Doctrine.HasFlag(LightDoctrine.RoundFirst) && _now - k.LastSeen < SightGrace) && MathF.Abs(MathUtil.WrapAngle(MathUtil.Heading(me.Position - k.Position) - k.Facing)) < 0.45f;

    /// <summary>How far out a light keeps from a target that is watching it, metres: outside most guns' best range, crossing at speed.</summary>
    public const float Standoff = 200f;

    private bool Pursued(BattleUnit me)
    {
        if (Role != AiRole.Skirmisher) return false;
        foreach (var (e, k) in Contacts)
            if (!e.IsOut && _now - k.LastSeen < 3f && e.Chassis.Class is ChassisClass.Light or ChassisClass.Medium
                && MathUtil.PlanarDistance(me.Position, k.Position) < 160f) return true;
        return false;
    }

    /// <summary>
    /// How much an enemy endangers this escort's ward, 0..~1: being near it, more so in its rear arc (where its thin
    /// armour is), more so for a light (the flanker an escort exists to stop).
    /// </summary>
    private float ThreatToWard(BattleUnit e, Contact k)
    {
        if (_ward is not { IsOut: false } w) return 0f;
        float d = MathUtil.PlanarDistance(k.Position, w.Position);
        if (d > ThreatRange) return 0f;
        float rear = HitFacing.RearWeight(w.Sim.TorsoFacing, w.Position - k.Position);
        // Only a real threat diverts the escort from the team's focus fire: close in, or at the ward's back.
        return (1f - d / ThreatRange) * 0.5f + 0.5f * rear + (e.Chassis.Class == ChassisClass.Light ? 0.15f : 0f);
    }

    private Vector3 PlanFree(BattleSim b, BattleUnit me, Contact? k)
    {
        // On call: an escort fights freely (sweeping forward, focus-firing) until something threatens its ward, then
        // breaks off to intercept. A permanent leash cost more than it saved once the guns were stabilised: the ward
        // can defend itself, and a medium tied to it found and killed fewer lights (24-light runs: 7 vs 2).
        if (UnderUmbrella(b, me) is { } shelter) return shelter;
        if (_ward is { IsOut: false } ward && Threat is { IsOut: false } && Action is AiAction.Engage or AiAction.Search or AiAction.Flank)
            return EscortDestination(b.Map, me, ward);
        Spotting = Harassing = false;
        Plan = LightPlan.None;
        if (Action is AiAction.Engage or AiAction.Flank or AiAction.Search && k != null && SpotPost(b, me, k) is { } post)
        {
            Spotting = true;
            return post;
        }
        var map = b.Map;
        float range = Range;
        switch (Action)
        {
            // A light never parks while an enemy is known: fighting, cooling off or pulling back, it stays on the move.
            case AiAction.Engage or AiAction.Flank or AiAction.Cool or AiAction.Retreat when k != null && Role == AiRole.Skirmisher
                && (Action is AiAction.Engage or AiAction.Flank || Doctrine.HasFlag(LightDoctrine.NoParking)):
                return SkirmishDestination(b, me, k);
            case AiAction.Engage when k != null:
            {
                // Orbit point at preferred range, ±0.35 rad around the target.
                float a = MathUtil.Heading(me.Position - k.Position) + _orbit * 0.35f;
                var orbit = map.ClampDestination(k.Position + MathUtil.Forward(a) * range);
                return map.Terrain != null ? FiringPosition(map, me, k, a) : orbit;
            }
            case AiAction.Retreat:
                return RetreatDestination(b, me, k);
            case AiAction.Cool:
            {
                if (CoverIndex < 0 || _now > _coverUntil || k != null && !Hidden(me, map.Cover[CoverIndex].Position, k, map))
                {
                    CoverIndex = PickCover(b, me, k, Action == AiAction.Retreat);
                    _coverUntil = _now + 3f;
                }
                if (CoverIndex >= 0) return map.Cover[CoverIndex].Position;
                return map.ClampDestination(k != null ? me.Position - (k.Position - me.Position) : me.Position);
            }
            case AiAction.Flank when k != null:
            {
                float baseAngle = MathUtil.Heading(me.Position - k.Position);
                Vector3 best = me.Position;
                float bestScore = float.NegativeInfinity;
                float eyeHeight = me.Volume(MechSection.Cockpit).Center.Y - me.Position.Y;
                foreach (int side in new[] { 1, -1 })
                {
                    Vector3 pt = map.ClampDestination(k.Position + MathUtil.Forward(baseAngle + side * 1.4f) * (range * 0.85f));
                    bool clear = map.LineClear(pt + Vector3.UnitY * eyeHeight, k.Position + Vector3.UnitY * k.AimHeight);
                    // Prefer the side that gets nearer the target's back.
                    float rear = MathF.Cos(MathUtil.WrapAngle(baseAngle + side * 1.4f - k.RearBearing));
                    float s = (clear ? 1f : 0f) - MathUtil.PlanarDistance(me.Position, pt) / 240f + (side == _orbit ? 0.1f : 0f) + 0.3f * rear;
                    if (s > bestScore) { bestScore = s; best = pt; }
                }
                return best;
            }
            default:
            {
                if (k != null) return map.ClampDestination(k.Position);
                if (_roam is not { } roam || MathUtil.PlanarDistance(me.Position, roam) < 20f)
                {
                    // Sweep toward the enemy half (away from where this mech started).
                    float enemySide = _home.Z > 0f ? -1f : 1f, r = map.Radius > 0f ? map.Radius : 100f;
                    roam = map.ClampDestination(new Vector3(_rng.Range(-0.63f, 0.63f) * r, 0f, enemySide * _rng.Range(-0.1f, 0.63f) * r));
                    _roam = roam;
                    Note($"sweeping toward ({roam.X:0}, {roam.Z:0})");
                }
                return roam;
            }
        }
    }

    /// <summary>The parts of the light's plan, switchable to measure what each is worth (lance against lance).</summary>
    [Flags]
    public enum LightDoctrine { None = 0, Loiter = 1, BreakOff = 2, Standoff = 4, Targeting = 8, NoParking = 16, LegRear = 32, RoundFirst = 64, All = 127 }

    public LightDoctrine Doctrine = LightDoctrine.All;

    /// <summary>How much better another target must score before a pilot leaves the one it has (0: re-pick freely).</summary>
    public float TargetMargin = 0.75f;

    /// <summary>
    /// A target that stepped out of sight is still the target for this long, seconds: a pilot expects it back round
    /// the block. (70 % of all target changes came from one think, 0.35 s, without line of sight.)
    /// </summary>
    public const float SightGrace = 2.5f;

    /// <summary>
    /// What the guns are on while the primary <see cref="Target"/> cannot be shot (out of sight or reach): a target of
    /// opportunity. Null when the guns are on the primary. The legs, the plan and the intent stay with the primary.
    /// </summary>
    public BattleUnit? FireTarget { get; private set; }

    /// <summary>How often this pilot has changed target (diagnostics).</summary>
    public int TargetSwitches { get; private set; }

    /// <summary>Why it changed target, counted (diagnostics).</summary>
    public readonly Dictionary<string, int> SwitchReasons = new();

    /// <summary>What a light is doing about its target this think (drawn by the overlay, counted by the diagnostics).</summary>
    public enum LightPlan { None, Loiter, Harass, Strike, BreakOff }

    public LightPlan Plan { get; private set; }
    private float _breakUntil;

    /// <summary>Out here a light waits for its lance, metres from the target.</summary>
    public const float LoiterRange = 270f;

    /// <summary>
    /// The light's plan. Its guns count against backs and its armour is its speed, so it does four things:
    /// <list type="bullet">
    /// <item><b>Loiter</b>: nobody of its lance is on the target yet. It waits out on the flank (toward its own lance's
    /// side, 270 m out), running a small circle, instead of arriving first and alone in front of every gun.</item>
    /// <item><b>Harass</b>: the target has its torso on it. It keeps its distance, crossing at speed: that gun is off the lance.</item>
    /// <item><b>Strike</b>: on the target's flank or behind it, or the target is looking elsewhere: round to the back and in.</item>
    /// <item><b>Break off</b>: two or more enemies have turned on it nearby (or it is pulling back hurt): out, toward
    /// its lance and away from them, for a few seconds; their backs are then the lance's.</item>
    /// </list>
    /// Cooling off and retreating use the same plan from further out; a light does not stand in cover with an enemy near.
    /// </summary>
    private Vector3 SkirmishDestination(BattleSim b, BattleUnit me, Contact k)
    {
        var map = b.Map;
        float range = Range;
        bool holding = Action is AiAction.Cool or AiAction.Retreat;
        float here = MathUtil.Heading(me.Position - k.Position);
        bool legRear = BehindTheLegs(Target);
        float toRear = MathUtil.WrapAngle(RearOf(Target, k) - here);
        float d = MathUtil.PlanarDistance(me.Position, k.Position);

        int watchers = 0, mates = 0;
        Vector3 from = Vector3.Zero, lance = Vector3.Zero;
        bool supported = false;
        foreach (var (e, c) in Contacts)
            if (!e.IsOut && Attends(c, me) && MathUtil.PlanarDistance(c.Position, me.Position) < 280f) { watchers++; from += c.Position; }
        foreach (var a in b.Units)
        {
            if (a.Team != me.Team || a == me || a.IsOut) continue;
            lance += a.Position;
            mates++;
            if (MathUtil.PlanarDistance(a.Position, k.Position) < 260f) supported = true;
        }

        if (mates > 0 && Doctrine.HasFlag(LightDoctrine.BreakOff) && (watchers >= 2 || Action == AiAction.Retreat && watchers >= 1))
        {
            if (_now >= _breakUntil) Note($"breaking off: {watchers} on me");
            _breakUntil = _now + 3f;
        }
        if (mates > 0 && _now < _breakUntil)
        {
            Plan = LightPlan.BreakOff;
            Vector3 away = watchers > 0 ? me.Position - from / watchers : me.Position - k.Position, home = lance / mates - me.Position;
            away.Y = home.Y = 0f;
            Vector3 dir = SafeNormal(away) + SafeNormal(home);
            if (dir.LengthSquared() < 0.09f) dir = SafeNormal(away);
            return map.ClampDestination(me.Position + SafeNormal(dir) * 90f);
        }

        // Head-on to a slow heavy or assault with a full tank: run straight at it and vault it.
        if (!holding && WantsVault(b, me, k, toRear))
        {
            Plan = LightPlan.Strike;
            Vector3 through = k.Position - me.Position;
            through.Y = 0f;
            return map.ClampDestination(k.Position + Vector3.Normalize(through) * 50f);
        }

        if (mates > 0 && !supported && Doctrine.HasFlag(LightDoctrine.Loiter))
        {
            Plan = LightPlan.Loiter;
            float toLance = MathUtil.Heading(lance / mates - k.Position), off = MathUtil.WrapAngle(here - toLance);
            int side = MathF.Abs(off) > 0.15f ? MathF.Sign(off) : _orbit;
            Vector3 post = map.ClampDestination(k.Position + MathUtil.Forward(toLance + side * 1.1f) * LoiterRange);
            if (MathUtil.PlanarDistance(me.Position, post) > 70f) return post;
            return map.ClampDestination(post + MathUtil.Forward(MathUtil.Heading(me.Position - post) + _orbit * 0.9f) * 40f);
        }

        _orbit = CircleSide(me, k, here, toRear, d);
        float step = MathF.Abs(toRear) > 0.5f ? _orbit * MathF.Min(0.9f, MathF.Abs(toRear) * (MathF.Sign(toRear) == _orbit ? 1f : 2f)) : _orbit * 0.6f;
        float r = FlankRadius(me, toRear, range * 0.9f);
        // In front of a target that has its torso on it, a light has nothing to gain in gun range. (Measured before:
        // behind its target 6 % of a fight, the target aiming back at it 54 %.) Already inside the target's turning
        // circle, it stays in.
        bool faced = Doctrine.HasFlag(LightDoctrine.Standoff) && Attends(k, me) && MathF.Abs(toRear) > 1.3f && d > 90f;
        Harassing = faced || holding;
        Plan = Harassing ? LightPlan.Harass : LightPlan.Strike;
        if (faced) r = MathF.Max(r, Standoff);
        if (holding) r = MathF.Max(r, Standoff + 40f);
        float close = 15f;
        // Unwatched and after a back the legs carry: in fast, and hug it on the tightest circle that out-turns its
        // legs, all the way round (at its personality's range a light sweeps 0.2 rad/s; the legs turn 0.6).
        if (legRear && !Harassing)
        {
            // Round first, then in: through its front arc a light stays out at range whether it is being watched
            // or not, and hugs only from the flank on.
            bool front = MathF.Abs(toRear) > 1.6f && Doctrine.HasFlag(LightDoctrine.RoundFirst);
            float tight = TightCircle(me);
            if (front) r = MathF.Max(r, MathF.Min(Standoff, range * 0.9f));
            else
            {
                if (me.Chassis.VMax / tight >= 1.3f * Target!.Chassis.OmegaMax) r = MathF.Min(r, tight);
                close = 40f;
            }
        }
        if (HasWeapon(me, w => w.Flame) && !Harassing
            && (Target!.Chassis.Class is ChassisClass.Heavy or ChassisClass.Assault || b.Scan(me.Team, Target) is { Heat: > 0.45f }))
        {
            r = MathF.Min(r, 55f);
            close = 40f; // a brawler goes in fast (at 15 m a pick the target was gone before it arrived)
            // ...and mostly straight in while far out: a 0.9 rad step round a 300 m circle is ~230 m sideways,
            // so the "spiral" was an orbit (median 170 m from the target, in flame range 12 % of the time).
            if (d > 1.5f * r) step = MathUtil.Clamp(step, -0.3f, 0.3f);
        }
        return map.ClampDestination(k.Position + MathUtil.Forward(here + step) * MathF.Max(r, d - close));
    }

    private static Vector3 SafeNormal(Vector3 v) => v.LengthSquared() > 1e-6f ? Vector3.Normalize(v) : Vector3.Zero;

    /// <summary>What a light gives up by coming about at speed: the turn itself plus getting back up to speed, seconds.</summary>
    private const float ComeAboutCost = 3.5f;

    /// <summary>
    /// Which way round its target a skirmisher runs (+1 / -1). Speed is a light's armour, so a circle already being
    /// run is kept unless turning about gets it to the target's back sooner by a clear margin: the way round at its
    /// own speed, against the reversal plus the short way. Not yet circling (running in, or slow), it takes the
    /// short way, keeping its side while the back is nearly straight across (there the short way flips with every wobble).
    /// </summary>
    private int CircleSide(BattleUnit me, Contact k, float here, float toRear, float d)
    {
        var body = me.Sim.Locomotion.Body;
        float a = MathF.Abs(toRear);
        int want = a <= 0.5f || a > 2.4f ? _orbit : toRear > 0f ? 1 : -1;
        if (want == _orbit) return _orbit;
        float swept = MathUtil.WrapAngle(MathUtil.Heading(me.Position + MathUtil.Forward(body.Psi) * 10f - k.Position) - here);
        bool circling = body.V > 0.4f * me.Chassis.VMax && MathF.Abs(swept) * d > 5f && MathF.Sign(swept) == _orbit;
        if (!circling) return want;
        float perRad = d / MathF.Max(8f, body.V);
        return (MathUtil.Tau - a) * perRad > ComeAboutCost + a * perRad + 2f ? want : _orbit;
    }

    /// <summary>
    /// How far out a skirmisher circles. At its preferred range a target that faces it just turns with it (a light at
    /// 36 m/s sweeps 0.2 rad/s round an assault at 180 m; the assault's legs turn 0.6 rad/s). So while the target
    /// faces it, a skirmisher closes to the tightest circle it can hold flat out (1.25x its own turning radius) if
    /// that out-turns the target's legs by 30 % (the pilot knows the model's turn rate). Against nimbler mechs it
    /// stays at range and waits for them to look away.
    /// </summary>
    private float FlankRadius(BattleUnit me, float toRear, float preferred)
    {
        if (Target == null || MathF.Abs(toRear) < 1.6f) return preferred;       // already on its flank or behind it
        var c = me.Chassis;
        float tight = TightCircle(me);
        return c.VMax / tight >= 1.3f * Target.Chassis.OmegaMax ? MathF.Min(preferred, tight) : preferred;
    }

    /// <summary>
    /// Where an escort goes once its ward is threatened: 30 m out from the ward toward the threat, ~45° off the line
    /// between them (keeping the side it is on), so a flanker circling the ward passes the escort's guns at short
    /// range while the ward can still shoot it (standing on the line blocked the ward: "ally in line").
    /// </summary>
    private Vector3 EscortDestination(ArenaMap map, BattleUnit me, BattleUnit ward)
    {
        Vector3 w = ward.Position;
        if (Threat == null || !Contacts.TryGetValue(Threat, out var t)) return map.ClampDestination(w);
        Vector3 dir = t.Position - w;
        dir.Y = 0f;
        float d = dir.Length();
        if (d < 1f) return map.ClampDestination(w);
        float line = MathUtil.Heading(dir), mine = MathUtil.Heading(me.Position - w);
        float side = MathUtil.WrapAngle(mine - line) >= 0f ? 1f : -1f;
        return map.ClampDestination(w + MathUtil.Forward(line + side * 0.8f) * MathF.Min(30f, d * 0.5f));
    }

    /// <summary>Firing-position rings as fractions of preferred range; fine enough to find the band just behind a crest.</summary>
    private static readonly float[] FiringRanges = { 0.75f, 0.85f, 0.92f, 1f, 1.08f, 1.15f, 1.25f };

    /// <summary>
    /// Not in the prototype (flat ground): on terrain, ENGAGE picks where to stand. Candidates fan around the target
    /// at 0.75-1.25× preferred range (7 rings × 7 bearings, ±0.6 rad around the orbit bearing) plus the current spot. Each is scored on:
    /// the guns (lowest working muzzle) can reach the target, the legs (and ideally the torso) are hidden from the target's
    /// cockpit (hull-down behind a crest), range error, travel, and a little for high ground when hull-down.
    /// </summary>
    private Vector3 FiringPosition(ArenaMap map, BattleUnit me, Contact k, float bearing)
    {
        // Muzzle height: the lowest weapon that still works must clear the crest (arms hang below the torso).
        float ground = me.Position.Y, gunHeight = float.MaxValue;
        var weapons = me.Sim.Weapons;
        for (int w = 0; w < weapons.Mounts.Count; w++)
            if (!weapons.Mounts[w].Offline) gunHeight = MathF.Min(gunHeight, weapons.MuzzlePosition(w, me.Sim.Pose).Y - ground);
        if (gunHeight == float.MaxValue) gunHeight = me.Volume(MechSection.Torso).Center.Y - ground;
        float legHeight = 0.45f * me.Chassis.HipHeight;
        Vector3 targetEye = k.Position + Vector3.UnitY * k.EyeHeight;
        Vector3 targetAim = k.Position + Vector3.UnitY * k.AimHeight;
        float range = Range;
        float stay = Role is AiRole.Line or AiRole.Anchor ? 0.25f : _relocate ? -1f : 0.1f; // heavies hold their ground
        bool relocating = _relocate;
        // Jump-capable mediums also count spots fully hidden from the target that a pop-up clears (8 m up) as firing
        // spots, but only within 1.1x their range and no better than a hull-down spot: rated higher, every hole in
        // their own trench beat advancing, and they sat there popping at targets 300 m off.
        bool pops = Role == AiRole.Flex && me.Chassis.HasJumpJets;

        Vector3 best = me.Position;
        float bestScore = float.NegativeInfinity;
        for (int i = -1; i < 49; i++)
        {
            Vector3 c;
            if (i < 0) c = me.Position;
            else
            {
                float a = bearing + (i % 7 - 3) * 0.2f, r = range * FiringRanges[i / 7];
                c = map.ClampDestination(k.Position + MathUtil.Forward(a) * r);
            }
            Vector3 up = Vector3.UnitY;
            bool shoot = map.LineClear(c + up * gunHeight, targetAim);
            bool legsHidden = !map.LineClear(targetEye, c + up * legHeight);
            bool torsoHidden = legsHidden && !map.LineClear(targetEye, c + up * (0.8f * gunHeight));
            // High ground only counts from behind a crest; on an exposed hilltop it just makes a better target.
            if (relocating && MathUtil.PlanarDistance(c, me.Position) < 30f) continue; // a new spot, not a shuffle
            bool popSpot = pops && !shoot && torsoHidden && MathUtil.PlanarDistance(c, k.Position) < 1.1f * range
                           && map.LineClear(c + up * (gunHeight + 8f), targetAim);
            float score = (shoot || popSpot ? 1f : -0.5f) + (legsHidden ? 0.6f : 0f) + (torsoHidden && (shoot || popSpot) ? 0.25f : 0f)
                          - (popSpot ? 0.1f : 0f)
                          - MathF.Abs(MathUtil.PlanarDistance(c, k.Position) - range) / 450f
                          - MathUtil.PlanarDistance(c, me.Position) / 300f
                          + (legsHidden ? MathUtil.Clamp(c.Y - k.Position.Y, -10f, 10f) * 0.015f : 0f)
                          + (MathUtil.PlanarDistance(c, Destination) < 15f ? stay : 0f); // don't dither between equals
            if (score > bestScore) { bestScore = score; best = c; }
        }
        if (relocating && bestScore > float.NegativeInfinity)
        {
            _relocate = false;
            _settled = false;
        }
        return best;
    }

    /// <summary>Is a spot hidden from the contact's cockpit (checked against this mech's torso height)?</summary>
    public bool Hidden(BattleUnit me, Vector3 spot, Contact k, ArenaMap map)
    {
        float hide = 0.85f * (me.Volume(MechSection.Torso).Center.Y - me.Position.Y);
        return !map.LineClear(k.Position + Vector3.UnitY * k.EyeHeight, spot + Vector3.UnitY * hide);
    }

    private int PickCover(BattleSim b, BattleUnit me, Contact? k, bool retreat)
    {
        var cover = b.Map.Cover;
        int best = -1;
        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < cover.Count; i++)
        {
            var c = cover[i];
            float d = MathUtil.PlanarDistance(c.Position, me.Position);
            if (d > 200f) continue;
            bool hidden = k == null || Hidden(me, c.Position, k, b.Map);
            float dt = k != null ? MathUtil.PlanarDistance(c.Position, k.Position) : 100f;
            float s = (hidden ? 1.2f : 0f) - d / 120f
                      + (retreat ? dt / 300f : -MathF.Abs(dt - Personality.Range) / 450f)
                      + (c.BlockHeight > 15f ? 0.15f : 0f);
            if (k != null && dt < 50f) s -= 1f;
            foreach (var a in b.Units)
            {
                if (a == me || a.Team != me.Team || a.IsOut) continue;
                if (retreat) s += 0.35f * MathF.Exp(-MathUtil.PlanarDistance(c.Position, a.Position) / 80f);
                if (a.Ai?.CoverIndex == i) s -= 0.8f;
            }
            if (s > bestScore) { bestScore = s; best = i; }
        }
        return best;
    }

    /// <summary>
    /// Probe headings around the destination bearing; take the first with three clear parallel rays.
    /// The probes look 1.2 s ahead at current speed (prototype: a fixed 16 m).
    /// Not in the prototype: once the direct course is blocked, the detour keeps to the side it took first until the
    /// direct course clears. Tied to the orbit side, it reversed whenever the orbit did (every 6-12 s), and a mech ran
    /// back and forth along a wall in plain view instead of getting round it.
    /// </summary>
    private float Steer(BattleSim b, BattleUnit me, Vector3 dest)
    {
        Vector3 to = dest - me.Position;
        float desired = MathUtil.Heading(to);
        float lookAhead = MathF.Max(16f, 1.2f * MathF.Abs(me.Sim.Locomotion.Body.V));
        float probe = MathF.Min(lookAhead, MathUtil.PlanarDistance(dest, me.Position));
        if (probe < 3f || Jump is JumpPlan.Traverse or JumpPlan.Vault) return desired;
        // A wall (no walkable way within ±35°) but within reach of the jets: jump it rather than walk the long way
        // round. Not for a slope a short detour avoids: jumping those cost more (heat, fuel, height in view) than it saved.
        if (!b.WalkClear(me, desired, probe))
        {
            bool shortDetour = false;
            foreach (float off in SteerOffsets)
                if (MathF.Abs(off) <= 0.6f && off != 0f && b.WalkClear(me, desired + off * _orbit, probe)) { shortDetour = true; break; }
            if (!shortDetour && TryTraverse(b, me, desired, probe)) return desired;
        }
        int side = _detourSide != 0 ? _detourSide : _orbit;
        for (int pass = 0; pass < 2; pass++)
            foreach (float off in SteerOffsets)
            {
                // Committed: every heading on the detour side first, the other side only if that one is walled off.
                if (_detourSide != 0 && off != 0f && off > 0f != (pass == 0) || _detourSide == 0 && pass == 1) continue;
                float h = desired + off * side;
                if (!b.WalkClear(me, h, probe)) continue;
                _detourSide = off == 0f ? 0 : off * side > 0f ? 1 : -1;
                return h;
            }
        return desired + MathF.PI / 2f;
    }

    /// <summary>Torso health weighted by how many weapons still work (0..1).</summary>
    public static float HealthFactor(BattleUnit me)
    {
        var mounts = me.Sim.Weapons.Mounts;
        int online = 0;
        foreach (var m in mounts) if (!m.Offline) online++;
        float armed = mounts.Count > 0 ? (float)online / mounts.Count : 0f;
        return me.Sim.Damage.Fraction(MechSection.Torso) * (0.7f + 0.3f * armed);
    }

    // ---------- control (every tick) ----------

    private MechInput Control(BattleSim b, BattleUnit me)
    {
        var p = Personality;
        var sim = me.Sim;
        var body = sim.Locomotion.Body;
        var c = me.Chassis;
        var input = new MechInput();

        // Legs: follow the planned heading; back up when the goal is behind during a fight (skirmishers wheel round
        // at speed instead: their circle reverses every few seconds).
        float dist = MathUtil.PlanarDistance(me.Position, Destination);
        bool circling = Role == AiRole.Skirmisher && Plan != LightPlan.None && Target != null && !VaultArmed && !Spotting;
        // Skirmishers weave around their course while fighting, less while hugging a target (the weave costs the
        // angular rate they need to stay ahead of its turn).
        float hug = Target != null ? MathUtil.Smoothstep(40f, 120f, MathUtil.PlanarDistance(me.Position, Target.Position)) : 1f;
        float jink = circling ? 0.35f * hug * MathF.Sin(MathUtil.Tau * _now / _jinkPeriod) : 0f;
        float err = MathUtil.WrapAngle(DesiredHeading + jink - body.Psi);
        Contact? k = Target != null && Contacts.TryGetValue(Target, out var kk) ? kk : null;
        if (dist < 5f) { }
        else if (Action is AiAction.Engage or AiAction.Retreat && k != null && MathF.Abs(err) > 2.1f && dist < 90f && Role != AiRole.Skirmisher)
        {
            input.Turn = MathUtil.Clamp(MathUtil.WrapAngle(DesiredHeading + MathF.PI - body.Psi) * 2f, -1f, 1f);
            input.Throttle = -0.9f;
        }
        else
        {
            // Arrive without overshooting: no faster than the chassis can brake to a stop over the remaining
            // distance (prototype: dist / 20 m, fine at 4 m/s). Never slower than ~1.3 m/s.
            // A circling skirmisher's waypoint moves with it and is never reached: no arrival braking.
            float brake = circling ? 1f : MathF.Sqrt(2f * c.Decel * MathF.Max(0f, dist - 4f)) / c.VMax;
            input.Turn = MathUtil.Clamp(err * 2.2f, -1f, 1f);
            // Skirmishers carve their turns at speed; everyone else slows to turn.
            // Flat out even through a reversal when the way ahead is open: the wider turn costs less than the speed
            // (a U-turn takes 2.5 s at full speed, 2 s at half plus 2 s to get back up to it).
            float carve = Role == AiRole.Skirmisher ? (b.WalkClear(me, body.Psi, MathF.Max(16f, 0.8f * MathF.Abs(body.V))) ? 0.9f : 0.5f) : 0.1f;
            float turnThrottle = MathF.Max(carve, MathF.Cos(err));
            input.Throttle = MathUtil.Clamp(brake, MathF.Min(0.3f, 1.3f / c.VMax), 1f) * turnThrottle;
        }

        // Missiles inbound: full throttle, swinging the course hard either side of the plan every second (the
        // missiles' track refreshes every second and extrapolates a straight line). Never into a wall: a swing that
        // isn't walkable goes the other way, or not at all.
        if (Evading)
        {
            float weave = 0.7f * MathF.Sign(MathF.Sin(MathUtil.Tau * _now / EvadePeriod + me.Id));
            if (!b.WalkClear(me, DesiredHeading + weave, 16f))
                weave = b.WalkClear(me, DesiredHeading - weave, 16f) ? -weave : 0f;
            float off = MathUtil.WrapAngle(DesiredHeading + weave - body.Psi);
            input.Turn = MathUtil.Clamp(off * 2.2f, -1f, 1f);
            // Coming about (more than a swing's worth to turn), slow to turn: flat out it ground along a wall instead.
            input.Throttle = MathF.Abs(off) < 1.5f ? 1f : MathF.Max(0.3f, MathF.Cos(off));
        }

        // Guns: the primary target while it can be shot, else a target of opportunity (the legs keep to the primary).
        BattleUnit? aim = FireTarget ?? Target;
        k = aim != null && Contacts.TryGetValue(aim, out var ak) ? ak : null;
        bool wasHolding = HoldingFire;
        TwistingAway = HoldingFire = false;
        // Sent to shoot a structure down: the guns are on it whenever no enemy is in their sights.
        if ((k == null || !k.Visible) && _siege is { Visible: true })
        {
            k = _siege;
            aim = null;
        }
        if (k == null)
        {
            // Scan with the torso.
            input.TwistTarget = MathF.Sin(_now * 0.5f + me.Team) * 0.9f;
            return input;
        }

        // Torso: aim at the lead point (shell flight time) plus pilot error.
        var weapons = sim.Weapons;
        var shell = PrimaryProjectile(weapons);
        float age = _now - k.LastSeen;
        float d = MathUtil.PlanarDistance(me.Position, k.Position);
        float tof = shell != null ? d / shell.MuzzleVelocity : 0f;
        // Extrapolate a lost contact for at most 2 s: further out the guess is worse than the last sighting.
        // A green pilot applies only part of the lead: its shots land where the target was.
        Vector3 lead = k.Position + k.Velocity * ((MathF.Min(age, 2f) + tof) * Skill.Lead);
        float bearing = MathUtil.Heading(lead - me.Position);
        float needTwist = MathUtil.WrapAngle(bearing + _errYaw - body.Psi);
        if (MathF.Abs(needTwist) > c.TwistMax * 0.9f && dist < 8f) input.Turn = MathUtil.Clamp(needTwist * 2f, -1f, 1f);
        // Not in the prototype (its mechs stood at their orbit point to fire): a fast mech running across the target's
        // bearing runs out of torso twist, so with a weapon ready and the target in sight it swings its legs round.
        // Not for skirmishers: circling the target is their job, the legs stay on course.
        else if (k.Visible && Role != AiRole.Skirmisher && MathF.Abs(needTwist) > c.TwistMax * 0.85f && AnyReady(weapons))
            input.Turn = MathUtil.Clamp(needTwist * 2f, -1f, 1f);
        // Something close at my back (or that just hit me there): pivot to face it now, guns ready or not, easing off
        // the throttle (legs turn faster slow).
        else if (Role != AiRole.Skirmisher && MathF.Abs(needTwist) > c.TwistMax * 0.7f && d < 200f
                 && (aim == _rearAttacker && _now - _rearHitAt < 6f || k.Visible && d < 120f))
        {
            input.Turn = MathUtil.Clamp(needTwist * 2f, -1f, 1f);
            input.Throttle = MathF.Min(input.Throttle, 0.3f);
        }

        // Spread damage: twist the weaker side (side torso and its arm) away while every weapon recycles.
        float extraTwist = 0f;
        if (p.TwistAway && k.Visible && Action != AiAction.Flank && AllRecycling(weapons, 0.3f))
        {
            TwistingAway = true;
            var dmg = sim.Damage;
            float left = dmg[MechSection.TorsoLeft] + dmg[MechSection.ArmLeft], right = dmg[MechSection.TorsoRight] + dmg[MechSection.ArmRight];
            extraTwist = (right < left ? -1f : 1f) * 0.8f;
        }

        // Open loop, as in the prototype: twist toward the bearing and pitch toward the drop-compensated lead point.
        // Torso sway and recoil are not compensated; the alignment check below waits for the aim ray to swing through.
        Vector3 aimBase = lead + Vector3.UnitY * k.AimHeight;
        float drop = shell != null ? 0.5f * shell.Gravity * tof * tof : 0f;
        AimPoint = aimBase + Vector3.UnitY * (drop + _errPitch * d) - MathUtil.Right(bearing) * (_errYaw * d);
        input.TwistTarget = MathUtil.Clamp(needTwist + extraTwist, -c.TwistMax, c.TwistMax);
        input.AimTarget = MathF.Atan2(aimBase.Y + drop - sim.Pose.AimOrigin.Y, MathF.Max(1f, d)) + _errPitch;
        input.Convergence = MathUtil.Clamp(d, 20f, 700f);

        me.LockCandidate = aim;
        input.FireMask |= GuidedFire(me, d);
        if (!k.Visible || _now - k.FirstSeen < p.Reaction * Skill.Reaction || TwistingAway) return input;

        // Fire discipline: alignment, range, heat budget, clear line of fire.
        float heatCap = (Action == AiAction.Retreat ? p.HeatLimit + 0.05f : p.HeatLimit) + Skill.HeatOver;
        float heatAfter = weapons.Heat;
        // Save heat for a heavy gun that is (nearly) loaded, or the light weapons keep it from ever firing.
        float reserve = 0f;
        foreach (var m in weapons.Mounts)
            if (!m.Offline && m.Spec.Damage >= HeavyShot && m.Cooldown < 1f) reserve = MathF.Max(reserve, m.Spec.Heat);
        for (int i = 0; i < weapons.Mounts.Count; i++)
        {
            if (!weapons.CanFire(i)) continue;
            var spec = weapons.Mounts[i].Spec;
            if (spec.Guided) continue; // fired on a lock (GuidedFire), sight or not
            bool projectile = spec.Kind == WeaponKind.Projectile;
            if (d >= spec.EffectiveRange) continue; // under 40 % damage out there
            if (heatAfter + spec.Heat + (spec.Damage >= HeavyShot ? 0f : reserve) >= heatCap) continue;
            Vector3 point = aimBase;
            if (projectile)
            {
                float t = d / spec.MuzzleVelocity;
                point.Y += 0.5f * spec.Gravity * t * t;
            }
            // Fire when the reticle is on the target: the tolerance is the target's apparent size (the prototype's fixed
            // 0.02 + 1.6/d was ~5 m at 160 m, wider than a light's whole torso). Heavy guns cycle slowly: they want a
            // tighter lay (0.8 of the size), on a target that isn't crossing fast (or is close).
            bool arm = !weapons.Mounts[i].OnTorso; // arm weapons fire along the arms' aim
            if (spec.Damage >= HeavyShot)
            {
                if (!Aligned(sim.Pose, point, 0.003f * Skill.Trigger, 0.8f * k.Radius * Skill.Trigger, arm) || Crossing(me, k) > 0.05f * Skill.Trigger && d > 90f) continue;
            }
            else if (!Aligned(sim.Pose, point, 0.004f * Skill.Trigger, k.Radius * Skill.Trigger, arm)) continue;
            // Check the shot that would actually leave: toward the convergence point on the current aim ray (minus the
            // shell's drop: the chord to the impact lies below the arc). Alignment tolerates metres of error at range,
            // which is fine on flat ground but puts the round into a crest the mech is firing over.
            Vector3 aimed = sim.Pose.AimOrigin + (arm ? sim.Pose.ArmAimDirection : sim.Pose.AimDirection) * input.Convergence;
            if (projectile)
            {
                float t = input.Convergence / spec.MuzzleVelocity;
                aimed.Y -= 0.5f * spec.Gravity * t * t;
            }
            switch (LineOfFire(b, me, weapons.MuzzlePosition(i, sim.Pose), aimed))
            {
                case FireLine.Clear:
                    input.FireMask |= 1u << i;
                    heatAfter += spec.Heat;
                    break;
                case FireLine.Ally:
                    HoldingFire = true;
                    break;
            }
        }
        if (HoldingFire && !wasHolding) Note("holding fire: ally in line");
        return input;
    }

    /// <summary>
    /// Guided missiles fly on the lock, not on sight: fire them whenever the target is locked (any teammate spotting
    /// it), outside their minimum range, within 40 % damage range and the heat budget. The indirect fire that makes a
    /// heavy behind cover useful while a light spots for it.
    /// </summary>
    private uint GuidedFire(BattleUnit me, float d)
    {
        var weapons = me.Sim.Weapons;
        if (me.Locked == null || me.Locked != Target || me.LockCandidate == null) return 0u;
        uint mask = 0u;
        for (int i = 0; i < weapons.Mounts.Count; i++)
        {
            var spec = weapons.Mounts[i].Spec;
            if (!spec.Guided || !weapons.CanFire(i)) continue;
            if (d < spec.MinRange + 20f || d > spec.EffectiveRange) continue;
            if (weapons.Heat + spec.Heat >= Personality.HeatLimit + Skill.HeatOver) continue;
            mask |= 1u << i;
        }
        if (mask != 0u) Note($"arc missiles on {Target!.Name} at {d:0} m");
        return mask;
    }

    private static WeaponSpec? PrimaryProjectile(MechWeapons w)
    {
        foreach (var m in w.Mounts)
            if (!m.Offline && m.Spec.Kind == WeaponKind.Projectile) return m.Spec;
        return null;
    }

    private static bool AnyReady(MechWeapons w)
    {
        for (int i = 0; i < w.Mounts.Count; i++)
            if (w.CanFire(i)) return true;
        return false;
    }

    private static bool AllRecycling(MechWeapons w, float threshold)
    {
        bool any = false;
        foreach (var m in w.Mounts)
        {
            if (m.Offline) continue;
            if (m.Cooldown <= threshold) return false;
            any = true;
        }
        return any;
    }

    /// <summary>Aim-ray angle to the point is inside the tolerance (which widens up close by <paramref name="slack"/>/d).</summary>
    /// <param name="arms">Check the arms' aim ray (arm weapons) instead of the torso's.</param>
    private static bool Aligned(MechPose pose, Vector3 point, float tolerance, float slack = 1.6f, bool arms = false)
    {
        Vector3 v = point - pose.AimOrigin;
        float d = v.Length();
        Vector3 dir = arms ? pose.ArmAimDirection : pose.AimDirection;
        return MathF.Acos(MathUtil.Clamp(Vector3.Dot(dir, v / d), -1f, 1f)) < tolerance + slack / d;
    }

    /// <summary>Angular rate (rad/s) at which the contact crosses this mech's line of sight, from its estimated velocity.</summary>
    private static float Crossing(BattleUnit me, Contact k)
    {
        Vector3 los = k.Position - me.Position;
        los.Y = 0f;
        float d = los.Length();
        if (d < 1f) return 0f;
        los /= d;
        Vector3 v = new(k.Velocity.X, 0f, k.Velocity.Z);
        return (v - los * Vector3.Dot(v, los)).Length() / d;
    }

    private enum FireLine { Clear, Blocked, Ally }

    private static FireLine LineOfFire(BattleSim b, BattleUnit me, Vector3 from, Vector3 to)
    {
        if (!b.Map.LineClear(from, to)) return FireLine.Blocked;
        Vector3 d = to - from;
        float len = d.Length();
        d /= len;
        foreach (var a in b.Units)
        {
            if (a == me || a.Team != me.Team || a.IsOut) continue;
            if (HitTest.RaySphere(from, d, a.Volume(MechSection.Torso).Center, 3.5f * a.Chassis.Scale, out float t) && t < len)
                return FireLine.Ally;
        }
        return FireLine.Clear;
    }

    private void Note(string text)
    {
        _log.Insert(0, $"{_now,5:0.0}s {text}");
        if (_log.Count > LogLength) _log.RemoveAt(_log.Count - 1);
    }
}
