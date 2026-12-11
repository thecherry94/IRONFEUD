using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech.Damage;

namespace IronFeud.Logic.Mech;

public readonly record struct RigJoint(string Name, string? Parent);

public readonly record struct RigTransform(Vector3 Pos, Quaternion Rot);

public readonly record struct RigMount(int Index, string Hardpoint, string Weapon, string Joint, Vector3 Pos);

public readonly record struct RigSphere(string Section, Vector3 Center, float Radius);

public readonly record struct RigBox(string Section, Vector3 Center, Quaternion Rot, Vector3 Half);

public sealed class RigPose
{
    /// <summary>World transform of every joint, the mech standing on the origin and heading along -Z.</summary>
    public readonly Dictionary<string, RigTransform> Joints = new();
    public readonly List<RigSphere> Spheres = new();
    public readonly List<RigBox> Boxes = new();

    /// <summary>Each weapon's pivot on its mount in this pose (local to the mount's joint, by loadout index): <see cref="Weapons.WeaponGimbal"/>.</summary>
    public readonly List<Quaternion> Gimbals = new();
}

/// <summary>
/// What the Blender build scripts model a chassis against (art/rigdata/*.json): the joint hierarchy of
/// <c>MechRig</c>, the weapon mounts, and named poses with their hit volumes from the real solver. True metres at the
/// chassis' size, Godot axes (+Y up, forward -Z, left -X). <see cref="MechChassis"/> stays the only source of every
/// dimension; this is a read-only view of it.
/// </summary>
public sealed class RigData
{
    public string Model = "", Class = "", Legs = "";
    public float Scale;
    public float ToeLength, HeelLength, AnkleHeight;
    public readonly List<RigJoint> Joints = new();
    public readonly List<RigMount> Mounts = new();

    /// <summary>Point-defense turrets: count and the first one's torso-local mount.</summary>
    public int PointDefense;
    public Vector3 PointDefenseMount;
    public readonly Dictionary<string, RigPose> Poses = new();
}

public static class RigDataExporter
{
    private const float H = 1f / 120f;

    /// <summary>The pose names, in file order.</summary>
    public static readonly string[] PoseNames =
    {
        "stand", "walk_l", "walk_r", "run_l", "run_r", "ankle_up", "ankle_down", "knee_folded", "twist_l", "twist_r", "aim_up", "aim_down", "crouch",
    };

    public static RigData Build(MechChassis c)
    {
        var d = new RigData
        {
            Model = c.Model.ToString(),
            Class = c.Class.ToString(),
            Legs = c.Legs == LegLayout.Digitigrade ? "digitigrade" : "plantigrade",
            Scale = c.Scale,
            ToeLength = c.ToeLength,
            HeelLength = c.HeelLength,
            AnkleHeight = c.AnkleHeight,
            PointDefense = c.PointDefense,
            PointDefenseMount = c.PointDefenseMount,
        };

        bool digi = c.Legs == LegLayout.Digitigrade;
        d.Joints.Add(new("Pelvis", null));
        foreach (string s in new[] { "L", "R" })
        {
            d.Joints.Add(new("LegRoot" + s, "Pelvis"));
            d.Joints.Add(new("Hip" + s, "LegRoot" + s));
            d.Joints.Add(new("Knee" + s, "Hip" + s));
            if (digi) d.Joints.Add(new("Hock" + s, "Knee" + s));
            d.Joints.Add(new("Ankle" + s, digi ? "Hock" + s : "Knee" + s));
        }
        d.Joints.Add(new("TorsoBase", "Pelvis"));
        d.Joints.Add(new("Torso", "TorsoBase"));
        d.Joints.Add(new("Head", "Torso"));
        foreach (string s in new[] { "L", "R" })
        {
            d.Joints.Add(new("Shoulder" + s, "Torso"));
            d.Joints.Add(new("Elbow" + s, "Shoulder" + s));
        }

        for (int i = 0; i < c.Loadout.Length; i++)
        {
            var (spec, at) = c.Loadout[i];
            string joint = at switch { Hardpoint.RightArm => "ElbowR", Hardpoint.LeftArm => "ElbowL", _ => "Torso" };
            d.Mounts.Add(new(i, at.ToString(), WeaponId(spec.Name), joint, c.MountAnchor(i)));
        }

        // Standing, then the limits of the upper body held while standing. The arms go to their own limits past the
        // torso's, so the clipping check sees the worst case.
        d.Poses["stand"] = Held(c, default);
        var (walkL, walkR) = MidSwing(c, 0.5f);
        var (runL, runR) = MidSwing(c, 1f);
        d.Poses["walk_l"] = walkL;
        d.Poses["walk_r"] = walkR;
        d.Poses["run_l"] = runL;
        d.Poses["run_r"] = runR;
        // The joints at their limits while walking and running: where a shin cuts into a foot or a calf into a thigh.
        var (ankleUp, ankleDown, kneeFolded) = LegExtremes(c);
        d.Poses["ankle_up"] = ankleUp;
        d.Poses["ankle_down"] = ankleDown;
        d.Poses["knee_folded"] = kneeFolded;
        d.Poses["twist_l"] = Held(c, new MechInput { TwistTarget = c.TwistMax + c.ArmYawMax });
        d.Poses["twist_r"] = Held(c, new MechInput { TwistTarget = -c.TwistMax - c.ArmYawMax });
        d.Poses["aim_up"] = Held(c, new MechInput { AimTarget = c.AimMax + c.ArmPitchMax });
        d.Poses["aim_down"] = Held(c, new MechInput { AimTarget = c.AimMin - c.ArmPitchMax });
        d.Poses["crouch"] = DeepestCrouch(c);
        return d;
    }

