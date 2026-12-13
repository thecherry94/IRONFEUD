using System;
using System.Collections.Generic;
using System.Numerics;
using IronFeud.Logic.Core;

namespace IronFeud.Logic.Battle;

/// <summary>An axis-aligned block standing on the ground; <c>baseY</c> sinks it into uneven terrain.</summary>
public readonly struct Block
{
    public readonly Vector3 Min, Max;

    public Block(float x, float z, float w, float d, float h, float baseY = 0f)
    {
        Min = new Vector3(x - w / 2f, baseY, z - d / 2f);
        Max = new Vector3(x + w / 2f, baseY + h, z + d / 2f);
    }

    public Vector3 Center => (Min + Max) / 2f;
    public Vector3 Size => Max - Min;

    public bool ContainsXZ(float x, float z, float pad) =>
        x > Min.X - pad && x < Max.X + pad && z > Min.Z - pad && z < Max.Z + pad;

    /// <summary>Slab test; distance along a unit ray to the entry point, or +inf. Origins inside the box return 0.</summary>
    public float Raycast(Vector3 o, Vector3 dir)
    {
        float tMin = 0f, tMax = float.PositiveInfinity;
        for (int a = 0; a < 3; a++)
        {
            float oa = a == 0 ? o.X : a == 1 ? o.Y : o.Z;
            float da = a == 0 ? dir.X : a == 1 ? dir.Y : dir.Z;
            float lo = a == 0 ? Min.X : a == 1 ? Min.Y : Min.Z;
            float hi = a == 0 ? Max.X : a == 1 ? Max.Y : Max.Z;
            if (MathF.Abs(da) < 1e-9f)
            {
                if (oa < lo || oa > hi) return float.PositiveInfinity;
                continue;
            }
            float t0 = (lo - oa) / da, t1 = (hi - oa) / da;
            if (t0 > t1) (t0, t1) = (t1, t0);
            tMin = MathF.Max(tMin, t0);
            tMax = MathF.Min(tMax, t1);
            if (tMin > tMax) return float.PositiveInfinity;
        }
        return tMin;
    }
}

/// <summary>A spot next to a block where a mech can hide. <see cref="BlockHeight"/> marks tall cover.</summary>
public readonly struct CoverPoint
{
    public readonly Vector3 Position;
    public readonly float BlockHeight;

    public CoverPoint(Vector3 position, float blockHeight)
    {
        Position = position;
        BlockHeight = blockHeight;
    }
}

/// <summary>Look of a map, for the renderer.</summary>
public enum ArenaTheme { Default, NoMansLand }

/// <summary>
/// Battle geometry as plain data: ground (flat at y = 0, or a <see cref="HeightField"/>) plus axis-aligned blocks.
/// Shots, line of sight, AI steering, foot placement and mech collision all query this, so battles run headless;
/// the Godot side only renders it.
/// </summary>
public sealed class ArenaMap : IGround
{
    public readonly List<Block> Blocks = new();
    public readonly List<CoverPoint> Cover = new();

    /// <summary>Hills; null = flat ground at y = 0.</summary>
    public HeightField? Terrain;

    public float Height(float x, float z) => Terrain?.Height(x, z) ?? 0f;

    /// <summary>Playable radius around the origin (AI destinations stay inside); 0 = unbounded.</summary>
    public float Radius;

    /// <summary>
    /// Playable half-size (x, z) of a rectangular map around the origin, used instead of <see cref="Radius"/> when set.
    /// </summary>
    public Vector2 HalfSize;

    /// <summary>Look of the map, for the renderer.</summary>
    public ArenaTheme Theme;

    /// <summary>Trench lines (x, z polylines), for the renderer's wire pickets.</summary>
    public readonly List<Vector2[]> Trenches = new();

    /// <summary>Spawn distance from the centre for the arena's two teams (±z).</summary>
    public const float ArenaSpawnZ = 190f;

