using System;
using IronFeud.Logic.Mech.Damage;

namespace IronFeud.Logic.Mech;

public enum PartKind { Part, Joint, Mount, Piston, Decal }

/// <summary>
/// A node name in a mech model file (assets/mechs/*.glb), as written by the Blender build scripts:
/// <list type="bullet">
/// <item><c>&lt;Joint&gt;__&lt;Section|None&gt;__&lt;name&gt;[__wreck]</c>: a rigid part that follows one rig joint; a
/// wreck part shows only once its section is destroyed.</item>
/// <item><c>Joint__&lt;Joint&gt;</c>: a joint marker (checked against the rig).</item>
/// <item><c>Mount__&lt;index&gt;</c>: where loadout weapon <c>index</c> is bolted on.</item>
/// <item><c>Piston__&lt;name&gt;__A|B</c>: the two ends of a ram stretched between two joints.</item>
/// <item><c>Decal__&lt;name&gt;</c>: a flat spot for a marking.</item>
/// </list>
/// </summary>
public readonly record struct PartName(PartKind Kind, string Joint, MechSection? Section, string Name, bool Wreck, int Index, char PistonEnd)
{
    /// <summary>Every joint a rig can have (the hocks only on digitigrade legs).</summary>
    public static readonly string[] Joints =
    {
        "Pelvis", "LegRootL", "HipL", "KneeL", "HockL", "AnkleL", "LegRootR", "HipR", "KneeR", "HockR", "AnkleR",
        "TorsoBase", "Torso", "Head", "ShoulderL", "ElbowL", "ShoulderR", "ElbowR",
    };

    public static bool TryParse(string nodeName, out PartName part)
    {
        part = default;
        if (string.IsNullOrEmpty(nodeName)) return false;
        string[] f = nodeName.Split("__");
        switch (f[0])
        {
            case "Joint" when f.Length == 2 && IsJoint(f[1]):
                part = new(PartKind.Joint, f[1], null, "", false, -1, '\0');
                return true;
            case "Mount" when f.Length == 2 && IsDigits(f[1]) && int.TryParse(f[1], out int index):
                part = new(PartKind.Mount, "", null, "", false, index, '\0');
                return true;
            case "Piston" when f.Length == 3 && IsSnake(f[1]) && f[2] is "A" or "B":
                part = new(PartKind.Piston, "", null, f[1], false, -1, f[2][0]);
                return true;
            case "Decal" when f.Length == 2 && IsSnake(f[1]):
                part = new(PartKind.Decal, "", null, f[1], false, -1, '\0');
                return true;
        }
        if (f.Length is not (3 or 4) || !IsJoint(f[0]) || !IsSnake(f[2])) return false;
        if (f.Length == 4 && f[3] != "wreck") return false;
        MechSection? section = null;
        if (f[1] != "None")
        {
            if (!Enum.TryParse(f[1], out MechSection s) || !Enum.IsDefined(s) || s.ToString() != f[1]) return false;
            section = s;
        }
        part = new(PartKind.Part, f[0], section, f[2], f.Length == 4, -1, '\0');
        return true;
    }

    private static bool IsJoint(string s) => Array.IndexOf(Joints, s) >= 0;

    private static bool IsDigits(string s)
    {
        if (s.Length == 0) return false;
        foreach (char c in s) if (c is < '0' or > '9') return false;
        return true;
    }

    private static bool IsSnake(string s)
    {
        if (s.Length == 0) return false;
        foreach (char c in s) if (!(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_')) return false;
        return true;
    }
}
