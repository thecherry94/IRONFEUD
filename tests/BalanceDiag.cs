using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using Xunit;
using Xunit.Abstractions;
namespace IronFeud.Tests;
public class BalanceDiag
{
    private readonly ITestOutputHelper _o;
    public BalanceDiag(ITestOutputHelper o) => _o = o;
    [Fact]
    public void Print()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        var taken = new Dictionary<(MechModel, MechSection), float>();
        var lost = new Dictionary<(MechModel, MechSection), int>();
        var games = new Dictionary<MechModel, int>(); var dead = new Dictionary<MechModel, int>(); var legless = new Dictionary<MechModel, int>();
        var kills = new Dictionary<MechModel, float>(); var dealt = new Dictionary<MechModel, float>(); var crippledT = new Dictionary<MechModel, float>(); var aliveT = new Dictionary<MechModel, float>();
        var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
        for (uint seed = 1; seed <= 20; seed++)
        foreach (string map in new[] { "nml", "arena" })
        {
            var b = new BattleSim(map == "nml" ? ArenaMap.NoMansLand(seed) : ArenaMap.Arena(seed), seed * 13);
            var units = new List<(BattleUnit U, MechModel M)>();
            for (int team = 0; team < 2; team++)
            {
                float sign = team == 0 ? 1f : -1f;
                for (int i = 0; i < 4; i++)
                {
                    var model = (ChassisClass)i switch { ChassisClass.Light => seed % 2 == 1 ? MechModel.Sicklefoot : MechModel.Bodkin, ChassisClass.Medium => seed % 2 == 1 ? MechModel.Bascinet : MechModel.Brigandine, ChassisClass.Heavy => seed % 4 < 2 ? MechModel.Harrow : MechModel.Pavise, _ => MechModel.Barbican };
                    var u = b.AddUnit($"{team}-{i}", team, MechChassis.Create((ChassisClass)i, model), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
                    units.Add((u, model));
                }
            }
            var byUnit = units.ToDictionary(x => x.U, x => x.M);
            b.Damaged += (t, r, _, a) =>
            {
                var k = (byUnit[t], r.Applied); taken[k] = taken.GetValueOrDefault(k) + r.Amount;
                if (r.SectionDestroyed) lost[k] = lost.GetValueOrDefault(k) + 1;
                if (a != null && r.StatusAfter != MechStatus.Operational && r.SectionDestroyed) kills[byUnit[a]] = kills.GetValueOrDefault(byUnit[a]) + 1;
            };
            for (int i = 0; i < 300 * 120 && !b.Over; i++)
            {
                b.Step(1f / 120f);
                if (i % 12 == 0) foreach (var (u, m) in units) if (!u.IsOut)
                {
                    aliveT[m] = aliveT.GetValueOrDefault(m) + 0.1f;
                    if (u.Sim.Damage.IsDestroyed(MechSection.LegLeft) || u.Sim.Damage.IsDestroyed(MechSection.LegRight)) crippledT[m] = crippledT.GetValueOrDefault(m) + 0.1f;
                }
            }
            foreach (var (u, m) in units)
            {
                games[m] = games.GetValueOrDefault(m) + 1; if (u.IsOut) dead[m] = dead.GetValueOrDefault(m) + 1;
                if (u.Sim.Damage.Legless) legless[m] = legless.GetValueOrDefault(m) + 1;
                dealt[m] = dealt.GetValueOrDefault(m) + u.Stats.DamageDealt;
            }
        }
        foreach (var m in Enum.GetValues<MechModel>())
        {
            if (!games.ContainsKey(m)) continue;
            float g = games[m], tot = Enum.GetValues<MechSection>().Sum(s => taken.GetValueOrDefault((m, s)));
            string Share(params MechSection[] ss) => $"{100f * ss.Sum(s => taken.GetValueOrDefault((m, s))) / MathF.Max(1, tot):0}%";
            int Lost(params MechSection[] ss) => ss.Sum(s => lost.GetValueOrDefault((m, s)));
            _o.WriteLine($"{m,-10} games {g,3} kills {kills.GetValueOrDefault(m) / g:0.00} dealt {dealt[m] / g,4:0} taken {tot / g,4:0} dead {100f * dead.GetValueOrDefault(m) / g,3:0}% legless {100f * legless.GetValueOrDefault(m) / g,3:0}% crippled {100f * crippledT.GetValueOrDefault(m) / MathF.Max(1, aliveT.GetValueOrDefault(m)),3:0}% of its time | taken: torso {Share(MechSection.Torso, MechSection.TorsoLeft, MechSection.TorsoRight)} arms {Share(MechSection.ArmLeft, MechSection.ArmRight)} legs {Share(MechSection.LegLeft, MechSection.LegRight)} | lost/game: legs {Lost(MechSection.LegLeft, MechSection.LegRight) / g:0.00} arms {Lost(MechSection.ArmLeft, MechSection.ArmRight) / g:0.00} side torsos {Lost(MechSection.TorsoLeft, MechSection.TorsoRight) / g:0.00} cockpit {Lost(MechSection.Cockpit) / g:0.00}");
        }
    }

