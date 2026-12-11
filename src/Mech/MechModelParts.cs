using System.Collections.Generic;
using Godot;
using IronFeud.Core;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Weapons;

namespace IronFeud.Mech;

/// <summary>
/// Dresses a <see cref="MechRig"/> with the modelled parts of its chassis (assets/mechs/&lt;model&gt;.glb, built by
/// art/build.py). Every part is a rigid mesh named for the joint it follows (see <see cref="PartName"/>); it is moved
/// under that rig joint and from then on rides the procedural pose like the box dressing did. Anything wrong with a
/// file (a part for a joint the rig lacks, joints that don't match the chassis) leaves the rig untouched, so the
/// caller can fall back to boxes.
/// </summary>
public static class MechModelParts
{
    /// <summary>A model's joint markers must sit within this of the rig's joints (metres).</summary>
    public const float JointTolerance = 0.002f;

    public static string PathFor(MechModel model) => $"res://assets/mechs/{model.ToString().ToLowerInvariant()}.glb";

    /// <summary>
    /// Attaches the chassis' model to the rig. False with a null <paramref name="problem"/> means there is simply no
    /// model for this chassis (not modelled yet, or the body is fielded outside its native class, whose loadout and
    /// leg lengths the model was not built for); false with a problem means the file is unusable.
    /// </summary>
    public static bool TryAttach(MechRig rig, MechChassis chassis, out string? problem)
    {
        problem = null;
        if (MechChassis.NativeClass(chassis.Model) != chassis.Class) return false;
        string path = PathFor(chassis.Model);
        if (!ResourceLoader.Exists(path)) return false;
        if (ResourceLoader.Load(path) is not PackedScene scene || scene.Instantiate() is not Node3D root)
        {
            problem = $"{path} is not a loadable scene";
            return false;
        }

        // Read everything first; the rig is only touched once the whole file checks out.
        string? err = null;
        var joints = rig.JointNodes();
        var parts = new List<(PartName Name, Node3D Node, Node3D Joint)>();
        var mounts = new List<(int Index, Node3D Joint, Vector3 Position)>();
        var decals = new List<(string Name, Node3D Joint, Transform3D Local)>();
        var pistonEnds = new Dictionary<string, (Node3D Joint, Vector3 Local, float Outer, float Rod, float Length)[]>();
        float s = chassis.Scale;
        var pending = new Stack<Node>();
        foreach (var child in root.GetChildren()) pending.Push(child);
        while (pending.Count > 0 && err == null)
        {
            var node = pending.Pop();
            foreach (var child in node.GetChildren()) pending.Push(child);
            if (node is not Node3D n) continue;
            string name = n.Name.ToString();
            if (!PartName.TryParse(name, out var pn))
            {
                err = $"{path}: node '{name}' does not follow the part naming contract";
                break;
            }
            Node3D? Parent(string what)
            {
                if (n.GetParent() is Node3D p && PartName.TryParse(p.Name.ToString(), out var pp) && pp.Kind == PartKind.Joint
                    && joints.TryGetValue(pp.Joint, out var joint)) return joint;
                err = $"{path}: {what} '{name}' is not the child of a joint this rig has";
                return null;
            }
            switch (pn.Kind)
            {
                case PartKind.Joint:
                    if (!joints.TryGetValue(pn.Joint, out var rigJoint))
                        err = $"{path}: joint '{pn.Joint}' does not exist on this rig";
                    else if (n.GetParent() != root)
                    {
                        // A child joint's offset in its parent's frame is its rest offset in every pose. The rig is
                        // in medium-size units under a scaled pelvis; the model is in true metres.
                        float off = (n.Position - rigJoint.Position * s).Length();
                        if (off > JointTolerance)
                            err = $"{path}: joint '{pn.Joint}' is {off * 1000f:0.#} mm off the rig (stale model: rebuild it from current rig data)";
                    }
                    break;
                case PartKind.Part:
                    if (pn.Joint != ParentJointName(n)) err = $"{path}: part '{name}' is not under Joint__{pn.Joint}";
                    else if (!joints.TryGetValue(pn.Joint, out var partJoint)) err = $"{path}: part '{name}' needs joint '{pn.Joint}', which this rig lacks";
                    else if (!n.Transform.IsEqualApprox(Transform3D.Identity)) err = $"{path}: part '{name}' has a transform of its own";
                    else parts.Add((pn, n, partJoint));
                    break;
                case PartKind.Mount:
                    if (Parent("mount") is { } mj) mounts.Add((pn.Index, mj, n.Position));
                    break;
                case PartKind.Decal:
                    if (Parent("decal") is { } dj) decals.Add((pn.Name, dj, n.Transform));
                    break;
                case PartKind.Piston:
                    if (Parent("piston end") is { } pj)
                    {
                        if (!pistonEnds.TryGetValue(pn.Name, out var ends)) pistonEnds[pn.Name] = ends = new (Node3D, Vector3, float, float, float)[2];
                        ends[pn.PistonEnd == 'A' ? 0 : 1] = (pj, n.Position, Extra(n, "outer_radius", 0.15f), Extra(n, "rod_radius", 0.08f), Extra(n, "outer_length", 1f));
                    }
                    break;
            }
        }
        if (err == null && parts.Count == 0) err = $"{path}: no parts";
        foreach (var (pistonName, ends) in pistonEnds)
            if (err == null && (ends[0].Joint == null || ends[1].Joint == null)) err = $"{path}: piston '{pistonName}' needs both an A and a B end";
        if (err != null)
        {
            problem = err;
            root.Free();
            return false;
        }

        var unscale = Transform3D.Identity.Scaled(Vector3.One / s);
        foreach (var (pn, node, joint) in parts)
        {
            node.GetParent().RemoveChild(node);
            node.Owner = null;
            joint.AddChild(node);
            node.Transform = unscale;
            if (node is MeshInstance3D mesh) mesh.MaterialOverride = rig.PaintMaterial;
            node.Visible = !pn.Wreck; // wreck parts appear when their section is destroyed (MechNode)
            rig.Parts.Add((pn, node));
        }
        foreach (var (index, joint, position) in mounts)
        {
            rig.Mounts[index] = (joint, position / s);
            if (index < chassis.Loadout.Length) AttachWeapon(rig, index, chassis.Loadout[index], joint, position / s);
        }
        foreach (var (name, joint, local) in decals) rig.Decals.Add((name, joint, new Transform3D(local.Basis, local.Origin / s)));
        foreach (var ends in pistonEnds.Values)
            rig.AddPiston(ends[0].Joint, ends[0].Local / s, ends[1].Joint, ends[1].Local / s, ends[0].Outer / s, ends[0].Rod / s, ends[0].Length / s);
        root.Free();
        return true;
    }

