using System;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Logic.Mech.Weapons;
using Vector2 = System.Numerics.Vector2;
using Xunit.Abstractions;

namespace IronFeud.Tests;

public class ArenaMapTests
{
    [Fact]
    public void Arena_IsDeterministic_AndKeepsSpawnZonesOpen()
    {
        var a = ArenaMap.Arena(7);
        var b = ArenaMap.Arena(7);
        Assert.Equal(a.Blocks.Count, b.Blocks.Count);
        Assert.True(a.Blocks.Count >= 60, $"only {a.Blocks.Count} blocks");
        Assert.Equal(a.Blocks.Select(x => x.Min), b.Blocks.Select(x => x.Min));
        Assert.False(a.InsideAnyBlock(0f, ArenaMap.ArenaSpawnZ, 3f));
        Assert.False(a.InsideAnyBlock(0f, -ArenaMap.ArenaSpawnZ, 3f));
        Assert.All(a.Cover, c => Assert.False(a.InsideAnyBlock(c.Position.X, c.Position.Z, 2.5f)));
        Assert.True(a.Cover.Count > a.Blocks.Count * 4);
    }

    [Fact]
    public void Rays_StopAtBlocksAndGround()
    {
        var map = new ArenaMap();
        map.Blocks.Add(new Block(0f, -20f, 4f, 4f, 10f));
        Assert.Equal(18f, map.RayDistance(new Vector3(0, 5, 0), -Vector3.UnitZ, 100f), 3);
        Assert.Equal(100f, map.RayDistance(new Vector3(0, 12, 0), -Vector3.UnitZ, 100f), 3);
        Assert.Equal(5f, map.RayDistance(new Vector3(30, 5, 0), -Vector3.UnitY, 100f), 3);
        Assert.False(map.LineClear(new Vector3(0, 5, 0), new Vector3(0, 5, -40)));
        Assert.True(map.LineClear(new Vector3(0, 12, 0), new Vector3(0, 12, -40)));
    }

    [Fact]
    public void PushOut_MovesACircleClearOfABlock()
    {
        var map = new ArenaMap();
        map.Blocks.Add(new Block(0f, 0f, 10f, 10f, 10f));
        Vector3 p = map.PushOut(new Vector3(6f, 0f, 1f), 3f);
        Assert.Equal(8f, p.X, 4);
        Assert.Equal(1f, p.Z, 4);
        Vector3 inside = map.PushOut(new Vector3(4f, 0f, 0f), 3f);
        Assert.Equal(8f, inside.X, 4);
    }

    /// <summary>
    /// The steering probes must see what the collision sees: a block is a wall wherever its top is above the feet.
    /// Knee-height rays passed over low blocks and blocks sunk into slopes, and the AI walked into them for good.
    /// </summary>
    [Fact]
    public void PathClear_SeesEveryBlockTheLegsCannotPass()
    {
        var map = new ArenaMap();
        map.Blocks.Add(new Block(0f, -20f, 10f, 4f, 2f));        // top at 2 m, under a knee-height probe
        Assert.Equal(-15.6f, map.PushOut(new Vector3(0f, 0f, -16f), 2.4f, feetY: 0f).Z, 4); // the legs are walled by it
        Assert.False(map.PathClear(Vector3.Zero, 0f, 2.4f, 30f));

        var buried = new ArenaMap();
        buried.Blocks.Add(new Block(0f, -20f, 10f, 4f, 2f, baseY: -5f)); // top 3 m below the ground: walk over it
        Assert.True(buried.PathClear(Vector3.Zero, 0f, 2.4f, 30f));

        var ledge = new ArenaMap();
        ledge.Blocks.Add(new Block(0f, -20f, 10f, 4f, 0.4f)); // a ledge the legs step over, the probe still avoids
        Assert.Equal(-16f, ledge.PushOut(new Vector3(0f, 0f, -16f), 2.4f, feetY: 0f).Z, 4);
        Assert.False(ledge.PathClear(Vector3.Zero, 0f, 2.4f, 30f));
    }

    [Fact]
    public void ClampDestination_StaysInsideTheRingAndOutOfBlocks()
    {
        var map = ArenaMap.Arena(3);
        var rng = new Logic.Core.DeterministicRng(9);
        for (int i = 0; i < 500; i++)
        {
            var p = map.ClampDestination(new Vector3(rng.Range(-150, 150), 0, rng.Range(-150, 150)));
            // The 6 m margin can be eaten by a block push near the edge; it must still be well inside the ring.
            Assert.True(p.Length() <= map.Radius - 3f, $"{p} outside the ring ({p.Length():0.0} m)");
            Assert.False(map.InsideAnyBlock(p.X, p.Z, 3.9f), $"{p} inside a block");
        }
    }
}

