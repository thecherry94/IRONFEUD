using System.Text;
using Godot;
using IronFeud.Core;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Mech;

namespace IronFeud.Game;

/// <summary>
/// The mission's part of the HUD, drawn over the 3D view: the reinforcement clock, a marker with distance on each
/// standing objective and each lancemate (pinned to the screen edge when out of view), brackets on the selected
/// target, the lance list with each pilot's order, and the radio lines.
/// </summary>
public partial class MissionOverlay : Control
{
    public MissionDirector Director = null!;
    public CameraRig Camera = null!;
    public MechNode Mech = null!;

    private static readonly Color Objective = new("ffd24a"), Friend = new("ff9a4a"), Enemy = new("ff5a4a"), Text = new("e8e4dc"),
        Urgent = new("ff7a3a"), Dim = new(0.91f, 0.89f, 0.86f, 0.6f);

    private Font _font = null!;
    private const float Inset = 46f;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _font = ThemeDB.FallbackFont;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (!IsInstanceValid(Camera) || !IsInstanceValid(Mech)) return;
        var mission = Director.Mission;
        var battle = mission.Battle;
        Vector2 size = Size;
        Vector3 me = Mech.Unit.Position.ToGodot();

        foreach (var s in battle.Structures)
        {
            if (s.Destroyed) continue;
            Vector3 top = s.Center.ToGodot() + Vector3.Up * (0.5f * s.Box.Size.Y + 6f);
            Vector2 p = Place(top, size, out bool off);
            Diamond(p, 8f, Objective, s == Director.TargetStructure);
            Label(p, $"{s.Name[^1]}  {me.DistanceTo(s.Center.ToGodot()):0} m  {Mathf.CeilToInt(100f * s.Hp / s.MaxHp)}%", Objective, off);
        }

        foreach (var mate in mission.Lancemates)
        {
            if (mate.IsOut) continue;
            Vector3 head = mate.Volume(MechSection.Cockpit).Center.ToGodot() + Vector3.Up * 4f;
            Vector2 p = Place(head, size, out bool off);
            bool calling = mate.Ai?.HelpWanted != null;
            Color c = calling && (int)(Director.Clock * 3.0) % 2 == 0 ? Urgent : Friend;
            DrawColoredPolygon(new[] { p + new Vector2(0, 6), p + new Vector2(-6, -5), p + new Vector2(6, -5) }, c);
            Label(p, $"{mate.Name}  {me.DistanceTo(mate.Position.ToGodot()):0} m{(calling ? "  NEEDS SUPPORT" : "")}", c, off);
        }

        if (Director.TargetUnit is { } target && battle.Spotted(Mech.Unit.Team, target))
        {
            Vector3 centre = target.Volume(MechSection.Torso).Center.ToGodot();
            Vector2 p = Place(centre, size, out bool off);
            float half = off ? 10f : Mathf.Clamp(900f * target.Chassis.Scale / Mathf.Max(30f, Camera.GlobalPosition.DistanceTo(centre)) * 8f, 14f, 90f);
            Brackets(p, half, Enemy);
            string health = battle.Scan(Mech.Unit.Team, target) is { } scan ? $"  {Mathf.CeilToInt(100f * scan.Health)}%" : "";
            Label(p + new Vector2(0, half), $"{target.Name}  {me.DistanceTo(target.Position.ToGodot()):0} m{health}", Enemy, off);
        }
        else if (Director.TargetStructure is { } building)
        {
            Vector2 p = Place(building.Center.ToGodot(), size, out bool off);
            if (!off) Brackets(p, Mathf.Clamp(9000f / Mathf.Max(30f, Camera.GlobalPosition.DistanceTo(building.Center.ToGodot())), 14f, 110f), Objective);
        }