    /// <summary>
    /// The prototype's arena generator, scaled 2.5× for genre speeds (prototype: 95 m ring, 36 blocks of 5-16 m).
    /// A 240 m ring with ~70 larger blocks: the mean free sight line grows with the doubled engagement ranges
    /// (~150 m vs the prototype's ~75 m). Spawn zones at z = ±190 kept open (and flat). With <paramref name="hills"/>,
    /// rolling terrain up to ~±10 m.
    /// </summary>
    public static ArenaMap Arena(uint seed, bool hills = true)
    {
        const float r = 240f, gap = 14f;
        var map = new ArenaMap { Radius = r };
        if (hills) map.Terrain = Hills(seed, r);
        var rng = new DeterministicRng(seed);
        for (int tries = 0; map.Blocks.Count < 70 && tries < 8000; tries++)
        {
            float w = 8f + rng.NextFloat() * 18f, d = 8f + rng.NextFloat() * 18f;
            float h = 6f + MathF.Pow(rng.NextFloat(), 1.6f) * 28f;
            float x = rng.Range(-1f, 1f) * (r - 12f), z = rng.Range(-1f, 1f) * (r - 12f);
            if (MathF.Sqrt(x * x + z * z) > r - 10f) continue;
            if (MathF.Abs(z) > 0.65f * r && MathF.Abs(x) < 65f) continue; // spawn zones
            var b = new Block(x, z, w, d, h, map.BaseUnder(x, z, w, d));
            bool ok = true;
            foreach (var o in map.Blocks)
                if (b.Max.X + gap > o.Min.X && b.Min.X - gap < o.Max.X && b.Max.Z + gap > o.Min.Z && b.Min.Z - gap < o.Max.Z) { ok = false; break; }
            if (ok) map.Blocks.Add(b);
        }
        map.MirrorThroughCentre();
        map.BuildCover();
        return map;
    }

    /// <summary>Where things are on the raid map: the player's start, the two sites, and where reinforcements come in.</summary>
    public static readonly Vector3 RaidStart = new(-610f, 0f, 340f), RaidSiteA = new(-130f, 0f, -40f), RaidSiteB = new(560f, 0f, 250f),
        RaidEntry = new(430f, 0f, -430f);

    /// <summary>
    /// The raid mission's ground: 1500 x 1000 m of rolling country with mounds, ridges and scattered ruins, not
    /// symmetric. The start is in the south-west corner, site A about 600 m from it near the middle, site B in the
    /// east about 760 m beyond A; a cluster of ruins stands round each site. 4 m grid.
    /// </summary>
    public static ArenaMap Raid(uint seed)
    {
        var half = new Vector2(750f, 500f);
        var map = new ArenaMap { HalfSize = half };
        uint s = seed * 2654435761u + 91u;
        var rng = new DeterministicRng(s);
        var f = HeightField.Create(800f, 4f).AddNoise(s, 8f, 220f).AddNoise(s ^ 0x5f3759dfu, 4f, 90f, 2, ridged: true);
        for (int i = 0; i < 26; i++)
            f.AddMound(rng.Range(-0.95f, 0.95f) * half.X, rng.Range(-0.95f, 0.95f) * half.Y, rng.Range(28f, 55f), rng.Range(8f, 17f), rng.Range(0.6f, 0.9f));
        for (int i = 0; i < 7; i++)
        {
            var from = new Vector2(rng.Range(-0.85f, 0.85f) * half.X, rng.Range(-0.85f, 0.85f) * half.Y);
            float a = rng.Range(0f, MathF.Tau), len = rng.Range(90f, 180f);
            f.AddRidge(from, from + new Vector2(MathF.Cos(a), MathF.Sin(a)) * len, rng.Range(18f, 26f), rng.Range(8f, 13f), 0.8f);
        }
        var sites = new[] { RaidSiteA, RaidSiteB };
        f.Flatten(RaidStart.X, RaidStart.Z, 45f).Flatten(RaidEntry.X, RaidEntry.Z, 45f);
        foreach (var site in sites) f.Flatten(site.X, site.Z, 40f);
        map.Terrain = f.Fade(760f);

        bool Free(float x, float z, float w, float d, float gap)
        {
            foreach (var o in map.Blocks)
                if (x + w / 2f + gap > o.Min.X && x - w / 2f - gap < o.Max.X && z + d / 2f + gap > o.Min.Z && z - d / 2f - gap < o.Max.Z) return false;
            return true;
        }
        // Ruins round each site (cover for attackers and guards alike), none within 45 m of the objective itself.
        foreach (var site in sites)
            for (int n = 0, tries = 0; n < 9 && tries < 400; tries++)
            {
                float a = rng.Range(0f, MathF.Tau), r = rng.Range(55f, 150f), w = rng.Range(8f, 20f), d = rng.Range(8f, 20f);
                float x = site.X + MathF.Cos(a) * r, z = site.Z + MathF.Sin(a) * r;
                if (!Free(x, z, w, d, 16f)) continue;
                map.Blocks.Add(new Block(x, z, w, d, rng.Range(7f, 22f), map.BaseUnder(x, z, w, d)));
                n++;
            }
        // Scattered ruins across the rest, clear of the start, the entry and the sites.
        for (int n = 0, tries = 0; n < 70 && tries < 6000; tries++)
        {
            float x = rng.Range(-1f, 1f) * (half.X - 20f), z = rng.Range(-1f, 1f) * (half.Y - 20f), w = rng.Range(8f, 24f), d = rng.Range(8f, 24f);
            var p = new Vector3(x, 0f, z);
            if (MathUtil.PlanarDistance(p, RaidStart) < 70f || MathUtil.PlanarDistance(p, RaidEntry) < 70f) continue;
            if (MathUtil.PlanarDistance(p, RaidSiteA) < 150f || MathUtil.PlanarDistance(p, RaidSiteB) < 150f) continue;
            if (!Free(x, z, w, d, 18f)) continue;
            map.Blocks.Add(new Block(x, z, w, d, 6f + MathF.Pow(rng.NextFloat(), 1.6f) * 24f, map.BaseUnder(x, z, w, d)));
            n++;
        }
        map.BuildCover();
        return map;
    }