public class BattleTests
{
    private const float H = 1f / 120f;
    private readonly ITestOutputHelper _out;

    public BattleTests(ITestOutputHelper output) => _out = output;

    private static BattleSim Open() => new(new ArenaMap()) { TrackOutcome = false };

    /// <summary>A medium with the class loadout (a burn laser in the left arm): the Bascinet, the roster's medium, carries its own.</summary>
    private static MechChassis ClassMedium() => MechChassis.Create(ChassisClass.Medium, MechModel.Harrow);

    /// <summary>Shooter tracks a target 60 m ahead and pulls the left trigger once at t = 2 s.</summary>
    private (BattleUnit Shooter, BattleUnit Target) TrackAndFire(MechChassis shooterChassis, float seconds, Action<BattleSim, int>? during = null)
    {
        var b = Open();
        var shooter = b.AddUnit("A", 0, shooterChassis, Vector3.Zero, 0f);
        var target = b.AddUnit("B", 1, MechChassis.Medium(), new Vector3(0, 0, -60), MathF.PI);
        float twist = 0, aim = 0;
        for (int i = 0; i < (int)(120 * seconds); i++)
        {
            AimSolver.Track(shooter.Sim.Pose, shooter.Sim.Locomotion.Body, shooter.Chassis, target.Volume(MechSection.Torso).Center, ref twist, ref aim);
            shooter.Input = new MechInput { TwistTarget = twist, AimTarget = aim, FireMask = i == 240 ? 0b10u : 0u, Convergence = 60f };
            during?.Invoke(b, i);
            b.Step(H);
        }
        return (shooter, target);
    }

    [Fact]
    public void LaserBurn_HeldOnTarget_DeliversItsFullDamage_AsOneHit()
    {
        var (shooter, target) = TrackAndFire(ClassMedium(), 4f);
        Assert.Equal(1, shooter.Stats.Shots);
        Assert.Equal(1, shooter.Stats.Hits);
        Assert.Equal(target.Sim.Damage.Max(MechSection.Torso) - WeaponSpec.Laser.Damage, target.Sim.Damage[MechSection.Torso], 2);
    }

    [Fact]
    public void LaserBurn_IsSpreadOverItsBurnTime()
    {
        float atHalf = 0f;
        var (_, target) = TrackAndFire(ClassMedium(), 4f, (b, i) =>
        {
            if (i == 240 + (int)(120 * WeaponSpec.Laser.BurnTime / 2)) atHalf = b.Units[1].Sim.Damage.Max(MechSection.Torso) - b.Units[1].Sim.Damage[MechSection.Torso];
        });
        Assert.InRange(atHalf / WeaponSpec.Laser.Damage, 0.4f, 0.6f);
    }

    [Fact]
    public void LaserBurn_StopsWhenItsArmIsDestroyed()
    {
        var (shooter, target) = TrackAndFire(MechChassis.Medium(), 4f, (b, i) =>
        {
            if (i == 240 + 60) b.ApplyHit(b.Units[0], MechSection.ArmLeft, 1000f, Vector3.Zero, null);
        });
        float dealt = target.Sim.Damage.Max(MechSection.Torso) - target.Sim.Damage[MechSection.Torso];
        Assert.InRange(dealt / WeaponSpec.Laser.Damage, 0.3f, 0.5f);
        Assert.True(shooter.Sim.Weapons.Mounts[1].Offline);
    }

    [Fact]
    public void PulseLaser_FiresABurst_ThatAddsUpToItsDamage()
    {
        var light = MechChassis.Light(); // pulse laser on the left arm
        Assert.Equal(WeaponSpec.PulseLaser, light.LeftArmWeapon);
        var (shooter, target) = TrackAndFire(light, 3f);
        Assert.Equal(WeaponSpec.PulseLaser.Pulses, shooter.Stats.Shots);
        Assert.Equal(WeaponSpec.PulseLaser.Pulses, shooter.Stats.Hits);
        Assert.Equal(target.Sim.Damage.Max(MechSection.Torso) - WeaponSpec.PulseLaser.Damage, target.Sim.Damage[MechSection.Torso], 2);
    }

