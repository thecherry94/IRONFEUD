using System;
using System.Numerics;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;

namespace IronFeud.Logic.AI;

/// <summary>
/// Free: the pilot's own judgement. Follow: keep a formation slot on a leader. Hold: stay at a point, shifting about
/// under fire. Attack: one enemy is the target until it is down. Guard: own judgement inside a leash round a point,
/// patrolling when nothing is known. Raze: go and shoot a structure down, fighting what gets close.
/// </summary>
public enum OrderKind { Free, Follow, Hold, Attack, Guard, Raze }

/// <summary>
/// What a commander (the player, a mission) has told a pilot to do. An order sets where the legs go and, for Attack
/// and Raze, what the guns are for; everything else (aiming, fire discipline, steering, heat) stays the pilot's.
/// </summary>
public sealed class PilotOrder
{
    public static readonly PilotOrder Free = new(OrderKind.Free);

    public readonly OrderKind Kind;
    public BattleUnit? Leader;

    /// <summary>Formation slot relative to the leader: x to its right, y behind it, metres.</summary>
    public Vector2 Slot;
    public Vector3 Point;
    public float Leash;
    public BattleUnit? Target;
    public Structure? Objective;

    /// <summary>What the pilot goes back to when this order is done (target down, objective destroyed, leader out).</summary>
    public PilotOrder? Then;

    private PilotOrder(OrderKind kind) => Kind = kind;

    public static PilotOrder Follow(BattleUnit leader, Vector2 slot) => new(OrderKind.Follow) { Leader = leader, Slot = slot };
    public static PilotOrder Hold(Vector3 point) => new(OrderKind.Hold) { Point = point };
    public static PilotOrder Attack(BattleUnit target, PilotOrder? then = null) => new(OrderKind.Attack) { Target = target, Then = then };
    public static PilotOrder Guard(Vector3 point, float leash) => new(OrderKind.Guard) { Point = point, Leash = leash };
    public static PilotOrder Raze(Structure objective, PilotOrder? then = null) => new(OrderKind.Raze) { Objective = objective, Then = then };

    /// <summary>May the lance coordinator send this pilot to a teammate's call for help?</summary>
    public bool Releases => Kind is OrderKind.Free or OrderKind.Guard;

    public string Label => Kind switch
    {
        OrderKind.Follow => "in formation",
        OrderKind.Hold => "holding position",
        OrderKind.Attack => $"attacking {Target?.Name}",
        OrderKind.Guard => "guarding",
        OrderKind.Raze => $"on {Objective?.Name}",
        _ => "free",
    };
}

public sealed partial class AiPilot
{
    /// <summary>The order this pilot is under (see <see cref="PilotOrder"/>); Free by default.</summary>
    public PilotOrder Order { get; private set; } = PilotOrder.Free;

    /// <summary>How far a pilot holding a position shifts about under fire, metres: the lighter, the further.</summary>
    public static float DodgeRadius(ChassisClass c) => c switch
    {
        ChassisClass.Light => 45f, ChassisClass.Medium => 30f, ChassisClass.Heavy => 15f, _ => 8f,
    };

    private Contact? _siege;
    private Vector3? _dodge, _patrol;
    private float _dodgeUntil, _formHeading = float.NaN;

    public void Give(PilotOrder order)
    {
        Order = order;
        _dodge = _patrol = null;
        _formHeading = float.NaN;
        _thinkTimer = 0f;
        Note($"order: {order.Label}");
    }

    /// <summary>Every think: is the order still standing, and what it adds to what the pilot knows.</summary>
    private void FollowOrder(BattleSim b, BattleUnit me)
    {
        switch (Order.Kind)
        {
            case OrderKind.Attack when Order.Target is not { IsOut: false }:
            case OrderKind.Follow when Order.Leader is not { IsOut: false }:
            case OrderKind.Raze when Order.Objective is not { Destroyed: false }:
                Give(Order.Then ?? PilotOrder.Free);
                FollowOrder(b, me);
                return;
            case OrderKind.Attack:
            {
                // The one who gave the order sees the target: its position comes with the order, like a lancemate's sighting.
                var t = Order.Target!;
                if (!b.Spotted(me.Team, t) || Contacts.TryGetValue(t, out var k) && k.Visible) break;
                if (k == null)
                {
                    k = new Contact { FirstSeen = _now };
                    Contacts[t] = k;
                    Observe(k, t);
                }
                k.Position = t.Position;
                k.LastSeen = _now;
                k.Shared = true;
                break;
            }
        }
        _siege = Order.Kind == OrderKind.Raze ? Siege(b, me, Order.Objective!) : null;
    }