        // Clock, top right; the lance under it.
        string clock = mission.Reinforced ? "RELIEF LANCE ON THE FIELD" : $"RELIEF LANCE IN {(int)mission.TimeLeft / 60}:{(int)mission.TimeLeft % 60:00}";
        Right(size.X - 14f, 30f, clock, mission.Reinforced || mission.TimeLeft < 60f ? Enemy : Text, 20);
        float y = 54f;
        foreach (var t in mission.Targets)
        {
            Right(size.X - 14f, y, t.Destroyed ? $"{t.Name}  DESTROYED" : $"{t.Name}  {Mathf.CeilToInt(100f * t.Hp / t.MaxHp)}%", t.Destroyed ? Dim : Objective, 14);
            y += 18f;
        }
        y += 6f;
        foreach (var mate in mission.Lancemates)
        {
            string line = mate.IsOut ? $"{mate.Name}  {mate.Chassis.Name}  OUT"
                : $"{mate.Name}  {mate.Chassis.Name}  {Mathf.CeilToInt(100f * AiPilot.HealthFactor(mate))}%  {mate.Ai?.Order.Label}";
            Right(size.X - 14f, y, line, mate.IsOut ? Dim : mate.Ai?.HelpWanted != null ? Urgent : Friend, 14);
            y += 18f;
        }

        // Radio, top centre under the target readout.
        float ry = 104f;
        foreach (var (time, text, urgent) in Director.Radio)
        {
            double age = Director.Clock - time;
            if (age > MissionDirector.RadioLifetime) continue;
            var c = urgent ? Urgent : Text;
            c.A = (float)Mathf.Clamp(MissionDirector.RadioLifetime - age, 0.0, 1.0);
            float w = _font.GetStringSize(text, HorizontalAlignment.Left, -1, 16).X;
            Shadowed(new Vector2(0.5f * (size.X - w), ry), text, c, 16);
            ry += 20f;
        }
    }

    /// <summary>Screen position of a world point; out of view, pinned to the screen edge in its direction.</summary>
    private Vector2 Place(Vector3 world, Vector2 size, out bool off)
    {
        Vector2 centre = 0.5f * size, p = Camera.UnprojectPosition(world);
        bool behind = Camera.IsPositionBehind(world);
        if (behind) p = centre + (centre - p).Normalized() * (size.X + size.Y);
        off = behind || p.X < Inset || p.Y < Inset || p.X > size.X - Inset || p.Y > size.Y - Inset;
        if (!off) return p;
        Vector2 d = p - centre;
        float k = Mathf.Min((centre.X - Inset) / Mathf.Max(1e-3f, Mathf.Abs(d.X)), (centre.Y - Inset) / Mathf.Max(1e-3f, Mathf.Abs(d.Y)));
        return centre + d * Mathf.Min(1f, k);
    }

    private void Diamond(Vector2 p, float r, Color c, bool filled)
    {
        var pts = new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0), p + new Vector2(0, -r) };
        if (filled) DrawColoredPolygon(pts[..4], c);
        DrawPolyline(pts, c, 2f, true);
    }

    private void Brackets(Vector2 p, float half, Color c)
    {
        float arm = 0.35f * half;
        foreach (var sx in new[] { -1f, 1f })
        foreach (var sy in new[] { -1f, 1f })
        {
            Vector2 corner = p + new Vector2(sx * half, sy * half);
            DrawLine(corner, corner - new Vector2(sx * arm, 0), c, 2f, true);
            DrawLine(corner, corner - new Vector2(0, sy * arm), c, 2f, true);
        }
    }

    /// <summary>A label under a marker; at the screen edge it is pulled inward so it stays readable.</summary>
    private void Label(Vector2 p, string text, Color c, bool off)
    {
        float w = _font.GetStringSize(text, HorizontalAlignment.Left, -1, 13).X;
        var at = new Vector2(Mathf.Clamp(p.X - 0.5f * w, 8f, Size.X - w - 8f), Mathf.Min(p.Y + 24f, Size.Y - 10f));
        Shadowed(at, text, off ? new Color(c.R, c.G, c.B, 0.8f) : c, 13);
    }

    private void Right(float x, float y, string text, Color c, int fontSize) =>
        Shadowed(new Vector2(x - _font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X, y), text, c, fontSize);

    private void Shadowed(Vector2 at, string text, Color c, int fontSize)
    {
        DrawString(_font, at + Vector2.One, text, HorizontalAlignment.Left, -1, fontSize, new Color(0, 0, 0, 0.6f * c.A));
        DrawString(_font, at, text, HorizontalAlignment.Left, -1, fontSize, c);
    }
}