    /// <summary>Open ground with no blocks (the gait parade), flat or hilly, ~±340 m.</summary>
    public static ArenaMap Open(uint seed, bool hills)
    {
        var map = new ArenaMap();
        if (hills) map.Terrain = Hills(seed, 300f, spawns: false);
        return map;
    }

    /// <summary>
    /// Mixed hills on a 3 m grid to ±340 m: rolling noise (±7 m at 140 m), sharp-crested ridges (±4 m at 80 m), and a
    /// handful of steep mounds (8-16 m, flanks 30-42°), flat at the spawns, fading out past <paramref name="radius"/>.
    /// </summary>
    private static HeightField Hills(uint seed, float radius, bool spawns = true)
    {
        uint s = seed * 2654435761u + 17u;
        var f = HeightField.Create(340f, 3f).AddNoise(s, 7f, 140f).AddNoise(s ^ 0x5f3759dfu, 4f, 80f, 2, ridged: true);
        var rng = new DeterministicRng(s);
        for (int i = 0; i < 7; i++)
        {
            float x = rng.Range(-0.8f, 0.8f) * radius, z = rng.Range(-0.6f, 0.6f) * radius;
            f.AddMound(x, z, rng.Range(25f, 45f), rng.Range(8f, 16f), rng.Range(0.6f, 0.9f));
        }
        if (spawns) f.Flatten(0f, ArenaSpawnZ, 45f).Flatten(0f, -ArenaSpawnZ, 45f);
        return f.Fade(radius + 20f);
    }