    /// <summary>A structure as something to aim at: a contact that stands still, seen when its centre is in sight.</summary>
    private Contact Siege(BattleSim b, BattleUnit me, Structure s)
    {
        var k = _siege ?? new Contact { FirstSeen = _now };
        float ground = b.Map.Height(s.Center.X, s.Center.Z);
        k.Position = new Vector3(s.Center.X, ground, s.Center.Z);
        k.Velocity = Vector3.Zero;
        k.AimHeight = s.Center.Y - ground;
        k.EyeHeight = s.Box.Max.Y - ground;
        k.Radius = 0.4f * MathF.Min(s.Box.Size.Y, MathF.Min(s.Box.Size.X, s.Box.Size.Z));
        Vector3 eye = me.Volume(MechSection.Cockpit).Center;
        bool visible = Vector3.Distance(eye, s.Center) < SensorRange && b.Map.LineClear(eye, s.Center);
        if (visible && !k.Visible) k.FirstSeen = _now;
        k.Visible = visible;
        k.LastSeen = _now;
        return k;
    }

    /// <summary>Where the order sends the legs this think, or null when the pilot's own plan stands.</summary>
    private Vector3? OrderedDestination(BattleSim b, BattleUnit me, Contact? k)
    {
        var map = b.Map;
        switch (Order.Kind)
        {
            case OrderKind.Follow:
            {
                var lead = Order.Leader!;
                float psi = lead.Sim.Locomotion.Body.Psi;
                // The slots swing with the leader's legs, damped: a leader turning on the spot does not send its wing running.
                _formHeading = float.IsNaN(_formHeading) ? psi : _formHeading + 0.3f * MathUtil.WrapAngle(psi - _formHeading);
                Vector3 ahead = lead.Velocity;
                ahead.Y = 0f;
                Unplanned();
                return map.ClampDestination(lead.Position + ahead + MathUtil.Right(_formHeading) * Order.Slot.X - MathUtil.Forward(_formHeading) * Order.Slot.Y);
            }
            case OrderKind.Hold:
            {
                Unplanned();
                bool seen = false;
                foreach (var c in Contacts.Values) if (c.Visible) seen = true;
                bool threatened = _lastHurt > 0f && _now - _lastHurt < 4f || b.IncomingGuided(me) > 0 || Role == AiRole.Skirmisher && seen;
                if (!threatened)
                {
                    _dodge = null;
                    return map.ClampDestination(Order.Point);
                }
                if (_dodge is not { } spot || _now > _dodgeUntil || MathUtil.PlanarDistance(me.Position, spot) < 4f)
                {
                    float r = DodgeRadius(me.Chassis.Class) * _rng.Range(0.5f, 1f);
                    _dodge = spot = map.ClampDestination(Order.Point + MathUtil.Forward(_rng.Range(0f, MathUtil.Tau)) * r);
                    _dodgeUntil = _now + _rng.Range(2f, 4f);
                }
                return spot;
            }
            case OrderKind.Guard:
            {
                if (k != null) return Leashed(map, PlanFree(b, me, k), Order.Point, Order.Leash);
                Unplanned();
                if (_patrol is not { } post || MathUtil.PlanarDistance(me.Position, post) < 15f)
                    _patrol = post = map.ClampDestination(Order.Point + MathUtil.Forward(_rng.Range(0f, MathUtil.Tau)) * (Order.Leash * _rng.Range(0.2f, 0.6f)));
                return post;
            }
            case OrderKind.Raze when _siege != null:
            {
                // Hurt or hot, the pilot looks after itself; an enemy close by or shooting at it is fought, near the
                // objective. Otherwise the legs go to where the guns bear on the structure.
                if (Action is AiAction.Cool or AiAction.Retreat) return null;
                if (k is { Visible: true } && Target != null && (MathUtil.PlanarDistance(me.Position, k.Position) < 220f || _damageBy.ContainsKey(Target)))
                    return Leashed(map, PlanFree(b, me, k), _siege.Position, 350f);
                Unplanned();
                float bearing = MathUtil.Heading(me.Position - _siege.Position);
                // Far off, straight there; a place to shoot from is picked once it is near (the firing positions are
                // scored against the walk to them, which from a kilometre out says "stay here").
                Vector3 near = map.ClampDestination(_siege.Position + MathUtil.Forward(bearing) * Range);
                return map.Terrain != null && MathUtil.PlanarDistance(me.Position, _siege.Position) < 1.6f * Range ? FiringPosition(map, me, _siege, bearing) : near;
            }
        }
        return null;
    }

    /// <summary>No plan of the pilot's own is running (what the overlay and the leg control read).</summary>
    private void Unplanned()
    {
        Spotting = Harassing = false;
        Plan = LightPlan.None;
    }

    private static Vector3 Leashed(ArenaMap map, Vector3 dest, Vector3 point, float leash)
    {
        Vector3 off = dest - point;
        off.Y = 0f;
        float d = off.Length();
        return d <= leash ? dest : map.ClampDestination(point + off * (leash / d));
    }
}