    /// <summary>
    /// Lights are flankers: against an assault they work round to its thin rear armour. Pins the facing-armour
    /// behaviour (before it, lights dealt ~5 % of their damage from behind in lance games; with it ~27 %).
    /// </summary>
    /// <summary>
    /// Lights are flankers: they work round to an assault's thin rear armour, mostly while it is busy with someone
    /// else (alone it keeps turning to face them). Measured when added: alone 6 %, with a medium alongside 30 % of
    /// the light's damage from behind; before facing armour and the flanking AI, ~0 % in both. With stabilised guns
    /// and jump tactics (12 seeds): alone ~9 %, with a medium ~17 %. Since big mechs turn on a rear attacker within
    /// ~2 s (the counter players asked for) and the maps are symmetric: alone ~1 %, with a medium ~5 %.
    /// </summary>
    [Fact]
    public void Lights_FlankAssaults_AndHitTheirRearArmour()
    {
        var share = new float[2];
        foreach (bool withMedium in new[] { false, true })
        {
            float dealt = 0f, rear = 0f;
            for (uint seed = 1; seed <= 12; seed++)
            {
                var b = new BattleSim(ArenaMap.Arena(seed), seed) { TrackOutcome = false };
                var light = b.AddUnit("L", 0, MechChassis.Light(), new Vector3(-20, 0, 150), 0f, Personality.Balanced);
                if (withMedium) b.AddUnit("M", 0, MechChassis.Medium(), new Vector3(20, 0, 150), 0f, Personality.Balanced);
                var assault = b.AddUnit("A", 1, MechChassis.Assault(), new Vector3(0, 0, -150), MathF.PI, Personality.Balanced);
                for (int i = 0; i < 90 * 120 && !light.IsOut && !assault.IsOut; i++) b.Step(H);
                dealt += light.Stats.DamageDealt;
                rear += light.Stats.RearDamage;
            }
            _out.WriteLine($"{(withMedium ? "light + medium" : "light alone   ")} vs assault: light dealt {dealt:0}, {100 * rear / MathF.Max(1f, dealt):0} % from behind");
            share[withMedium ? 1 : 0] = rear / MathF.Max(1f, dealt);
        }
        Assert.True(share[1] > 0.02f, $"with a medium keeping the assault busy only {100 * share[1]:0} % hit the rear");
    }

    /// <summary>Shells lose damage with the distance they fly: half a cannon round's at 520 m, and none past 640 m.</summary>
    [Theory]
    [InlineData(300f, 1f)]
    [InlineData(520f, 0.5f)]
    [InlineData(660f, 0f)]
    public void Shells_FallOffWithDistanceFlown(float distance, float fraction)
    {
        var b = new BattleSim(new ArenaMap { Radius = 900f }) { TrackOutcome = false };
        var gunner = b.AddUnit("G", 0, MechChassis.Medium(), new Vector3(distance + 40f, 0, 0), MathF.PI / 2f);
        var target = b.AddUnit("T", 1, MechChassis.Medium(), Vector3.Zero, 0f);
        b.Step(H);
        var spec = WeaponSpec.Cannon;
        Vector3 aim = target.Volume(MechSection.Torso).Center, from = aim + new Vector3(distance, 0f, 0f);
        float t = distance / spec.MuzzleVelocity;
        Vector3 dir = Vector3.Normalize(aim + Vector3.UnitY * (0.5f * spec.Gravity * t * t) - from);
        b.Shells.Add(new Shell { Id = 1, State = Projectile.From(new ShotFired { Spec = spec, Origin = from, Direction = dir }), Owner = gunner });
        for (int i = 0; i < 120 * 3; i++) b.Step(H);
        float taken = 0f; // a shot from the side strikes the side torso
        foreach (var s in Enum.GetValues<MechSection>()) taken += target.Sim.Damage.Max(s) - target.Sim.Damage[s];
        Assert.Equal(spec.Damage * fraction, taken, 0);
    }

    /// <summary>
    /// Player report: a light kept chasing the enemy assault across the map while the enemy light harassed it up
    /// close. With an assault in view 500 m off and a light on its tail, it must deal with the light.
    /// </summary>
    [Fact]
    public void ALight_DealsWithTheLightOnItsTail_NotTheFarAssault()
    {
        int onTheLight = 0, checks = 0;
        for (uint seed = 1; seed <= 4; seed++)
        {
            var b = new BattleSim(new ArenaMap { Radius = 600f }, seed) { TrackOutcome = false };
            var me = b.AddUnit("L", 0, MechChassis.Light(), new Vector3(0, 0, 200), 0f, Personality.Balanced);
            b.AddUnit("A", 1, MechChassis.Assault(), new Vector3(0, 0, -300), MathF.PI, Personality.Balanced);
            var pest = b.AddUnit("P", 1, MechChassis.Light(), new Vector3(70, 0, 150), MathF.PI, Personality.Brawler);
            for (int i = 0; i < 120 * 12; i++)
            {
                b.Step(H);
                if (i > 120 * 4 && i % 60 == 0 && !me.IsOut && !pest.IsOut)
                {
                    checks++;
                    if (me.Ai!.Target == pest) onTheLight++;
                }
            }
        }
        _out.WriteLine($"targeting the harassing light {onTheLight}/{checks} of the checks");
        Assert.True(onTheLight > 0.8f * checks, $"only {onTheLight}/{checks}");
    }