    /// <summary>"Siege cannon" -> "siege_cannon": the file name of a weapon's model.</summary>
    public static string WeaponId(string name) => name.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');

    private static RigPose Held(MechChassis c, MechInput input)
    {
        var loco = new MechLocomotion(c);
        for (int i = 0; i < 4 * 120; i++) loco.Step(input, H);
        return Capture(loco);
    }

    /// <summary>Each leg at the top of its swing at this throttle (a walk at half, the chassis' fastest gait at full).</summary>
    private static (RigPose Left, RigPose Right) MidSwing(MechChassis c, float throttle)
    {
        var loco = new MechLocomotion(c);
        var input = new MechInput { Throttle = throttle };
        for (int i = 0; i < 8 * 120; i++) loco.Step(input, H);
        var best = new RigPose?[2];
        float[] top = { float.MinValue, float.MinValue };
        for (int i = 0; i < 4 * 120; i++)
        {
            loco.Step(input, H);
            for (int leg = 0; leg < 2; leg++)
            {
                float y = loco.Pose.Legs[leg].AnkleWorld.Y;
                if (!loco.Gait.Legs[leg].Swing || y <= top[leg]) continue;
                top[leg] = y;
                best[leg] = Capture(loco);
            }
        }
        return (best[0] ?? Capture(loco), best[1] ?? Capture(loco));
    }

    /// <summary>
    /// Over a walk and a run on flat ground: the foot pitched furthest up and furthest down against the shin, and the
    /// knee folded furthest (any leg).
    /// </summary>
    private static (RigPose AnkleUp, RigPose AnkleDown, RigPose KneeFolded) LegExtremes(MechChassis c)
    {
        RigPose? up = null, down = null, folded = null;
        float most = float.MinValue, least = float.MaxValue, fold = float.MinValue;
        foreach (float throttle in new[] { 0.5f, 1f })
        {
            var loco = new MechLocomotion(c);
            var input = new MechInput { Throttle = throttle };
            for (int i = 0; i < 12 * 120; i++)
            {
                loco.Step(input, H);
                if (i < 6 * 120) continue;
                foreach (var lp in loco.Pose.Legs)
                {
                    float ankle = 2f * MathF.Atan2(lp.Ankle.X, lp.Ankle.W), knee = -lp.Angles.Knee;
                    if (ankle > most) { most = ankle; up = Capture(loco); }
                    if (ankle < least) { least = ankle; down = Capture(loco); }
                    if (knee > fold) { fold = knee; folded = Capture(loco); }
                }
            }
        }
        return (up!, down!, folded!);
    }