    /// <summary>
    /// A mech-scale WW1 no man's land in the 240 m ring: a zig-zag trench line with a parapet in front of each spawn
    /// (z = ±145), and between them a cratered waste: dozens of shell craters, a few mine craters deep enough to hide
    /// a mech, steep spoil heaps and ridges that break the long sight lines, and a handful of ruined bunkers.
    /// Spawns at z = ±190 behind the trenches. 2 m grid so craters keep their shape.
    /// </summary>
    public static ArenaMap NoMansLand(uint seed)
    {
        const float r = 240f, trenchZ = 145f;
        var map = new ArenaMap { Radius = r, Theme = ArenaTheme.NoMansLand };
        uint s = seed * 2246822519u + 3u;
        var rng = new DeterministicRng(s);
        var f = HeightField.Create(300f, 2f).AddNoise(s, 1.5f, 50f);

        foreach (float side in new[] { -1f, 1f })
        {
            // Fire bays: the line zig-zags ±8 m every 30 m.
            var line = new Vector2[15];
            for (int i = 0; i < line.Length; i++)
                line[i] = new Vector2(-210f + i * 30f, side * (trenchZ + (i % 2 == 0 ? 8f : -8f)));
            f.AddTrench(line, 6f, 4.5f, 5.5f, new Vector2(0f, -side));
            map.Trenches.Add(line);
        }

        // Mid-field features go in the north half only: the map is mirrored through the centre at the end, which
        // doubles them (generating over both halves and mirroring threw half of them away).
        for (int i = 0; i < 3; i++)
            f.AddCrater(rng.Range(-150f, 150f), rng.Range(0f, 90f), rng.Range(24f, 34f), rng.Range(9f, 12f), rng.Range(3f, 4f));
        for (int i = 0; i < 5; i++)
            f.AddMound(rng.Range(-180f, 180f), rng.Range(0f, 90f), rng.Range(25f, 40f), rng.Range(9f, 15f), rng.Range(0.7f, 1f));
        for (int i = 0; i < 2; i++)
        {
            float x = rng.Range(-170f, 70f), z = rng.Range(0f, 70f), a = rng.Range(-0.5f, 0.5f), len = rng.Range(70f, 110f);
            var from = new Vector2(x, z);
            f.AddRidge(from, from + new Vector2(MathF.Cos(a), MathF.Sin(a)) * len, rng.Range(18f, 26f), rng.Range(8f, 12f), 0.8f);
        }
        for (int i = 0; i < 80; i++)
            f.AddCrater(rng.Range(-210f, 210f), rng.Range(0f, trenchZ - 10f), rng.Range(7f, 16f), rng.Range(1f, 3f), rng.Range(0.6f, 1.5f));

        f.Flatten(0f, ArenaSpawnZ, 20f).Flatten(0f, -ArenaSpawnZ, 20f); // soft edge stops short of the trenches
        // Staging berms: a long walkable earthwork between each trench and its spawn ground, so the lances form up out
        // of sight. Without them the trench parapet (5.5 m) hid nothing taller than a light, and an assault at the
        // back of the spawn was under fire from across no man's land within two seconds of the start.
        foreach (float side in new[] { -1f, 1f })
            f.AddRidge(new Vector2(-220f, side * 172f), new Vector2(220f, side * 172f), 12f, 13f, 0.8f);
        map.Terrain = f.Fade(r + 20f);

        // Ruined bunkers: low concrete stubs scattered in no man's land.
        for (int tries = 0; map.Blocks.Count < 5 && tries < 400; tries++) // 10 once mirrored
        {
            float x = rng.Range(-190f, 190f), z = rng.Range(10f, 115f), w = rng.Range(6f, 12f), d = rng.Range(6f, 12f);
            if (map.InsideAnyBlock(x, z, 20f)) continue;
            map.Blocks.Add(new Block(x, z, w, d, rng.Range(4f, 7f), map.BaseUnder(x, z, w, d)));
        }
        map.MirrorThroughCentre();
        map.BuildCover();
        return map;
    }