    /// <summary>
    /// Player report: a heavy fixated on a nearly dead enemy far off behind cover while a light sneaked up and killed
    /// it. A heavy with a medium at 10 % torso 350 m away and a light closing from behind must turn on the light once
    /// it is inside 150 m, shooting yet or not (a light sneaking up silently opens up at point blank into the rear).
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AHeavy_TurnsOnTheLightAtItsBack_NotTheNearlyDeadFarTarget(bool assault, bool withAlly)
    {
        int onTheLight = 0, checks = 0, heaviesLost = 0;
        for (uint seed = 1; seed <= 6; seed++)
        {
            var b = new BattleSim(ArenaMap.Arena(seed), seed) { TrackOutcome = false };
            var heavy = b.AddUnit("H", 0, assault ? MechChassis.Assault() : MechChassis.Heavy(), new Vector3(0, 0, 120), 0f,
                assault ? Personality.Sniper : Personality.Balanced);
            if (withAlly) b.AddUnit("A2", 0, MechChassis.Medium(), new Vector3(-60, 0, 90), 0f, Personality.Balanced);
            var dying = MechChassis.Medium(MechModel.Sicklefoot);
            var dyingDamage = MechDamage.Create(dying);
            dyingDamage.Set(MechSection.Torso, 0f, 0.1f * dying.TorsoHp); // plates gone, a sliver of structure left
            dyingDamage.RearArmor[(int)MechSection.Torso] = 0f;
            b.AddUnit("M", 1, dying, new Vector3(0, 0, -230), MathF.PI, Personality.Sniper, dyingDamage);
            var light = b.AddUnit("L", 1, MechChassis.Light(), new Vector3(30, 0, 330), MathF.PI, Personality.Brawler);
            for (int i = 0; i < 120 * 20 && !heavy.IsOut && !light.IsOut; i++)
            {
                b.Step(H);
                // Close (inside 150 m), whether or not it has opened fire yet: a pilot watches a light closing on it.
                bool close = MathUtil.PlanarDistance(heavy.Position, light.Position) < 150f;
                if (close && i % 30 == 0)
                {
                    checks++;
                    if (heavy.Ai!.Target == light) onTheLight++;
                }
            }
            if (heavy.IsOut) heaviesLost++;
        }
        _out.WriteLine($"{(assault ? "assault" : "heavy")}{(withAlly ? " + ally" : "")}: light inside 150 m: targeting it {onTheLight}/{checks} of the checks; lost {heaviesLost}/6");
        Assert.True(onTheLight > 0.7f * checks, $"only {onTheLight}/{checks}");
    }

    /// <summary>
    /// Player rule: a mech must lock a target to scan its internals before deciding on them, and the scan is shared
    /// across the lance. Nothing is known before a lock; the lock's scan is the target's real state and every
    /// teammate reads it; it goes stale 10 s after the lock is lost.
    /// </summary>
    [Fact]
    public void TargetIntel_ComesFromALock_AndIsSharedAcrossTheLance()
    {
        var b = Open();
        var scanner = b.AddUnit("A", 0, MechChassis.Medium(), Vector3.Zero, 0f);
        var mate = b.AddUnit("B", 0, MechChassis.Medium(), new Vector3(40, 0, 0), 0f);
        var enemyChassis = MechChassis.Medium();
        var hurt = MechDamage.Create(enemyChassis);
        hurt.Armor[(int)MechSection.Torso] = 0f;
        var enemy = b.AddUnit("E", 1, enemyChassis, new Vector3(0, 0, -200), MathF.PI, damage: hurt);
        b.Step(H);
        Assert.Null(b.Scan(0, enemy));

        float twist = 0f, aim = 0f;
        for (int i = 0; i < 120 * 3; i++)
        {
            AimSolver.Track(scanner.Sim.Pose, scanner.Sim.Locomotion.Body, scanner.Chassis, enemy.Volume(MechSection.Torso).Center, ref twist, ref aim);
            scanner.Input = new MechInput { TwistTarget = twist, AimTarget = aim };
            scanner.LockCandidate = enemy;
            b.Step(H);
        }
        var scan = b.Scan(mate.Team, enemy); // read through the teammate's team: one shared picture
        Assert.NotNull(scan);
        Assert.Equal(AiPilot.HealthFactor(enemy), scan!.Health, 3);
        Assert.True(scan.AnyExposed, "the scan shows the stripped torso");

        scanner.LockCandidate = null;
        for (int i = 0; i < 120 * 11; i++) b.Step(H);
        Assert.Null(b.Scan(0, enemy)); // stale without a lock
    }

