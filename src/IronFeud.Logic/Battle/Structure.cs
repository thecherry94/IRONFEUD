using System.Numerics;

namespace IronFeud.Logic.Battle;

/// <summary>
/// A building in a battle: a box that takes damage and is destroyed (a mission objective). It stops shots and mechs;
/// it does not block sight lines (pilots aim at its centre). A destroyed one stays as rubble mechs still walk round.
/// </summary>
public sealed class Structure
{
    public readonly int Id;
    public readonly string Name;

    /// <summary>The side it belongs to: that side's shots do not damage it.</summary>
    public readonly int Team;
    public readonly Block Box;
    public readonly float MaxHp;

    public float Hp { get; internal set; }

    public Structure(int id, string name, int team, Block box, float hp)
    {
        Id = id;
        Name = name;
        Team = team;
        Box = box;
        Hp = MaxHp = hp;
    }

    public bool Destroyed => Hp <= 0f;
    public Vector3 Center => Box.Center;

    /// <summary>Footprint radius, for steering round it.</summary>
    public float Radius => 0.5f * System.MathF.Max(Box.Size.X, Box.Size.Z);

    public override string ToString() => Name;
}