    /// <summary>
    /// Makes a battle map fair: the south half becomes the north half rotated 180° about the centre (terrain and
    /// blocks), matching the mirrored spawns. Measured before: on No Man's Land seed 7 the north assault's spawn had
    /// open sight lines to the south spawns (shot within 1-2 s from ~400 m, dead in a median 23 s) and the south side
    /// won 13-18 of 24.
    /// </summary>
    private void MirrorThroughCentre()
    {
        Terrain?.MirrorThroughCentre();
        var north = new List<Block>();
        foreach (var b in Blocks)
        {
            float cz = 0.5f * (b.Min.Z + b.Max.Z), hd = 0.5f * (b.Max.Z - b.Min.Z);
            if (cz - hd > 2f) north.Add(b); // wholly north (a block straddling the centre line would overlap its twin)
        }
        Blocks.Clear();
        foreach (var b in north)
        {
            // Both re-seated on the mirrored ground (the crossfade moves the north side near the centre line too).
            Vector3 size = b.Max - b.Min, c = 0.5f * (b.Min + b.Max);
            Blocks.Add(new Block(c.X, c.Z, size.X, size.Z, size.Y, BaseUnder(c.X, c.Z, size.X, size.Z)));
            Blocks.Add(new Block(-c.X, -c.Z, size.X, size.Z, size.Y, BaseUnder(-c.X, -c.Z, size.X, size.Z)));
        }
    }

    /// <summary>Base height for a block: the lowest ground under its corners, sunk half a metre.</summary>
    private float BaseUnder(float x, float z, float w, float d)
    {
        float lo = Height(x, z);
        for (int i = 0; i < 4; i++) lo = MathF.Min(lo, Height(x + (i % 2 == 0 ? -w : w) / 2f, z + (i < 2 ? -d : d) / 2f));
        return lo - 0.5f;
    }

    /// <summary>Open test ground: scattered blocks of mixed height, keeping a rectangle (x0, z0, x1, z1) clear.</summary>
    public static ArenaMap Scatter(uint seed, float extent, int count, (float X0, float Z0, float X1, float Z1)? clear = null)
    {
        var map = new ArenaMap();
        var rng = new DeterministicRng(seed);
        for (int i = 0; i < count; i++)
        {
            float h = 3f + rng.NextFloat() * rng.NextFloat() * 26f, w = 3f + rng.NextFloat() * 9f, d = 3f + rng.NextFloat() * 9f;
            float pad = MathF.Max(w, d) * 0.75f, x, z;
            do
            {
                x = rng.Range(-extent, extent);
                z = rng.Range(-extent, extent);
            } while (x * x + z * z < 16f * 16f ||
                     clear is { } c && x > c.X0 - pad && x < c.X1 + pad && z > c.Z0 - pad && z < c.Z1 + pad);
            map.Blocks.Add(new Block(x, z, w, d, h));
        }
        map.BuildCover();
        return map;
    }

    /// <summary>8 candidates per block (sides and corners, 4.5 m out), dropped if outside the arena or inside a block.</summary>
    private void BuildCover()
    {
        const float o = 4.5f;
        Span<Vector2> cand = stackalloc Vector2[8];
        foreach (var b in Blocks)
        {
            Vector3 c = b.Center;
            cand[0] = new(b.Min.X - o, c.Z);
            cand[1] = new(b.Max.X + o, c.Z);
            cand[2] = new(c.X, b.Min.Z - o);
            cand[3] = new(c.X, b.Max.Z + o);
            cand[4] = new(b.Min.X - o, b.Min.Z - o);
            cand[5] = new(b.Max.X + o, b.Min.Z - o);
            cand[6] = new(b.Min.X - o, b.Max.Z + o);
            cand[7] = new(b.Max.X + o, b.Max.Z + o);
            foreach (var p in cand)
            {
                if (Radius > 0f && p.Length() > Radius - 3f) continue;
                if (HalfSize.X > 0f && (MathF.Abs(p.X) > HalfSize.X - 3f || MathF.Abs(p.Y) > HalfSize.Y - 3f)) continue;
                if (InsideAnyBlock(p.X, p.Y, 2.5f)) continue;
                Cover.Add(new CoverPoint(new Vector3(p.X, Height(p.X, p.Y), p.Y), b.Size.Y));
            }
        }
        if (Terrain != null) BuildTerrainCover();
    }