    /// <summary>The lowest the hips get while crossing No Man's Land (trenches and craters), seed 1.</summary>
    private static RigPose DeepestCrouch(MechChassis c)
    {
        var loco = new MechLocomotion(c) { Ground = ArenaMap.NoMansLand(1) };
        loco.Reset(new Vector3(0f, 0f, 120f), 0f);
        var input = new MechInput { Throttle = 0.6f };
        RigPose best = Capture(loco);
        float deepest = -1f;
        for (int i = 0; i < 25 * 120; i++)
        {
            loco.Step(input, H);
            if (loco.Pose.Crouch <= deepest) continue;
            deepest = loco.Pose.Crouch;
            best = Capture(loco);
        }
        return best;
    }

    /// <summary>The current pose with every joint's world transform, moved so the body stands on the origin heading -Z.</summary>
    private static RigPose Capture(MechLocomotion loco)
    {
        var c = loco.Chassis;
        var pose = loco.Pose;
        var p = new RigPose();
        Quaternion unturn = Rot.Y(-loco.Body.Psi);
        Vector3 origin = loco.Body.Position;
        Vector3 P(Vector3 world) => Vector3.Transform(world - origin, unturn);
        Quaternion Q(Quaternion world) => Quaternion.Normalize(unturn * world);
        void Add(string name, Vector3 pos, Quaternion rot) => p.Joints[name] = new(P(pos), Q(rot));

        Quaternion pelvis = pose.PelvisRotation;
        Add("Pelvis", pose.PelvisPosition, pelvis);
        for (int i = 0; i < 2; i++)
        {
            string s = i == 0 ? "L" : "R";
            float side = i == 0 ? 1f : -1f;
            var lp = pose.Legs[i];
            Vector3 root = pose.PelvisPosition + Vector3.Transform(new Vector3(-side * c.HipWidth, c.HipRootY, 0f), pelvis);
            Add("LegRoot" + s, root, pelvis);
            Quaternion hip = pelvis * lp.Hip;
            Add("Hip" + s, root, hip);
            Vector3 knee = root + Vector3.Transform(new Vector3(0f, -c.L1, 0f), hip);
            Quaternion kneeRot = hip * lp.Knee;
            Add("Knee" + s, knee, kneeRot);
            Vector3 end = knee + Vector3.Transform(new Vector3(0f, -c.L2, 0f), kneeRot);
            Quaternion endRot = kneeRot;
            if (c.Legs == LegLayout.Digitigrade)
            {
                endRot = kneeRot * lp.Hock;
                Add("Hock" + s, end, endRot);
                end += Vector3.Transform(new Vector3(0f, -c.L3, 0f), endRot);
            }
            Add("Ankle" + s, end, endRot * lp.Ankle);
        }

        Quaternion torso = pose.TorsoWorldRotation;
        Add("TorsoBase", pose.PelvisPosition + Vector3.Transform(new Vector3(0f, c.TorsoBaseY, 0f), pelvis), torso);
        Add("Torso", pose.TorsoWorldPosition, torso);
        Add("Head", pose.TorsoWorldPosition + Vector3.Transform(c.HeadOffset, torso), torso * pose.HeadRotation);
        for (int i = 0; i < 2; i++)
        {
            string s = i == 0 ? "L" : "R";
            float side = i == 0 ? 1f : -1f;
            var offset = new Vector3(-side * c.ShoulderOffset.X, c.ShoulderOffset.Y, c.ShoulderOffset.Z);
            Add("Shoulder" + s, pose.TorsoWorldPosition + Vector3.Transform(offset, torso), torso * pose.Shoulders[i]);
            Add("Elbow" + s, pose.ElbowWorldPositions[i], pose.ElbowWorldRotations[i]);
        }

        foreach (var v in pose.HitVolumes) p.Spheres.Add(new(v.Section.ToString(), P(v.Center), v.Radius));
        foreach (var b in pose.HitBoxes) p.Boxes.Add(new(b.Section.ToString(), P(b.Center), Q(b.Rotation), b.HalfExtents));
        foreach (var (spec, at) in c.Loadout) p.Gimbals.Add(Weapons.WeaponGimbal.OnMount(pose, at, Weapons.WeaponGimbal.Cone(at, spec.Kind)));
        return p;
    }