    /// <summary>
    /// Signature by size: in the open at 450 m a light sees an assault (600 m x 1.15) but the assault doesn't see the
    /// light (600 m x 0.6) until it fires or burns its jets, which shows it at full size for 2 s.
    /// </summary>
    [Fact]
    public void Lights_SeeFirst_UntilTheyFire()
    {
        var b = Open();
        var light = b.AddUnit("L", 0, MechChassis.Light(), Vector3.Zero, 0f);
        var assault = b.AddUnit("A", 1, MechChassis.Assault(), new Vector3(0, 0, -450), MathF.PI);
        b.Step(H);
        Assert.True(b.Spotted(0, assault), "the light sees the assault");
        Assert.False(b.Spotted(1, light), "the assault doesn't see the light");

        light.Input = new MechInput { FireMask = 0b11u };
        b.Step(H);
        light.Input = default;
        Assert.True(b.Spotted(1, light), "a shot gives it away");
        for (int i = 0; i < 120 * 3; i++) b.Step(H);
        Assert.False(b.Spotted(1, light), "and it fades again");
    }

    [Fact]
    public void Blocks_StopShells()
    {
        var b = new BattleSim(new ArenaMap()) { TrackOutcome = false };
        b.Map.Blocks.Add(new Block(0f, -30f, 20f, 4f, 30f));
        var shooter = b.AddUnit("A", 0, MechChassis.Prototype(), Vector3.Zero, 0f); // quick-firing cannon
        var target = b.AddUnit("B", 1, MechChassis.Prototype(), new Vector3(0, 0, -60), MathF.PI);
        shooter.Input = new MechInput { FireMask = 0b01u, Convergence = 60f };
        for (int i = 0; i < 120 * 2; i++) b.Step(H);
        Assert.True(shooter.Stats.Shots >= 2);
        Assert.Equal(0, shooter.Stats.Hits);
        Assert.Equal(target.Sim.Damage.Max(MechSection.Torso), target.Sim.Damage[MechSection.Torso]);
    }

    [Fact]
    public void Mechs_CannotWalkThroughEachOtherOrBlocks()
    {
        var b = Open();
        b.Map.Blocks.Add(new Block(-20f, -40f, 10f, 10f, 10f));
        var a = b.AddUnit("A", 0, MechChassis.Medium(), Vector3.Zero, 0f);
        var c = b.AddUnit("B", 0, MechChassis.Medium(), new Vector3(0, 0, -20), 0f);
        var w = b.AddUnit("W", 0, MechChassis.Light(), new Vector3(-20, 0, -20), 0f);
        a.Input = new MechInput { Throttle = 1f };
        w.Input = new MechInput { Throttle = 1f };
        float minGap = float.MaxValue;
        for (int i = 0; i < 120 * 10; i++)
        {
            b.Step(H);
            minGap = MathF.Min(minGap, Logic.Core.MathUtil.PlanarDistance(a.Position, c.Position));
            Assert.False(b.Map.InsideAnyBlock(w.Position.X, w.Position.Z, 0f), "walked into a block");
        }
        Assert.True(minGap > 5.5f, $"mechs overlapped to {minGap:0.00} m");
    }

    private static BattleSim Duel(uint seed, Personality p0, Personality p1, ChassisClass c0 = ChassisClass.Medium, ChassisClass c1 = ChassisClass.Medium)
    {
        var b = new BattleSim(ArenaMap.Arena(seed), seed);
        b.AddUnit("Alpha-1", 0, MechChassis.Create(c0), new Vector3(0, 0, ArenaMap.ArenaSpawnZ), 0f, p0);
        b.AddUnit("Bravo-1", 1, MechChassis.Create(c1), new Vector3(0, 0, -ArenaMap.ArenaSpawnZ), MathF.PI, p1);
        return b;
    }

    private static float RunUntilOver(BattleSim b, float maxSeconds)
    {
        int n = (int)(maxSeconds / H);
        for (int i = 0; i < n && !b.Over; i++) b.Step(H);
        return b.Time;
    }