    /// <summary>How lights move while fighting: time at speed, how often they come about and why, where their damage lands.</summary>
    [Fact]
    public void Lights()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        float t = 0, slow = 0, mid = 0, fast = 0, about = 0, dealt = 0, rear = 0, takenSlow = 0, takenFast = 0, taken = 0, evadeT = 0;
        int turns = 0, games = 0, dead = 0; var why = new Dictionary<string, int>(); var acts = new Dictionary<AiAction, float>();
        var dists = new List<float>();
        var pos = new Dictionary<string, float>();
        var deaths = new Dictionary<string, int>(); var died = new HashSet<BattleUnit>();
        var charge = new Dictionary<string, float>();
        var visit = new Dictionary<BattleUnit, (float At, float Torso, float Bearing, BattleUnit T, bool Hunted)>(); var visits = new List<(float Len, string End, bool Hunted)>();
        var dmg = new Dictionary<string, float>();
        var slowWhy = new Dictionary<(string, string), float>(); var mapT = new Dictionary<string, float>();
        var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
        for (uint seed = 1; seed <= 20; seed++)
        foreach (string map in new[] { "nml", "arena" })
        {
            var b = new BattleSim(map == "nml" ? ArenaMap.NoMansLand(seed) : ArenaMap.Arena(seed), seed * 13);
            var lights = new List<BattleUnit>();
            for (int team = 0; team < 2; team++)
            {
                float sign = team == 0 ? 1f : -1f;
                for (int i = 0; i < 4; i++)
                {
                    var model = (ChassisClass)i switch { ChassisClass.Light => seed % 2 == 1 ? MechModel.Sicklefoot : MechModel.Bodkin, ChassisClass.Medium => seed % 2 == 1 ? MechModel.Bascinet : MechModel.Brigandine, ChassisClass.Heavy => seed % 4 < 2 ? MechModel.Harrow : MechModel.Pavise, _ => MechModel.Barbican };
                    var u = b.AddUnit($"{team}-{i}", team, MechChassis.Create((ChassisClass)i, model), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
                    if (i == 0) lights.Add(u);
                }
            }
            b.Damaged += (tg, r, _, a) =>
            {
                if (a != null && lights.Contains(a) && a.Ai is { } la) { string key = $"damage dealt in {la.Plan} ({r.Facing})"; dmg[key] = dmg.GetValueOrDefault(key) + r.Amount; }
                if (!lights.Contains(tg)) return;
                if (tg.IsOut && !died.Contains(tg) && tg.Ai is { } da)
                {
                    died.Add(tg);
                    int mates = b.Units.Count(e => e.Team == tg.Team && e != tg && !e.IsOut);
                    int watchers = b.Units.Count(e => e.Team != tg.Team && !e.IsOut && IronFeud.Logic.Core.MathUtil.PlanarDistance(e.Position, tg.Position) < 280f && MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(IronFeud.Logic.Core.MathUtil.Heading(tg.Position - e.Position) - IronFeud.Logic.Core.MathUtil.Heading(e.Sim.TorsoFacing))) < 0.45f);
                    float near = b.Units.Where(e => e.Team != tg.Team && !e.IsOut).Select(e => IronFeud.Logic.Core.MathUtil.PlanarDistance(e.Position, tg.Position)).DefaultIfEmpty(999).Min();
                    float mate = b.Units.Where(e => e.Team == tg.Team && e != tg && !e.IsOut).Select(e => IronFeud.Logic.Core.MathUtil.PlanarDistance(e.Position, tg.Position)).DefaultIfEmpty(999).Min();
                    float sp = MathF.Abs(tg.Sim.Locomotion.Body.V) / tg.Chassis.VMax;
                    void D(string k) => deaths[k] = deaths.GetValueOrDefault(k) + 1;
                    D($"plan {da.Action}/{da.Plan}"); D($"mates alive {mates}"); D($"watchers {Math.Min(watchers, 3)}"); D(near < 60 ? "nearest enemy <60 m" : near < 120 ? "nearest enemy 60-120 m" : near < 200 ? "nearest enemy 120-200 m" : "nearest enemy >200 m");
                    D(mate > 250 ? "nearest mate >250 m" : mate > 120 ? "nearest mate 120-250 m" : "nearest mate <120 m"); D(sp < 0.5f ? "speed <50%" : sp < 0.8f ? "speed 50-80%" : "speed >80%");
                    D($"killed by {a?.Chassis.Class.ToString() ?? "?"}"); D(b.Time < 30 ? "time <30 s" : b.Time < 60 ? "time 30-60 s" : "time >60 s");
                }
                float f = MathF.Abs(tg.Sim.Locomotion.Body.V) / tg.Chassis.VMax;
                taken += r.Amount; if (f < 0.5f) takenSlow += r.Amount; else if (f > 0.8f) takenFast += r.Amount;
            };
            var st = lights.ToDictionary(u => u, u => (About: false, Orbit: 0, Target: (BattleUnit?)null, Act: AiAction.Search, Evading: false, Since: 0f));
            for (int i = 0; i < 300 * 120 && !b.Over; i++)
            {
                b.Step(1f / 120f);
                foreach (var u in lights)
                {
                    if (u.IsOut || u.Ai is not { } ai) continue;
                    var s = st[u]; float now = i / 120f;
                    bool fighting = ai.Target != null && ai.Action is AiAction.Engage or AiAction.Flank;
                    acts[ai.Action] = acts.GetValueOrDefault(ai.Action) + 1f / 120f;
                    // what changed lately
                    if (ai.Orbit != s.Orbit || ai.Target != s.Target || ai.Action != s.Act || ai.Evading != s.Evading)
                    {
                        string cause = ai.Target != s.Target ? "target" : ai.Action != s.Act ? $"action {s.Act}->{ai.Action}" : ai.Evading != s.Evading ? "evade" : "orbit flip";
                        s = (s.About, ai.Orbit, ai.Target, ai.Action, ai.Evading, now); _last[u] = cause;
                    }
                    if (fighting)
                    {
                        var body = u.Sim.Locomotion.Body; float f = MathF.Abs(body.V) / u.Chassis.VMax;
                        t += 1f / 120f; if (f < 0.5f) slow += 1f / 120f; else if (f > 0.8f) fast += 1f / 120f; else mid += 1f / 120f;
                        if (ai.Evading) evadeT += 1f / 120f;
                        if (f < 0.5f)
                        {
                            var lo = u.Sim.Locomotion;
                            string c = MathF.Abs(u.Input.Throttle) < 0.6f ? (u.Input.Throttle < 0 ? "pilot: reverse" : MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(ai.DesiredHeading - body.Psi)) > 0.9f ? "pilot: throttled for a turn" : "pilot: throttled, on course")
                                : lo.TerrainSpeedFactor < 0.6f ? "terrain cap" : lo.HeatSpeedFactor < 0.8f ? "heat" : lo.SpeedFactor < 0.8f ? "leg damage" : body.Airborne ? "airborne" : u.Sim.Staggered ? "staggered" : u.Sim.Shutdown ? "shutdown" : lo.TerrainSpeedFactor * lo.HeatSpeedFactor * lo.SpeedFactor < 0.75f ? $"caps together (terrain {lo.TerrainSpeedFactor:0.0} heat {lo.HeatSpeedFactor:0.0} legs {lo.SpeedFactor:0.0})" : body.Acc > 4f ? "accelerating" : "other";
                            slowWhy[(map, c)] = slowWhy.GetValueOrDefault((map, c)) + 1f / 120f;
                        }
                        mapT[map] = mapT.GetValueOrDefault(map) + 1f / 120f;
                        {
                            var tg = ai.Target!; float dd = IronFeud.Logic.Core.MathUtil.PlanarDistance(u.Position, tg.Position);
                            float reachW = 0f; foreach (var mo in u.Sim.Weapons.Mounts) if (!mo.Offline) reachW = MathF.Max(reachW, mo.Spec.OptimalRange);
                            bool inRange = dd <= reachW, behind = HitFacing.Classify(tg.Sim.TorsoFacing, tg.Position - u.Position) == Facing.Rear, hunted = tg.Ai?.Target == u;
                            string cls = tg.Chassis.Class.ToString();
                            void Add(string key) => pos[key] = pos.GetValueOrDefault(key) + 1f / 120f;
                            Add("target " + cls); if (inRange) Add("in optimal range"); if (behind) Add("behind it"); if (behind && inRange) Add("behind and in range"); if (hunted) Add("it targets me"); if (!hunted && behind) Add("behind, not its target"); if (!hunted) Add("not its target");
                            int hunters = 0; foreach (var e in b.Units) if (e.Team != u.Team && !e.IsOut && e.Ai?.Target == u) hunters++;
                            Add($"hunted by {Math.Min(hunters, 3)}");
                            {
                                float torso = IronFeud.Logic.Core.MathUtil.Heading(tg.Sim.TorsoFacing), bearing = IronFeud.Logic.Core.MathUtil.Heading(u.Position - tg.Position);
                                if (behind && !visit.ContainsKey(u)) visit[u] = (now, torso, bearing, tg, hunted);
                                else if (visit.TryGetValue(u, out var v) && (!behind || v.T != tg))
                                {
                                    float turned = MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(torso - v.Torso)), moved = MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(bearing - v.Bearing));
                                    string end = v.T != tg ? "light changed target" : turned > 1.5f * moved ? "target turned on it" : moved > 1.5f * turned ? "light ran out of the arc" : "both";
                                    visits.Add((now - v.At, end, v.Hunted)); visit.Remove(u);
                                }
                            }
                            {
                                // A charge: closing fast on an enemy that has its torso on me, inside 200 m.
                                var bd = u.Sim.Locomotion.Body; Vector3 to = tg.Position - u.Position; to.Y = 0; float dist2 = to.Length();
                                float closing = Vector3.Dot(IronFeud.Logic.Core.MathUtil.Forward(bd.Psi) * bd.V, to / MathF.Max(1f, dist2));
                                bool onMe = MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(IronFeud.Logic.Core.MathUtil.Heading(u.Position - tg.Position) - IronFeud.Logic.Core.MathUtil.Heading(tg.Sim.TorsoFacing))) < 0.45f;
                                if (closing > 0.6f * u.Chassis.VMax && onMe && dist2 < 200f)
                                {
                                    int mates = b.Units.Count(e => e.Team == u.Team && e != u && !e.IsOut);
                                    string key = $"{ai.Action}/{ai.Plan}{(ai.VaultArmed ? " vault" : "")}{(ai.Jump != JumpPlan.None ? " jump:" + ai.Jump : "")}{(ai.Spotting ? " spotting" : "")}{(mates == 0 ? " last one" : "")}{(u.Chassis.Model == MechModel.Sicklefoot ? " flamer" : "")} vs {tg.Chassis.Class}";
                                    charge[key] = charge.GetValueOrDefault(key) + 1f / 120f;
                                }
                            }
                            Add($"plan {ai.Plan}"); if (behind) Add($"plan {ai.Plan}, behind"); if (hunted) Add($"plan {ai.Plan}, it targets me");
                            float ar = MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(IronFeud.Logic.Core.MathUtil.Heading(-tg.Sim.TorsoFacing) - IronFeud.Logic.Core.MathUtil.Heading(u.Position - tg.Position)));
                            if (ai.Plan == AiPilot.LightPlan.Strike) Add($"strike, angle to its back {(ar < 0.6f ? "0-0.6" : ar < 1.2f ? "0.6-1.2" : ar < 2f ? "1.2-2" : "2-3.1")}");
                        }
                        float err = MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(ai.DesiredHeading - body.Psi));
                        if (err > 1.2f) about += 1f / 120f;
                        bool ab = err > 1.2f;
                        if (ab && !s.About) { turns++; string c = now - s.Since < 1.5f ? _last.GetValueOrDefault(u, "?") : "steering"; why[c] = why.GetValueOrDefault(c) + 1; }
                        s.About = ab;
                        if (i % 60 == 0) dists.Add(IronFeud.Logic.Core.MathUtil.PlanarDistance(u.Position, ai.Target!.Position));
                    }
                    st[u] = s;
                }
            }
            foreach (var u in lights) { games++; if (u.IsOut) dead++; dealt += u.Stats.DamageDealt; rear += u.Stats.RearDamage; }
        }
        dists.Sort();
        _o.WriteLine($"  {string.Join(", ", dmg.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value / games:0}"))}");
        _o.WriteLine($"  visits to a rear arc: {visits.Count / (float)games:0.0}/game, mean {visits.Select(v => v.Len).DefaultIfEmpty(0).Average():0.0} s, already its target on entry {100f * visits.Count(v => v.Hunted) / MathF.Max(1, visits.Count):0}%; ended by: {string.Join(", ", visits.GroupBy(v => v.End).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()} (mean {g.Average(v => v.Len):0.0} s)"))}");
        _o.WriteLine($"  charging a target that watches it: {charge.Values.Sum() / games:0.0} s/game: {string.Join(", ", charge.OrderByDescending(x => x.Value).Take(14).Select(x => $"{x.Key} {x.Value / games:0.0}"))}");
        _o.WriteLine($"  light deaths ({died.Count}): {string.Join(", ", deaths.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}"))}");
        _o.WriteLine($"  position: {string.Join(", ", pos.OrderBy(x => x.Key).Select(x => $"{x.Key} {100 * x.Value / t:0}%"))}");
        foreach (var m in mapT.Keys) _o.WriteLine($"  slow on {m} ({mapT[m] / 40:0} s/game): {string.Join(", ", slowWhy.Where(x => x.Key.Item1 == m).OrderByDescending(x => x.Value).Select(x => $"{x.Key.Item2} {100 * x.Value / mapT[m]:0}%"))}");
        _o.WriteLine($"lights: {games} games, dead {100f * dead / games:0}%, fighting {t / games:0} s/game; speed <50% {100 * slow / t:0}%  50-80% {100 * mid / t:0}%  >80% {100 * fast / t:0}%; coming about (>1.2 rad off course) {100 * about / t:0}% of the time, {turns / (t / 60f):0.0} times a minute; evading {100 * evadeT / t:0}%");
        _o.WriteLine($"  why: {string.Join(", ", why.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"))}");
        _o.WriteLine($"  time by action: {string.Join(", ", acts.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value / games:0} s"))}");
        _o.WriteLine($"  dealt {dealt / games:0}/game, {100 * rear / MathF.Max(1, dealt):0}% from behind; taken {taken / games:0}/game: {100 * takenSlow / taken:0}% while below half speed, {100 * takenFast / taken:0}% above 80%");
        _o.WriteLine($"  distance to target: p10 {dists[dists.Count / 10]:0} median {dists[dists.Count / 2]:0} p90 {dists[dists.Count * 9 / 10]:0} m");
    }
    [Fact]
    public void LightTrace()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        uint seed = uint.Parse(Environment.GetEnvironmentVariable("IRONFEUD_SEED") ?? "1");
        var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
        var b = new BattleSim(Environment.GetEnvironmentVariable("IRONFEUD_MAP") == "arena" ? ArenaMap.Arena(seed) : ArenaMap.NoMansLand(seed), seed * 13);
        BattleUnit light = null!;
        for (int team = 0; team < 2; team++)
        {
            float sign = team == 0 ? 1f : -1f;
            for (int i = 0; i < 4; i++)
            {
                var model = (ChassisClass)i switch { ChassisClass.Light => seed % 2 == 1 ? MechModel.Sicklefoot : MechModel.Bodkin, ChassisClass.Medium => seed % 2 == 1 ? MechModel.Bascinet : MechModel.Brigandine, ChassisClass.Heavy => seed % 4 < 2 ? MechModel.Harrow : MechModel.Pavise, _ => MechModel.Barbican };
                var u = b.AddUnit($"{team}-{(ChassisClass)i}", team, MechChassis.Create((ChassisClass)i, model), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
                if (i == 0 && team == 0) light = u;
            }
        }
        float hit = 0; b.Damaged += (tg, r, _, a) => { if (tg == light) hit += r.Amount; };
        for (int i = 0; i < 300 * 120 && !b.Over && !light.IsOut; i++)
        {
            b.Step(1f / 120f);
            if (i % 180 != 0) continue;
            var ai = light.Ai!; var tg = ai.Target; var body = light.Sim.Locomotion.Body;
            string tgs = "-";
            if (tg != null)
            {
                float here = IronFeud.Logic.Core.MathUtil.Heading(light.Position - tg.Position);
                float toRear = IronFeud.Logic.Core.MathUtil.WrapAngle(IronFeud.Logic.Core.MathUtil.Heading(-tg.Sim.TorsoFacing) - here);
                tgs = $"{tg.Name,-10} d {IronFeud.Logic.Core.MathUtil.PlanarDistance(light.Position, tg.Position),3:0} toRear {toRear,5:0.0} {(tg.Ai?.Target == light ? "hunts me" : "busy    ")}";
            }
            int hunters = b.Units.Count(e => e.Team != light.Team && !e.IsOut && e.Ai?.Target == light);
            float mate = b.Units.Where(e => e.Team == light.Team && e != light && !e.IsOut).Select(e => IronFeud.Logic.Core.MathUtil.PlanarDistance(e.Position, light.Position)).DefaultIfEmpty(0).Min();
            _o.WriteLine($"{i / 120f,5:0.0}s {ai.Action,-7} {ai.Plan,-8}{(ai.Evading ? " ev" : "   ")} v {100 * body.V / light.Chassis.VMax,3:0}% pos ({light.Position.X,4:0},{light.Position.Z,4:0}) orbit {ai.Orbit,2} tgt {tgs} hunters {hunters} mate {mate,3:0} m hp {100 * light.Sim.Damage.Fraction(MechSection.Torso),3:0}% took {hit,3:0}");
            hit = 0;
        }
    }
    /// <summary>
    /// Plays a bookmarked watch battle again (B in the game writes bookmarks.log) and traces the bookmarked mech from
    /// 20 s before the moment to 10 s after it. IRONFEUD_BOOKMARK picks the entry (default: the last one).
    /// </summary>
    [Fact]
    public void Bookmark()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        string dir = AppContext.BaseDirectory;
        while (!System.IO.File.Exists(System.IO.Path.Combine(dir, "IRONFEUD.sln"))) dir = System.IO.Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("project folder not found");
        string path = System.IO.Path.Combine(dir, "bookmarks.log");
        if (!System.IO.File.Exists(path)) { _o.WriteLine("no bookmarks.log: press B in a watch match first"); return; }
        var lines = System.IO.File.ReadAllLines(path).Where(l => l.Trim().Length > 0).ToArray();
        string? pick = Environment.GetEnvironmentVariable("IRONFEUD_BOOKMARK");
        string line = pick == null ? lines[^1] : lines.First(l => l.StartsWith(pick + " "));
        var mark = IronFeud.Logic.Battle.Bookmark.Parse(line);
        _o.WriteLine(line);
        _o.WriteLine("watch it: " + mark.Command);
        var b = mark.Battle();
        var unit = b.Units.First(u => u.Name == mark.Unit);
        float hit = 0; b.Damaged += (tg, r, _, a) => { if (tg == unit) hit += r.Amount; };
        float from = MathF.Max(0f, mark.Time - 20f), to = mark.Time + 10f;
        for (int i = 0; b.Time < to && !b.Over; i++)
        {
            b.Step(1f / 120f);
            if (MathF.Abs(b.Time - mark.Time) < 0.5f / 120f)
            {
                float off = MathF.Sqrt(MathF.Pow(unit.Position.X - mark.X, 2) + MathF.Pow(unit.Position.Z - mark.Z, 2));
                _o.WriteLine(off < 0.5f ? $"--- the bookmark ({mark.Time:0.0} s): the replay matches the watched battle ---"
                    : $"--- the bookmark ({mark.Time:0.0} s): REPLAY DIFFERS by {off:0} m from what was watched; do not trust this trace ---");
            }
            if (b.Time < from || i % 60 != 0) continue;
            var body = unit.Sim.Locomotion.Body;
            string state = unit.IsOut ? "OUT" : "player";
            if (unit.Ai is { } ai && !unit.IsOut)
            {
                string Seen(BattleUnit e) => ai.Contacts.TryGetValue(e, out var k) ? k.Visible ? "seen" : $"unseen {b.Time - k.LastSeen:0.0}s" : "unknown";
                string tgs = ai.Target is { } tg ? $"{tg.Name} {IronFeud.Logic.Core.MathUtil.PlanarDistance(unit.Position, tg.Position):0} m {Seen(tg)}{(tg.Ai?.Target == unit ? ", hunts me" : "")}" : "-";
                string guns = ai.FireTarget is { } ft ? $" guns on {ft.Name}" : "";
                state = $"{ai.Action,-7} {(ai.Plan != AiPilot.LightPlan.None ? ai.Plan.ToString() : ""),-8}{(ai.Evading ? "ev " : "   ")}tgt {tgs}{guns}";
            }
            int hunters = b.Units.Count(e => e.Team != unit.Team && !e.IsOut && e.Ai?.Target == unit);
            _o.WriteLine($"{b.Time,6:0.0}s v {100 * body.V / unit.Chassis.VMax,4:0}% heat {unit.Sim.Weapons.Heat,4:0.00} pos ({unit.Position.X,4:0},{unit.Position.Z,4:0}) {state} | hunters {hunters} hp {100 * unit.Sim.Damage.Fraction(MechSection.Torso),3:0}% took {hit,3:0}");
            hit = 0;
        }
    }
    /// <summary>Lance against lance, one side's light with the doctrine under test, the other's without: who wins, what the lights do.</summary>
    [Fact]
    public void LightDoctrineDuel()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
        int seeds = int.Parse(Environment.GetEnvironmentVariable("IRONFEUD_SEEDS") ?? "20");
        var sets = new (string Name, AiPilot.LightDoctrine D)[] { ("all", AiPilot.LightDoctrine.All), ("loiter", AiPilot.LightDoctrine.Loiter), ("break off", AiPilot.LightDoctrine.BreakOff), ("standoff", AiPilot.LightDoctrine.Standoff), ("targeting", AiPilot.LightDoctrine.Targeting), ("no parking", AiPilot.LightDoctrine.NoParking), ("all but loiter", AiPilot.LightDoctrine.All & ~AiPilot.LightDoctrine.Loiter), ("leg rear", AiPilot.LightDoctrine.All), ("round first", AiPilot.LightDoctrine.All) };
        var without = new Dictionary<string, AiPilot.LightDoctrine> { ["leg rear"] = AiPilot.LightDoctrine.LegRear, ["round first"] = AiPilot.LightDoctrine.RoundFirst };
        string only = Environment.GetEnvironmentVariable("IRONFEUD_SET") ?? "";
        foreach (var (name, doctrine) in sets)
        {
            if (only != "" && only != name) continue;
            int wins = 0, losses = 0, n = 0; var stat = new float[2, 5]; // dealt, rear, alive, kills, time alive
            for (uint seed = 1; seed <= seeds; seed++)
            foreach (string map in new[] { "nml", "arena" })
            foreach (int newTeam in new[] { 0, 1 })
            {
                var b = new BattleSim(map == "nml" ? ArenaMap.NoMansLand(seed) : ArenaMap.Arena(seed), seed * 13);
                var lights = new BattleUnit[2];
                for (int team = 0; team < 2; team++)
                {
                    float sign = team == 0 ? 1f : -1f;
                    for (int i = 0; i < 4; i++)
                    {
                        var model = (ChassisClass)i switch { ChassisClass.Light => seed % 2 == 1 ? MechModel.Sicklefoot : MechModel.Bodkin, ChassisClass.Medium => seed % 2 == 1 ? MechModel.Bascinet : MechModel.Brigandine, ChassisClass.Heavy => seed % 4 < 2 ? MechModel.Harrow : MechModel.Pavise, _ => MechModel.Barbican };
                        var u = b.AddUnit($"{team}-{i}", team, MechChassis.Create((ChassisClass)i, model), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
                        if (i == 0) { lights[team] = u; u.Ai!.Doctrine = team == newTeam ? doctrine : without.TryGetValue(name, out var flag) ? AiPilot.LightDoctrine.All & ~flag : AiPilot.LightDoctrine.None; }
                    }
                }
                var kills = new float[2];
                b.Damaged += (t, r, _, a) => { if (a != null && r.SectionDestroyed && r.StatusAfter != MechStatus.Operational) for (int k = 0; k < 2; k++) if (a == lights[k]) kills[k]++; };
                var alive = new float[2];
                for (int i = 0; i < 300 * 120 && !b.Over; i++) { b.Step(1f / 120f); for (int k = 0; k < 2; k++) if (!lights[k].IsOut) alive[k] += 1f / 120f; }
                int left0 = b.Units.Count(u => u.Team == newTeam && !u.IsOut), left1 = b.Units.Count(u => u.Team != newTeam && !u.IsOut);
                n++; if (left0 > 0 && left1 == 0) wins++; else if (left1 > 0 && left0 == 0) losses++;
                for (int k = 0; k < 2; k++)
                {
                    int w = k == newTeam ? 0 : 1; var u = lights[k];
                    stat[w, 0] += u.Stats.DamageDealt; stat[w, 1] += u.Stats.RearDamage; stat[w, 2] += u.IsOut ? 0 : 1; stat[w, 3] += kills[k]; stat[w, 4] += alive[k];
                }
            }
            string Row(int w) => $"dealt {stat[w, 0] / n,4:0} ({100 * stat[w, 1] / MathF.Max(1, stat[w, 0]),2:0}% rear) survived {100 * stat[w, 2] / n,3:0}% kills {stat[w, 3] / n:0.00} alive {stat[w, 4] / n,3:0} s";
            _o.WriteLine($"{name,-15} lance wins {wins,3} / loses {losses,3} of {n} | new light: {Row(0)} | old light: {Row(1)}");
        }
    }
    /// <summary>Lance against lance: one side's pilots hold their target (margin), the other's re-pick freely.</summary>
    [Fact]
    public void FocusDuel()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
        int seeds = int.Parse(Environment.GetEnvironmentVariable("IRONFEUD_SEEDS") ?? "20");
        foreach (float margin in (Environment.GetEnvironmentVariable("IRONFEUD_MARGINS") ?? "0.5").Split(',').Select(float.Parse))
        {
            int wins = 0, losses = 0, n = 0; var sw = new float[2, 4]; var alive = new float[2, 4]; var dealt = new float[2, 4]; var rear = new float[2, 4]; var surv = new float[2, 4]; var calls = new float[2]; float secs = 0; var reasons = new Dictionary<(int, string), int>();
            for (uint seed = 1; seed <= seeds; seed++)
            foreach (string map in new[] { "nml", "arena" })
            foreach (int newTeam in new[] { 0, 1 })
            {
                var b = new BattleSim(map == "nml" ? ArenaMap.NoMansLand(seed) : ArenaMap.Arena(seed), seed * 13);
                for (int team = 0; team < 2; team++)
                {
                    float sign = team == 0 ? 1f : -1f;
                    for (int i = 0; i < 4; i++)
                    {
                        var model = (ChassisClass)i switch { ChassisClass.Light => seed % 2 == 1 ? MechModel.Sicklefoot : MechModel.Bodkin, ChassisClass.Medium => seed % 2 == 1 ? MechModel.Bascinet : MechModel.Brigandine, ChassisClass.Heavy => seed % 4 < 2 ? MechModel.Harrow : MechModel.Pavise, _ => MechModel.Barbican };
                        var u = b.AddUnit($"{team}-{i}", team, MechChassis.Create((ChassisClass)i, model), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
                        u.Ai!.TargetMargin = team == newTeam ? margin : 0f;
                    }
                }
                b.FocusMargin[newTeam] = margin > 0 ? BattleSim.DefaultFocusMargin : 0f; b.FocusMargin[1 - newTeam] = 0f;
                for (int i = 0; i < 300 * 120 && !b.Over; i++) { b.Step(1f / 120f); foreach (var u in b.Units) if (!u.IsOut) alive[u.Team == newTeam ? 0 : 1, (int)u.Chassis.Class] += 1f / 120f; }
                int left0 = b.Units.Count(u => u.Team == newTeam && !u.IsOut), left1 = b.Units.Count(u => u.Team != newTeam && !u.IsOut);
                n++; if (left0 > 0 && left1 == 0) wins++; else if (left1 > 0 && left0 == 0) losses++;
                calls[0] += b.FocusChanges.GetValueOrDefault(newTeam); calls[1] += b.FocusChanges.GetValueOrDefault(1 - newTeam); secs += b.Time;
                foreach (var u in b.Units) foreach (var (r, c) in u.Ai!.SwitchReasons) { var key = (u.Team == newTeam ? 0 : 1, r); reasons[key] = reasons.GetValueOrDefault(key) + c; }
                foreach (var u in b.Units) { int w = u.Team == newTeam ? 0 : 1, c = (int)u.Chassis.Class; sw[w, c] += u.Ai!.TargetSwitches; dealt[w, c] += u.Stats.DamageDealt; rear[w, c] += u.Stats.RearDamage; surv[w, c] += u.IsOut ? 0 : 1; }
            }
            _o.WriteLine($"margin {margin}: lance wins {wins} / loses {losses} of {n}; focus calls changed {60 * calls[0] / secs:0.0}/min (focused) vs {60 * calls[1] / secs:0.0}/min (free)");
            for (int w = 0; w < 2; w++) _o.WriteLine($"  {(w == 0 ? "focused" : "free   ")} switched because: " + string.Join(", ", reasons.Where(x => x.Key.Item1 == w).OrderByDescending(x => x.Value).Select(x => $"{x.Key.Item2} {x.Value}")));
            for (int w = 0; w < 2; w++) _o.WriteLine($"  {(w == 0 ? "focused" : "free   ")}: " + string.Join(" | ", Enumerable.Range(0, 4).Select(c => $"{(ChassisClass)c} {60f * sw[w, c] / MathF.Max(1, alive[w, c]),4:0.0} switches/min, dealt {dealt[w, c] / n,3:0} ({100 * rear[w, c] / MathF.Max(1, dealt[w, c]),2:0}% rear), survived {100 * surv[w, c] / n,2:0}%")));
        }
    }
    /// <summary>What each class does in a lance battle: where its time goes, how it stands to its target, how it dies.</summary>
    [Fact]
    public void Classes()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
        var t = new Dictionary<(ChassisClass, string), float>(); var alive = new float[4]; var deaths = new Dictionary<(ChassisClass, string), int>(); var died = new int[4];
        var dist = new List<float>[] { new(), new(), new(), new() };
        float W(Vector3 from, BattleUnit e) => MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(IronFeud.Logic.Core.MathUtil.Heading(from - e.Position) - IronFeud.Logic.Core.MathUtil.Heading(e.Sim.TorsoFacing)));
        for (uint seed = 1; seed <= 20; seed++)
        foreach (string map in new[] { "nml", "arena" })
        {
            var b = new BattleSim(map == "nml" ? ArenaMap.NoMansLand(seed) : ArenaMap.Arena(seed), seed * 13);
            for (int team = 0; team < 2; team++)
            {
                float sign = team == 0 ? 1f : -1f;
                for (int i = 0; i < 4; i++)
                {
                    var model = (ChassisClass)i switch { ChassisClass.Light => seed % 2 == 1 ? MechModel.Sicklefoot : MechModel.Bodkin, ChassisClass.Medium => seed % 2 == 1 ? MechModel.Bascinet : MechModel.Brigandine, ChassisClass.Heavy => seed % 4 < 2 ? MechModel.Harrow : MechModel.Pavise, _ => MechModel.Barbican };
                    b.AddUnit($"{team}-{i}", team, MechChassis.Create((ChassisClass)i, model), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
                }
            }
            var gone = new HashSet<BattleUnit>();
            b.Damaged += (tg, r, _, a) =>
            {
                if (!tg.IsOut || !gone.Add(tg)) return;
                var c = tg.Chassis.Class; died[(int)c]++;
                void D(string k) => deaths[(c, k)] = deaths.GetValueOrDefault((c, k)) + 1;
                int mates = b.Units.Count(e => e.Team == tg.Team && e != tg && !e.IsOut);
                int watchers = b.Units.Count(e => e.Team != tg.Team && !e.IsOut && IronFeud.Logic.Core.MathUtil.PlanarDistance(e.Position, tg.Position) < 320f && W(tg.Position, e) < 0.45f);
                float mate = b.Units.Where(e => e.Team == tg.Team && e != tg && !e.IsOut).Select(e => IronFeud.Logic.Core.MathUtil.PlanarDistance(e.Position, tg.Position)).DefaultIfEmpty(999).Min();
                D($"mates alive {mates}"); D($"watchers {Math.Min(watchers, 3)}"); D(mate > 250 ? "nearest mate >250 m" : mate > 120 ? "nearest mate 120-250 m" : "nearest mate <120 m");
                D($"doing {tg.Ai!.Action}"); D($"killed by {a?.Chassis.Class.ToString() ?? "?"}"); D(r.Facing == Facing.Rear ? "from behind" : "from front or side"); D(r.Applied == MechSection.Cockpit ? "cockpit" : r.Applied is MechSection.LegLeft or MechSection.LegRight ? "legs" : "torso");
            };
            for (int i = 0; i < 300 * 120 && !b.Over; i++)
            {
                b.Step(1f / 120f);
                if (i % 12 != 0) continue;
                foreach (var u in b.Units)
                {
                    if (u.IsOut || u.Ai is not { } ai) continue;
                    var c = u.Chassis.Class; alive[(int)c] += 0.1f;
                    void A(string k) => t[(c, k)] = t.GetValueOrDefault((c, k)) + 0.1f;
                    A($"action {ai.Action}");
                    float v = MathF.Abs(u.Sim.Locomotion.Body.V) / u.Chassis.VMax;
                    A(v < 0.05f ? "speed: standing" : v < 0.5f ? "speed: slow" : "speed: fast");
                    int watchers = b.Units.Count(e => e.Team != u.Team && !e.IsOut && IronFeud.Logic.Core.MathUtil.PlanarDistance(e.Position, u.Position) < 320f && W(u.Position, e) < 0.45f);
                    A($"watched by {Math.Min(watchers, 3)}");
                    float mate = b.Units.Where(e => e.Team == u.Team && e != u && !e.IsOut).Select(e => IronFeud.Logic.Core.MathUtil.PlanarDistance(e.Position, u.Position)).DefaultIfEmpty(-1).Min();
                    if (mate >= 0) A(mate > 250 ? "nearest mate >250 m" : mate > 120 ? "nearest mate 120-250 m" : "nearest mate <120 m");
                    if (ai.Target is { } tg && ai.Contacts.TryGetValue(tg, out var k))
                    {
                        float d = IronFeud.Logic.Core.MathUtil.PlanarDistance(u.Position, tg.Position); dist[(int)c].Add(d);
                        float best = 0f, longest = 0f; foreach (var mo in u.Sim.Weapons.Mounts) if (!mo.Offline) { best = MathF.Max(best, mo.Spec.OptimalRange); longest = MathF.Max(longest, mo.Spec.Range); }
                        int inOpt = 0, n = 0; foreach (var mo in u.Sim.Weapons.Mounts) if (!mo.Offline) { n++; if (d <= mo.Spec.OptimalRange) inOpt++; }
                        A("has target"); if (k.Visible) A("target in sight"); if (ai.FireTarget != null) A("guns on another");
                        A(n == 0 ? "weapons in best range: none left" : inOpt == n ? "weapons in best range: all" : inOpt == 0 ? "weapons in best range: none" : "weapons in best range: some");
                        if (d > longest) A("target beyond every gun");
                        if (tg.Ai?.Target == u) A("target targets me");
                        if (ai.HoldingFire) A("holding fire");
                    }
                }
            }
        }
        for (int c = 0; c < 4; c++)
        {
            var cls = (ChassisClass)c; dist[c].Sort();
            _o.WriteLine($"{cls}: alive {alive[c] / 80f:0} s/game; distance to target p10 {dist[c][dist[c].Count / 10]:0} median {dist[c][dist[c].Count / 2]:0} p90 {dist[c][dist[c].Count * 9 / 10]:0} m");
            _o.WriteLine("   time: " + string.Join(", ", t.Where(x => x.Key.Item1 == cls).OrderBy(x => x.Key.Item2).Select(x => $"{x.Key.Item2} {100 * x.Value / alive[c]:0}%")));
            _o.WriteLine($"   deaths ({died[c]}): " + string.Join(", ", deaths.Where(x => x.Key.Item1 == cls).OrderBy(x => x.Key.Item2).Select(x => $"{x.Key.Item2} {x.Value}")));
        }
    }
    /// <summary>Why a class does not see its target: who is hiding from whom, how far, and what it does about it.</summary>
    [Fact]
    public void Sight()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        var cls = Enum.Parse<ChassisClass>(Environment.GetEnvironmentVariable("IRONFEUD_CLASS") ?? "Assault");
        var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
        var t = new Dictionary<(string, string), float>(); var tot = new Dictionary<string, float>();
        var blind = new List<float>(); var runs = new Dictionary<BattleUnit, float>();
        for (uint seed = 1; seed <= 20; seed++)
        foreach (string map in new[] { "nml", "arena" })
        {
            var b = new BattleSim(map == "nml" ? ArenaMap.NoMansLand(seed) : ArenaMap.Arena(seed), seed * 13);
            for (int team = 0; team < 2; team++)
            {
                float sign = team == 0 ? 1f : -1f;
                for (int i = 0; i < 4; i++)
                {
                    var model = (ChassisClass)i switch { ChassisClass.Light => seed % 2 == 1 ? MechModel.Sicklefoot : MechModel.Bodkin, ChassisClass.Medium => seed % 2 == 1 ? MechModel.Bascinet : MechModel.Brigandine, ChassisClass.Heavy => seed % 4 < 2 ? MechModel.Harrow : MechModel.Pavise, _ => MechModel.Barbican };
                    b.AddUnit($"{team}-{i}", team, MechChassis.Create((ChassisClass)i, model), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
                }
            }
            for (int i = 0; i < 300 * 120 && !b.Over; i++)
            {
                b.Step(1f / 120f);
                if (i % 12 != 0) continue;
                foreach (var u in b.Units)
                {
                    if (u.IsOut || u.Chassis.Class != cls || u.Ai is not { } ai) continue;
                    tot[map] = tot.GetValueOrDefault(map) + 0.1f;
                    void A(string k) => t[(map, k)] = t.GetValueOrDefault((map, k)) + 0.1f;
                    int seen = ai.Contacts.Count(c => !c.Key.IsOut && c.Value.Visible);
                    A(seen == 0 ? "sees: nobody" : seen == 1 ? "sees: one enemy" : "sees: two or more");
                    if (ai.Target is not { } tg || !ai.Contacts.TryGetValue(tg, out var k)) { A("no target"); continue; }
                    if (k.Visible) { A("target in sight"); if (runs.Remove(u, out float since)) blind.Add(b.Time - since); continue; }
                    runs.TryAdd(u, b.Time);
                    A("target NOT in sight");
                    float d = IronFeud.Logic.Core.MathUtil.PlanarDistance(u.Position, tg.Position);
                    float sig = b.SignatureOf(tg, u.Team);
                    Vector3 eye = u.Volume(MechSection.Cockpit).Center;
                    bool tooFar = d >= AiPilot.SensorRange * u.Sim.SensorQuality * sig;
                    // Would standing up straight on flat ground here see it? Raise the eye: is it the ground right in front of me (I am in a hole) or something near the target?
                    Vector3 aim = tg.Position + Vector3.UnitY * k.AimHeight;
                    bool fromAbove = b.Map.LineClear(eye + Vector3.UnitY * 6f, aim), topOfIt = b.Map.LineClear(eye, tg.Position + Vector3.UnitY * (k.EyeHeight + 1f));
                    A(tooFar ? "  why: beyond sensor range (signature)" : fromAbove ? "  why: my own ground (6 m higher would see it)" : topOfIt ? "  why: it is hull-down (I see over its top)" : "  why: solid cover between us");
                    A(d < 150 ? "  at <150 m" : d < 300 ? "  at 150-300 m" : "  at >300 m");
                    A($"  doing {ai.Action}"); A(MathF.Abs(u.Sim.Locomotion.Body.V) < 0.05f * u.Chassis.VMax ? "  standing" : "  moving");
                    A(seen > 0 ? "  but sees another enemy" : "  and sees nobody");
                    if (ai.FireTarget != null) A("  guns on another");
                    A(b.TeamFocus.GetValueOrDefault(u.Team) == tg ? "  target is the lance's call" : "  target is its own pick");
                    A(b.Time - k.LastSeen < 2.5f ? "  seen <2.5 s ago" : b.Time - k.LastSeen < 8f ? "  seen 2.5-8 s ago" : "  seen >8 s ago");
                }
            }
        }
        foreach (string map in tot.Keys)
            _o.WriteLine($"{cls} on {map}: " + string.Join(", ", t.Where(x => x.Key.Item1 == map).OrderBy(x => x.Key.Item2.StartsWith("  ") ? 1 : 0).ThenByDescending(x => x.Value).Select(x => $"{x.Key.Item2.Trim()} {100 * x.Value / tot[map]:0}%")));
        blind.Sort();
        if (blind.Count > 0) _o.WriteLine($"  stretches without sight of the target: {blind.Count}, median {blind[blind.Count / 2]:0.0} s, p90 {blind[blind.Count * 9 / 10]:0.0} s, total {blind.Sum() / 80f:0} s/game");
    }
    /// <summary>
    /// The A/B test for an AI change: lance against lance, one side with the change and one without, both spawn sides,
    /// both maps, battles in parallel. 80 games resolve nothing smaller than about ±9 wins; use IRONFEUD_SEEDS=80 (320
    /// games, ±18) before deciding. IRONFEUD_AB picks the change (see <see cref="Changes"/>).
    /// </summary>
    [Fact]
    public void Ab()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        int seeds = int.Parse(Environment.GetEnvironmentVariable("IRONFEUD_SEEDS") ?? "80");
        foreach (string name in (Environment.GetEnvironmentVariable("IRONFEUD_AB") ?? "nothing").Split(','))
        {
            var (with, without) = Changes[name];
            foreach (var m in Enum.GetValues<MechModel>()) MechChassis.Create(MechChassis.NativeClass(m), m); // warm the hit-data cache before going parallel
            var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
            var games = (from seed in Enumerable.Range(1, seeds) from map in new[] { "nml", "arena" } from side in new[] { 0, 1 } select (Seed: (uint)seed, Map: map, Side: side)).ToArray();
            int wins = 0, losses = 0; var stat = new double[2, 4, 6]; var gate = new object(); double length = 0;
            System.Threading.Tasks.Parallel.ForEach(games, g =>
            {
                var b = new BattleSim(g.Map == "nml" ? ArenaMap.NoMansLand(g.Seed) : ArenaMap.Arena(g.Seed), g.Seed * 13);
                for (int team = 0; team < 2; team++)
                {
                    float sign = team == 0 ? 1f : -1f;
                    for (int i = 0; i < 4; i++)
                    {
                        var model = (ChassisClass)i switch { ChassisClass.Light => g.Seed % 2 == 1 ? MechModel.Sicklefoot : MechModel.Bodkin, ChassisClass.Medium => g.Seed % 2 == 1 ? MechModel.Bascinet : MechModel.Brigandine, ChassisClass.Heavy => g.Seed % 4 < 2 ? MechModel.Harrow : MechModel.Pavise, _ => MechModel.Barbican };
                        var u = b.AddUnit($"{team}-{i}", team, MechChassis.Create((ChassisClass)i, model), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
                        (team == g.Side ? with : without)(u, b);
                    }
                }
                var local = new double[2, 4, 6]; // dealt, survived, kills, seconds alive, seconds with the target in sight, shots hit / fired
                b.Damaged += (t, r, _, a) => { if (a != null && r.SectionDestroyed && r.StatusAfter != MechStatus.Operational) local[a.Team == g.Side ? 0 : 1, (int)a.Chassis.Class, 2]++; };
                for (int i = 0; i < 300 * 120 && !b.Over; i++)
                {
                    b.Step(1f / 120f);
                    if (i % 12 != 0) continue;
                    foreach (var u in b.Units)
                    {
                        if (u.IsOut) continue;
                        int w = u.Team == g.Side ? 0 : 1, c = (int)u.Chassis.Class;
                        local[w, c, 3] += 0.1;
                        if (u.Ai!.Target is { } tg && u.Ai.Contacts.TryGetValue(tg, out var k) && k.Visible) local[w, c, 4] += 0.1;
                    }
                }
                foreach (var u in b.Units)
                {
                    int w = u.Team == g.Side ? 0 : 1, c = (int)u.Chassis.Class;
                    local[w, c, 0] += u.Stats.DamageDealt; local[w, c, 1] += u.IsOut ? 0 : 1; local[w, c, 5] += u.Stats.Shots > 0 ? (double)u.Stats.Hits / u.Stats.Shots : 0;
                }
                int left0 = b.Units.Count(u => u.Team == g.Side && !u.IsOut), left1 = b.Units.Count(u => u.Team != g.Side && !u.IsOut);
                lock (gate)
                {
                    if (left0 > 0 && left1 == 0) wins++; else if (left1 > 0 && left0 == 0) losses++;
                    length += b.Time;
                    for (int w = 0; w < 2; w++) for (int c = 0; c < 4; c++) for (int k = 0; k < 6; k++) stat[w, c, k] += local[w, c, k];
                }
            });
            int n = games.Length;
            _o.WriteLine($"{name}: with it the lance wins {wins}, loses {losses} of {n} (noise about ±{MathF.Sqrt(n):0}); mean battle {length / n:0} s");
            for (int w = 0; w < 2; w++)
                _o.WriteLine($"  {(w == 0 ? "with   " : "without")}: " + string.Join(" | ", Enumerable.Range(0, 4).Select(c => $"{(ChassisClass)c} dealt {stat[w, c, 0] / n,3:0}, survived {100 * stat[w, c, 1] / n,2:0}%, kills {stat[w, c, 2] / n:0.00}, target in sight {100 * stat[w, c, 4] / Math.Max(1, stat[w, c, 3]),2:0}%, hits {100 * stat[w, c, 5] / n,2:0}%")));
        }
    }

    /// <summary>The changes <see cref="Ab"/> can test: how to set a pilot up with the change, and without it.</summary>
    private static readonly Dictionary<string, (Action<BattleUnit, BattleSim> With, Action<BattleUnit, BattleSim> Without)> Changes = new()
    {
        ["focus"] = ((_, _) => { }, (u, b) => { u.Ai!.TargetMargin = 0f; b.FocusMargin[u.Team] = 0f; }),
        ["light plan"] = ((_, _) => { }, (u, _) => u.Ai!.Doctrine = AiPilot.LightDoctrine.None),
        ["round first"] = ((_, _) => { }, (u, _) => u.Ai!.Doctrine = AiPilot.LightDoctrine.All & ~AiPilot.LightDoctrine.RoundFirst),
        ["leg rear"] = ((_, _) => { }, (u, _) => u.Ai!.Doctrine = AiPilot.LightDoctrine.All & ~AiPilot.LightDoctrine.LegRear),
        ["loiter"] = ((_, _) => { }, (u, _) => u.Ai!.Doctrine = AiPilot.LightDoctrine.All & ~AiPilot.LightDoctrine.Loiter),
        ["nothing"] = ((_, _) => { }, (_, _) => { }),
    };
    private readonly Dictionary<BattleUnit, string> _last = new();
}