    /// <summary>
    /// Terrain cover on a 12 m grid: level-enough spots where the ground rises at least 5 m within 22 m in some
    /// direction (behind a berm or mound, in a crater or trench). Whether a spot hides from a given enemy is decided
    /// at runtime by line of sight; <see cref="CoverPoint.BlockHeight"/> holds the rise.
    /// </summary>
    private void BuildTerrainCover()
    {
        const float spacing = 12f, minRise = 5f;
        float extent = Radius > 0f ? Radius - 6f : Terrain!.HalfExtent - 20f;
        float ex = HalfSize.X > 0f ? HalfSize.X - 6f : extent, ez = HalfSize.X > 0f ? HalfSize.Y - 6f : extent;
        for (float z = -ez; z <= ez; z += spacing)
        for (float x = -ex; x <= ex; x += spacing)
        {
            if (HalfSize.X <= 0f && Radius > 0f && x * x + z * z > extent * extent) continue;
            if (InsideAnyBlock(x, z, 3f) || this.NormalAt(x, z, 2f).Y < 0.9f) continue; // not on a wall
            float h0 = Height(x, z), rise = 0f;
            for (int dir = 0; dir < 8; dir++)
            {
                float a = dir * MathF.PI / 4f, c = MathF.Cos(a), sn = MathF.Sin(a);
                foreach (float d in new[] { 8f, 14f, 22f })
                    rise = MathF.Max(rise, Height(x + c * d, z + sn * d) - h0);
            }
            if (rise >= minRise) Cover.Add(new CoverPoint(new Vector3(x, h0, z), rise));
        }
    }

    public bool InsideAnyBlock(float x, float z, float pad)
    {
        foreach (var b in Blocks)
            if (b.ContainsXZ(x, z, pad)) return true;
        return false;
    }

    /// <summary>Distance along a unit ray to the first block or the ground, capped at <paramref name="maxDistance"/>.</summary>
    public float RayDistance(Vector3 origin, Vector3 dir, float maxDistance, bool ground = true)
    {
        float best = maxDistance;
        if (ground && Terrain != null) best = MathF.Min(best, Terrain.Raycast(origin, dir, best));
        else if (ground && dir.Y < -1e-6f)
        {
            float t = -origin.Y / dir.Y;
            if (t >= 0f && t < best) best = t;
        }
        foreach (var b in Blocks)
        {
            float t = b.Raycast(origin, dir);
            if (t < best) best = t;
        }
        return best;
    }

    /// <summary>Line of sight between two points, blocked by blocks and hills (the prototype's 0.3 m slack at the far end).</summary>
    public bool LineClear(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        float len = d.Length();
        if (len < 1e-4f) return true;
        return RayDistance(a, d / len, len, ground: Terrain != null) >= len - 0.3f;
    }

    /// <summary>Steepest climb (rise over run, averaged over 8 m) the AI will steer up; mechs can climb steeper, slowly.</summary>
    public const float MaxClimbGrade = 0.8f;