    [Fact]
    public void AiDuels_EndWithAWinner()
    {
        // Several seeds and matchups; prints a summary for tuning (dotnet test --logger "console;verbosity=detailed").
        var matchups = new (Personality, Personality, ChassisClass, ChassisClass)[]
        {
            (Personality.Balanced, Personality.Brawler, ChassisClass.Medium, ChassisClass.Medium),
            (Personality.Sniper, Personality.Brawler, ChassisClass.Medium, ChassisClass.Medium),
            (Personality.Balanced, Personality.Balanced, ChassisClass.Light, ChassisClass.Medium),
        };
        int pilotKills = 0, total = 0;
        foreach (var (p0, p1, c0, c1) in matchups)
        for (uint seed = 1; seed <= 4; seed++)
        {
            var b = Duel(seed, p0, p1, c0, c1);
            float t = RunUntilOver(b, 400f);
            Assert.True(b.Over, $"{p0.Name}/{c0} vs {p1.Name}/{c1} seed {seed}: no winner after {t:0} s");
            total++;
            if (b.Units.Any(u => u.Sim.Damage.Status == MechStatus.PilotKilled)) pilotKills++;
            _out.WriteLine($"{p0.Name}/{c0} vs {p1.Name}/{c1} seed {seed}: winner {b.Winner} after {t:0} s · " +
                           string.Join(" · ", b.Units.Select(u => $"{u.Name} {u.Sim.Damage.Status} {u.Stats.Hits}/{u.Stats.Shots} hits {u.Stats.DamageDealt:0} dmg")));
        }
        _out.WriteLine($"{pilotKills}/{total} matches ended by a cockpit kill");
    }

    [Fact]
    public void AiDuels_InNoMansLand_EndWithAWinner_AndFightFromCover()
    {
        var matchups = new (Personality, Personality, ChassisClass, ChassisClass, MechModel)[]
        {
            (Personality.Balanced, Personality.Brawler, ChassisClass.Medium, ChassisClass.Medium, MechModel.Bascinet),
            (Personality.Sniper, Personality.Brawler, ChassisClass.Medium, ChassisClass.Medium, MechModel.Sicklefoot),
            (Personality.Balanced, Personality.Balanced, ChassisClass.Light, ChassisClass.Heavy, MechModel.Sicklefoot),
        };
        float engageAll = 0f, hullDownAll = 0f;
        foreach (var (p0, p1, c0, c1, model) in matchups)
        for (uint seed = 1; seed <= 3; seed++)
        {
            var b = new BattleSim(ArenaMap.NoMansLand(seed), seed);
            b.AddUnit("Alpha-1", 0, MechChassis.Create(c0, model), new Vector3(0, 0, ArenaMap.ArenaSpawnZ), 0f, p0);
            b.AddUnit("Bravo-1", 1, MechChassis.Create(c1), new Vector3(0, 0, -ArenaMap.ArenaSpawnZ), MathF.PI, p1);
            float engage = 0f, hullDown = 0f;
            for (int i = 0; i < 400 * 120 && !b.Over; i++)
            {
                b.Step(H);
                if (i % 12 != 0) continue; // sample at 10 Hz
                foreach (var u in b.Units)
                {
                    if (u.IsOut || u.Ai!.Action != AiAction.Engage) continue;
                    var enemy = b.Units[1 - u.Id];
                    engage += 0.1f;
                    var legs = u.Position + Vector3.UnitY * (0.45f * u.Chassis.HipHeight);
                    if (!b.Map.LineClear(enemy.Volume(MechSection.Cockpit).Center, legs)) hullDown += 0.1f;
                }
            }
            Assert.True(b.Over, $"{p0.Name}/{c0} {model} vs {p1.Name}/{c1} seed {seed}: no winner after {b.Time:0} s");
            engageAll += engage;
            hullDownAll += hullDown;
            _out.WriteLine($"{p0.Name}/{c0} {model} vs {p1.Name}/{c1} seed {seed}: winner {b.Winner} after {b.Time:0} s, " +
                           $"hull-down {100f * hullDown / MathF.Max(1f, engage):0}% of {engage:0} s engaging · " +
                           string.Join(" · ", b.Units.Select(u => $"{u.Name} {u.Sim.Damage.Status} {u.Stats.Hits}/{u.Stats.Shots}")));
        }
        _out.WriteLine($"overall hull-down {100f * hullDownAll / engageAll:0}% of engaging time");
        Assert.True(hullDownAll > 0.3f * engageAll, "AIs should mostly fight from behind cover in no man's land");
    }