    public static string WeaponPath(string weaponName) => $"res://assets/weapons/{RigDataExporter.WeaponId(weaponName)}.glb";

    /// <summary>
    /// The weapon's model on its mount (assets/weapons, built by art/weapons): origin on the mount, barrel along -Z.
    /// It is authored at the medium size and sits under the rig joint, so it grows with the chassis exactly like the
    /// simulation's muzzle offset. It pivots there to hold the aim line (MechRig.Gimbals). Without a model file the mount stays empty here and the caller draws the box weapon.
    /// </summary>
    private static void AttachWeapon(MechRig rig, int index, MountDef mount, Node3D joint, Vector3 position)
    {
        string path = WeaponPath(mount.Weapon.Name);
        if (!ResourceLoader.Exists(path) || ResourceLoader.Load(path) is not PackedScene scene || scene.Instantiate() is not Node3D model) return;
        model.Name = $"Weapon{index}";
        model.Position = position;
        joint.AddChild(model);
        var pending = new Stack<Node>();
        pending.Push(model);
        while (pending.Count > 0)
        {
            var n = pending.Pop();
            foreach (var child in n.GetChildren()) pending.Push(child);
            if (n is MeshInstance3D mesh) mesh.MaterialOverride = rig.PaintMaterial;
        }
        rig.Weapons[index] = model;
        float cone = WeaponGimbal.Cone(mount.At, mount.Weapon.Kind);
        if (cone > 0f) rig.Gimbals.Add((model, mount.At, cone));
    }

    private static string? ParentJointName(Node3D n) =>
        n.GetParent() is Node3D p && PartName.TryParse(p.Name.ToString(), out var pp) && pp.Kind == PartKind.Joint ? pp.Joint : null;

    /// <summary>A number from the node's glTF extras (Blender custom properties), or the fallback.</summary>
    private static float Extra(Node3D n, string key, float fallback) =>
        n.HasMeta("extras") && n.GetMeta("extras").AsGodotDictionary() is { } d && d.ContainsKey(key) ? d[key].AsSingle() : fallback;
}
