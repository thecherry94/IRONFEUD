using System.Collections.Generic;
using Godot;
using IronFeud.Core;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Mech;

namespace IronFeud.Game;

/// <summary>
/// The player's side of a <see cref="RaidMission"/>: the selected target (T, whatever enemy or objective is nearest
/// the reticle), the order keys for the lancemates, the radio lines the HUD shows, and the result banner. The rules
/// are the mission's; this only turns keys into its orders and its notices into text.
/// </summary>
public partial class MissionDirector : Node
{
    public RaidMission Mission = null!;
    public PlayerMechController Pilot = null!;
    public CameraRig Camera = null!;
    public Hud Hud = null!;

    /// <summary>The selected enemy, or the selected objective (one or neither).</summary>
    public BattleUnit? TargetUnit { get; private set; }
    public Structure? TargetStructure { get; private set; }

    /// <summary>Radio lines, oldest first: when (session seconds), text, a call for support or not.</summary>
    public readonly List<(double Time, string Text, bool Urgent)> Radio = new();
    public double Clock { get; private set; }

    /// <summary>How far off the reticle a target may be to be picked, radians.</summary>
    private const float SelectCone = 0.21f;
    public const double RadioLifetime = 7.0;

    private bool _ended;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Mission.Notice += (text, about) => Say(text, about != null && about.Team == Mission.Leader.Team);
        Say($"Two objectives. The relief lance is {Mission.TimeLimit / 60f:0.#} minutes out.", false);
    }

    private void Say(string text, bool urgent = false)
    {
        Radio.Add((Clock, text, urgent));
        if (Radio.Count > 5) Radio.RemoveAt(0);
    }

    public override void _Process(double delta)
    {
        if (GetTree().Paused) return;
        Clock += delta;
        if (TargetUnit is { IsOut: true }) TargetUnit = null;
        if (TargetStructure is { Destroyed: true }) TargetStructure = null;
        if (_ended || Mission.State == MissionState.Running) return;
        _ended = true;
        bool won = Mission.State == MissionState.Won;
        Hud.ShowBanner(won ? "MISSION COMPLETE" : "MISSION FAILED", won ? new Color("7dffb0") : new Color("ff5a4a"),
            $"{Mission.Outcome} · {Mission.Battle.Time:0} s · R to fly it again · M next chassis");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsPressed() || e.IsEcho() || e is not InputEventKey) return;
        if (e.IsAction("target_select")) SelectTarget();
        else if (e.IsAction("order_form")) Say($"You: {Mission.FormUp()}");
        else if (e.IsAction("order_hold")) Say($"You: {Mission.HoldHere()}");
        else if (e.IsAction("order_free")) Say($"You: {Mission.Release()}");
        else if (e.IsAction("order_attack"))
        {
            if (TargetUnit != null) Say($"You: {Mission.Attack(TargetUnit)}");
            else if (TargetStructure != null) Say($"You: {Mission.Raze(TargetStructure)}");
            else Say("No target selected (T)");
        }
        else if (e.IsAction("order_objective"))
            Say(Mission.OtherObjective() is { } other ? $"You: {Mission.Raze(other)}" : "No objective left");
        else return;
        GetViewport().SetInputAsHandled();
    }

    /// <summary>
    /// Picks what is nearest the reticle within the cone: an enemy the lance can see, or a standing objective. Nothing
    /// there clears the selection.
    /// </summary>
    private void SelectTarget()
    {
        Vector3 eye = Camera.GlobalPosition, dir = Pilot.AimDirection;
        var battle = Mission.Battle;
        float best = SelectCone;
        BattleUnit? unit = null;
        Structure? structure = null;
        foreach (var u in battle.Units)
        {
            if (u.Team == Mission.Leader.Team || u.IsOut || !battle.Spotted(Mission.Leader.Team, u)) continue;
            float a = dir.AngleTo(u.Volume(MechSection.Torso).Center.ToGodot() - eye);
            if (a < best) { best = a; unit = u; structure = null; }
        }
        foreach (var s in battle.Structures)
        {
            if (s.Destroyed || s.Team == Mission.Leader.Team) continue;
            float a = dir.AngleTo(s.Center.ToGodot() - eye);
            if (a < best) { best = a; structure = s; unit = null; }
        }
        TargetUnit = unit;
        TargetStructure = structure;
        Say(unit != null ? $"Target: {unit.Name}" : structure != null ? $"Target: {structure.Name}" : "No target");
    }
}