    [Fact]
    public void AiBattle_IsDeterministic()
    {
        string Fingerprint()
        {
            var b = Duel(11, Personality.Sniper, Personality.Balanced, ChassisClass.Light);
            for (int i = 0; i < 120 * 40; i++) b.Step(H);
            return string.Join("|", b.Units.Select(u => $"{u.Position} {u.Sim.Damage[MechSection.Torso]} {u.Stats.Shots}"));
        }
        Assert.Equal(Fingerprint(), Fingerprint());
    }

    [Fact]
    public void Ai_NeverFiresPastItsHeatLimit()
    {
        var b = Duel(5, Personality.Sniper, Personality.Brawler);
        float maxHeat = 0f;
        for (int i = 0; i < 120 * 90 && !b.Over; i++)
        {
            b.Step(H);
            foreach (var u in b.Units) maxHeat = MathF.Max(maxHeat, u.Sim.Weapons.Heat);
        }
        // Brawler limit 0.92 (+0.05 retreating); no pilot ever locks its weapons.
        Assert.True(maxHeat < 1f, $"heat reached {maxHeat:0.00}");
    }

    [Fact]
    public void Ai_WithoutLineOfSightOrRadar_DoesNotKnowTheEnemy()
    {
        var b = new BattleSim(new ArenaMap()) { TrackOutcome = false };
        b.Map.Blocks.Add(new Block(0f, -150f, 80f, 6f, 40f));
        var me = b.AddUnit("A", 0, MechChassis.Medium(), Vector3.Zero, 0f, Personality.Balanced);
        var enemy = b.AddUnit("B", 1, MechChassis.Medium(), new Vector3(0, 0, -AiPilot.RadarRange - 100f), 0f);
        for (int i = 0; i < 120 * 2; i++) b.Step(H);
        Assert.Empty(me.Ai!.Contacts);
        Assert.Equal(AiAction.Search, me.Ai.Action);

        // Being shot reveals the attacker.
        b.ApplyHit(me, MechSection.Torso, 1f, me.Position, enemy);
        for (int i = 0; i < 120; i++) b.Step(H);
        Assert.True(me.Ai.Contacts.ContainsKey(enemy));
        Assert.Equal(enemy, me.Ai.Target);
    }

    /// <summary>A 7 m ridge across z = -90 between an AI at the origin and a sitting target at z = -260.</summary>
    private static (BattleSim, BattleUnit Ai, BattleUnit Target) RidgeDuel()
    {
        var f = HeightField.Create(300f, 2f).AddRidge(new Vector2(-120f, -90f), new Vector2(120f, -90f), 18f, 7f, 0.8f);
        f.UpdateBounds();
        var b = new BattleSim(new ArenaMap { Terrain = f }) { TrackOutcome = false };
        var ai = b.AddUnit("A", 0, MechChassis.Medium(), Vector3.Zero, 0f, Personality.Balanced);
        var tough = MechDamage.Create(MechChassis.Medium());
        tough.Set(MechSection.Torso, tough.MaxArmor[(int)MechSection.Torso], 1e6f); // a target that lasts the whole test
        var target = b.AddUnit("T", 1, MechChassis.Medium(), new Vector3(0, 0, -260), MathF.PI, damage: tough);
        return (b, ai, target);
    }

    [Fact]
    public void Ai_FightsHullDown_FromBehindACrest()
    {
        var (b, ai, target) = RidgeDuel();
        int engaging = 0, hullDown = 0;
        for (int i = 0; i < 120 * 60; i++)
        {
            b.Step(H);
            if (i < 120 * 20 || ai.Ai!.Action != AiAction.Engage) continue;
            engaging++;
            Vector3 eye = target.Volume(MechSection.Cockpit).Center;
            Vector3 legs = ai.Position + Vector3.UnitY * (0.45f * ai.Chassis.HipHeight);
            if (!b.Map.LineClear(eye, legs)) hullDown++;
        }
        _out.WriteLine($"engaging {engaging / 120f:0} s, hull-down {hullDown / 120f:0} s, at z = {ai.Position.Z:0}, shots {ai.Stats.Shots}, hits {ai.Stats.Hits}");
        Assert.True(engaging > 120 * 10, "should have spent the fight engaging");
        Assert.True(hullDown > engaging / 2, "should engage hull-down behind the ridge most of the time");
        Assert.True(ai.Stats.Hits >= 3, "and still be able to hit the target over the crest");
    }