    /// <summary>
    /// Every weapon's size for the weapon models (art/rigdata/weapons.json), at the medium reference size: a model
    /// runs from its mount along the barrel for <c>length</c> metres, where the simulation puts the muzzle. On a
    /// chassis it is scaled with the chassis, like the muzzle offset.
    /// </summary>
    public static string WeaponsToJson()
    {
        var specs = new List<Weapons.WeaponSpec>();
        foreach (var f in typeof(Weapons.WeaponSpec).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            if (f.GetValue(null) is Weapons.WeaponSpec spec) specs.Add(spec);
        specs.Sort((a, b) => string.CompareOrdinal(WeaponId(a.Name), WeaponId(b.Name)));
        var sb = new StringBuilder("{\n");
        Lines(sb, specs, w => $" \"{WeaponId(w.Name)}\": {{ \"kind\": \"{w.Kind}\", \"length\": {N(w.Length)}, \"caliber\": {N(w.Caliber)}, " +
                              $"\"barrels\": {w.Barrels}, \"guided\": {(w.Guided ? "true" : "false")} }}");
        return sb.Append("}\n").ToString();
    }

    // ---------- JSON (written by hand: stable order, 4 decimals, one joint per line) ----------

    public static string ToJson(RigData d)
    {
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append($" \"model\": \"{d.Model}\",\n \"class\": \"{d.Class}\",\n \"scale\": {N(d.Scale)},\n \"legs\": \"{d.Legs}\",\n");
        sb.Append($" \"foot\": {{ \"toe\": {N(d.ToeLength)}, \"heel\": {N(d.HeelLength)}, \"ankleHeight\": {N(d.AnkleHeight)} }},\n");
        sb.Append($" \"pointDefense\": {{ \"count\": {d.PointDefense}, \"joint\": \"Torso\", \"pos\": {V(d.PointDefenseMount)} }},\n");
        sb.Append(" \"joints\": [\n");
        Lines(sb, d.Joints, j => $"  {{ \"name\": \"{j.Name}\", \"parent\": {(j.Parent == null ? "null" : $"\"{j.Parent}\"")} }}");
        sb.Append(" ],\n \"mounts\": [\n");
        Lines(sb, d.Mounts, m => $"  {{ \"index\": {m.Index}, \"hardpoint\": \"{m.Hardpoint}\", \"weapon\": \"{m.Weapon}\", \"joint\": \"{m.Joint}\", \"pos\": {V(m.Pos)} }}");
        sb.Append(" ],\n \"poses\": {\n");
        for (int k = 0; k < PoseNames.Length; k++)
        {
            var p = d.Poses[PoseNames[k]];
            sb.Append($"  \"{PoseNames[k]}\": {{\n   \"joints\": {{\n");
            Lines(sb, d.Joints, j => $"    \"{j.Name}\": {{ \"pos\": {V(p.Joints[j.Name].Pos)}, \"rot\": {Qt(p.Joints[j.Name].Rot)} }}");
            sb.Append("   },\n   \"spheres\": [\n");
            Lines(sb, p.Spheres, s => $"    {{ \"section\": \"{s.Section}\", \"center\": {V(s.Center)}, \"radius\": {N(s.Radius)} }}");
            sb.Append("   ],\n   \"boxes\": [\n");
            Lines(sb, p.Boxes, b => $"    {{ \"section\": \"{b.Section}\", \"center\": {V(b.Center)}, \"rot\": {Qt(b.Rot)}, \"half\": {V(b.Half)} }}");
            sb.Append("   ],\n   \"gimbals\": [").Append(string.Join(", ", p.Gimbals.Select(Qt))).Append("]\n  }").Append(k < PoseNames.Length - 1 ? ",\n" : "\n");
        }
        sb.Append(" }\n}\n");
        return sb.ToString();
    }

    private static void Lines<T>(StringBuilder sb, IReadOnlyList<T> items, Func<T, string> line)
    {
        for (int i = 0; i < items.Count; i++) sb.Append(line(items[i])).Append(i < items.Count - 1 ? ",\n" : "\n");
    }

    private static string N(float v)
    {
        double r = Math.Round(v, 4);
        if (r == 0) r = 0; // no "-0"
        return r.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static string V(Vector3 v) => $"[{N(v.X)}, {N(v.Y)}, {N(v.Z)}]";

    private static string Qt(Quaternion q)
    {
        if (q.W < 0f) q = Quaternion.Negate(q);
        return $"[{N(q.X)}, {N(q.Y)}, {N(q.Z)}, {N(q.W)}]";
    }
}