    /// <summary>
    /// Three parallel probes (centre, ±halfWidth) across the block footprints, and the ground along the centre line
    /// against climbs steeper than <see cref="MaxClimbGrade"/>. A block counts where its top is above the ground the
    /// probe meets it on: <see cref="PushOut"/>'s rule (feet below the top = a wall) without its step allowance, so the
    /// probes stay the more cautious of the two where the body sits below the terrain. The prototype's knee-height rays
    /// were the same thing on flat ground with tall blocks; on terrain they passed over low and sunken blocks and the
    /// AI walked into them for good.
    /// </summary>
    public bool PathClear(Vector3 position, float heading, float halfWidth, float length)
    {
        Vector3 fwd = MathUtil.Forward(heading), side = MathUtil.Right(heading) * halfWidth;
        if (Terrain != null)
        {
            const float step = 8f;
            float prev = Height(position.X, position.Z);
            for (float d = step; d <= length; d += step)
            {
                Vector3 q = position + fwd * d;
                float h = Height(q.X, q.Z);
                if ((h - prev) / step > MaxClimbGrade) return false;
                prev = h;
            }
        }
        for (int o = -1; o <= 1; o++)
        {
            Vector3 from = position + side * o;
            foreach (var b in Blocks)
            {
                float t = b.Raycast(new Vector3(from.X, b.Center.Y, from.Z), fwd);
                if (t >= length) continue;
                Vector3 at = from + fwd * t;
                if (b.Max.Y >= Height(at.X, at.Z)) return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Keeps an AI destination inside the arena and out of blocks (4 m clearance). The prototype left a block
    /// through the face along its dominant axis; this takes the nearest face that stays inside the ring, so blocks
    /// near the edge can't push a point outside.
    /// </summary>
    public Vector3 ClampDestination(Vector3 p)
    {
        const float pad = 4f;
        float max = Radius - 6f;
        Vector2 q = new(p.X, p.Z);
        if (Radius > 0f && q.Length() > max) q *= max / q.Length();
        if (HalfSize.X > 0f) q = Vector2.Clamp(q, -HalfSize + new Vector2(6f), HalfSize - new Vector2(6f));
        Span<Vector2> exits = stackalloc Vector2[4];
        for (int i = 0; i < 3; i++)
            foreach (var b in Blocks)
            {
                if (!b.ContainsXZ(q.X, q.Y, pad)) continue;
                exits[0] = new(b.Min.X - pad, q.Y);
                exits[1] = new(b.Max.X + pad, q.Y);
                exits[2] = new(q.X, b.Min.Z - pad);
                exits[3] = new(q.X, b.Max.Z + pad);
                Vector2 best = exits[0];
                float bestCost = float.PositiveInfinity;
                foreach (var e in exits)
                {
                    float cost = Vector2.Distance(e, q) + (Radius > 0f && e.Length() > max ? 1000f : 0f)
                                 + (HalfSize.X > 0f && (MathF.Abs(e.X) > HalfSize.X - 6f || MathF.Abs(e.Y) > HalfSize.Y - 6f) ? 1000f : 0f);
                    if (cost < bestCost) { bestCost = cost; best = e; }
                }
                q = best;
            }
        return new Vector3(q.X, Height(q.X, q.Y), q.Y);
    }

    /// <summary>A block whose top is less than this above a mech's feet is stepped over, not a wall.</summary>
    public const float StepHeight = 0.6f;

    /// <summary>Pushes a circle (mech footprint) out of every block it overlaps. Returns the corrected ground position.</summary>
    /// <param name="feetY">Height of the mech's feet: blocks it is flying over or can step onto (top less than
    /// <see cref="StepHeight"/> above its feet) don't push. Without the step, a block flush with the ground walled a mech
    /// whose body sat half a metre below the terrain (the support height smooths over the feet) while the steering
    /// probes, measuring from the terrain, saw nothing: a heavy pressed into one for 140 s.</param>
    public Vector3 PushOut(Vector3 p, float radius, float feetY = float.NegativeInfinity)
    {
        foreach (var b in Blocks) p = PushOutOf(b, p, radius, feetY);
        return p;
    }

    /// <summary>Pushes a circle out of one block (see <see cref="PushOut"/>).</summary>
    public static Vector3 PushOutOf(in Block b, Vector3 p, float radius, float feetY = float.NegativeInfinity)
    {
        if (b.Max.Y < feetY + StepHeight) return p;
        float cx = MathUtil.Clamp(p.X, b.Min.X, b.Max.X), cz = MathUtil.Clamp(p.Z, b.Min.Z, b.Max.Z);
        float dx = p.X - cx, dz = p.Z - cz, d2 = dx * dx + dz * dz;
        if (d2 >= radius * radius) return p;
        if (d2 > 1e-8f)
        {
            float d = MathF.Sqrt(d2);
            p.X = cx + dx / d * radius;
            p.Z = cz + dz / d * radius;
            return p;
        }
        // Centre inside the block: leave through the nearest face.
        float l = p.X - b.Min.X, r = b.Max.X - p.X, n = p.Z - b.Min.Z, f = b.Max.Z - p.Z;
        float m = MathF.Min(MathF.Min(l, r), MathF.Min(n, f));
        if (m == l) p.X = b.Min.X - radius;
        else if (m == r) p.X = b.Max.X + radius;
        else if (m == n) p.Z = b.Min.Z - radius;
        else p.Z = b.Max.Z + radius;
        return p;
    }
}