    [Fact]
    public void Ai_SeesAndAimsAtTheExposedTopOfAHullDownMech()
    {
        var f = HeightField.Create(300f, 2f).AddRidge(new Vector2(-60f, -150f), new Vector2(60f, -150f), 8f, 9f, 0.8f);
        f.UpdateBounds();
        var b = new BattleSim(new ArenaMap { Terrain = f }) { TrackOutcome = false };
        var ai = b.AddUnit("A", 0, MechChassis.Medium(), Vector3.Zero, 0f, Personality.Sniper);
        var target = b.AddUnit("T", 1, MechChassis.Medium(), new Vector3(0, 0, -170), MathF.PI);
        for (int i = 0; i < 60; i++) b.Step(H);
        var torso = target.Volume(MechSection.Torso).Center;
        Assert.False(b.Map.LineClear(ai.Volume(MechSection.Cockpit).Center, torso), "setup: torso centre should be behind the crest");
        var k = Assert.Contains(target, (System.Collections.Generic.IDictionary<BattleUnit, Contact>)ai.Ai!.Contacts);
        Assert.True(k.Visible);
        Assert.True(k.AimHeight > torso.Y - target.Position.Y + 0.5f, $"aims at {k.AimHeight:0.0} m, torso centre at {torso.Y - target.Position.Y:0.0} m");
    }

    /// <summary>Shots an AI lands on a light 160 m away, standing or running a tight circle (4 seeds x 40 s).</summary>
    /// <param name="coolant">Unlimited heat sinking, so only fire discipline (not the heat budget) limits the guns.</param>
    private static (int Shots, int Hits, int Shells) ShootAtLight(bool running, ChassisClass shooter = ChassisClass.Medium, bool coolant = false,
        float? twistMax = null)
    {
        int shots = 0, hits = 0, shellCount = 0;
        for (uint seed = 1; seed <= 4; seed++)
        {
            var (s, h, sh) = ShootAtLight(running, shooter, seed, coolant, twistMax);
            shots += s; hits += h; shellCount += sh;
        }
        return (shots, hits, shellCount);
    }

    private static (int Shots, int Hits, int Shells) ShootAtLight(bool running, ChassisClass shooter, uint seed, bool coolant, float? twistMax)
    {
        var b = new BattleSim(new ArenaMap(), seed) { TrackOutcome = false };
        var chassis = MechChassis.Create(shooter);
        if (coolant) chassis.HeatDissipation = 10f;
        if (twistMax is { } tm) chassis.TwistMax = tm;
        var ai = b.AddUnit("A", 0, chassis, Vector3.Zero, 0f, Personality.Balanced);
        var light = MechChassis.Light();
        var tough = MechDamage.Create(light);
        tough.Set(MechSection.Torso, tough.MaxArmor[(int)MechSection.Torso], 1e6f); // keep it alive to count hits
        var target = b.AddUnit("L", 1, light, new Vector3(0, 0, -160), 0f, damage: tough);
        // A wide circle flat out (0.81 rad/s, ~44 m), the light's full turn before it got more agile at speed.
        target.Input = running ? new MechInput { Throttle = 1f, Turn = 0.64f } : default;
        int shells = 0;
        for (int i = 0; i < 120 * 40; i++)
        {
            b.Step(H);
            foreach (var e in b.Events) if (e.Kind == BattleEventKind.ShellFired) shells++;
        }
        return (ai.Stats.Shots, ai.Stats.Hits, shells);
    }

    [Fact]
    public void Evasion_ARunningLightIsMuchHarderToHit()
    {
        var still = ShootAtLight(false);
        var running = ShootAtLight(true);
        float pStill = (float)still.Hits / still.Shots, pRunning = (float)running.Hits / Math.Max(1, running.Shots);
        _out.WriteLine($"standing light: {still.Hits}/{still.Shots} hit · running light: {running.Hits}/{running.Shots} hit");
        Assert.True(pRunning < 0.5f * pStill, $"running {pRunning:P0} vs standing {pStill:P0}");
    }

    [Fact]
    public void HeavyGuns_WaitForCleanShots()
    {
        // Heat sinking unlimited: since lasers burn, the heavy laser's heat alone throttles the siege cannon against a
        // standing light (14 vs 13 shells), which hid what this checks: holding fire on a crossing target. Likewise a
        // medium's twist range: the assault's narrow arc (1.15 rad) keeps an orbiting assault's guns off even a standing
        // light part of the time (36 -> 32 shells, running light unchanged at 22-23).
        var still = ShootAtLight(false, ChassisClass.Assault, coolant: true, twistMax: 1.75f);
        var running = ShootAtLight(true, ChassisClass.Assault, coolant: true, twistMax: 1.75f);
        _out.WriteLine($"assault vs standing light: {still.Hits}/{still.Shots} hits, {still.Shells} siege shells · vs running light: {running.Hits}/{running.Shots}, {running.Shells} shells");
        Assert.True(running.Shells < 0.7f * still.Shells, "the siege cannon should hold fire on a fast-crossing light");
    }
}
