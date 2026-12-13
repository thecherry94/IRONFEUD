namespace IronFeud.Logic.AI;

/// <summary>
/// How good a pilot is at the craft, apart from its temperament (<see cref="Personality"/>). Low skill is made of
/// mistakes a human makes and an onlooker can see: shots that go wide, a moving target led badly, a slow first shot,
/// a trigger pulled before the guns are on, a mech run hot, an attacker noticed late, a fight left early. Nothing
/// is decided after a shot has left the barrel: a round that touches its target counts in full
/// (docs/packages/02-pilot-skill.md). <see cref="Specialist"/> is the pilot as it was before skill existed.
/// </summary>
/// <param name="AimError">Factor on the aim error.</param>
/// <param name="Lead">Share of the true lead on a moving target that the pilot applies (1 = all of it). Held at 1
/// for every level for now: the pilot lays one lead, the main gun's shell flight, for all its weapons, so its
/// lasers and machine guns already land behind a crossing target, and a pilot that leads less hits more with them
/// (measured: novice 29 %, specialist 5 % on a medium crossing at 200 m). Usable once each weapon is laid on its own lead.</param>
/// <param name="Reaction">Factor on the time from sighting a target to the first shot at it.</param>
/// <param name="Trigger">Factor on how far off the guns may be when the trigger is pulled (above 1: fires too soon).</param>
/// <param name="HeatOver">Added to the personality's heat limit: a green pilot fires itself hot.</param>
/// <param name="Notice">Seconds until a hit from something close that is not its target makes it think again.</param>
/// <param name="Awareness">Weight of "who is hurting me" and "who is behind me" when picking a target (tunnel vision below 1).</param>
/// <param name="RetreatAt">Health below which pulling back starts to appeal (a green pilot breaks off early).</param>
public sealed record PilotSkill(string Name, float AimError, float Lead, float Reaction, float Trigger, float HeatOver, float Notice, float Awareness, float RetreatAt)
{
    public static readonly PilotSkill Novice = new("Novice", 2.8f, 1f, 2.5f, 1.8f, 0.12f, 1.2f, 0.4f, 0.6f);
    public static readonly PilotSkill Cadet = new("Cadet", 1.7f, 1f, 1.8f, 1.35f, 0.08f, 0.8f, 0.6f, 0.52f);
    public static readonly PilotSkill Soldier = new("Soldier", 1.4f, 1f, 1.3f, 1.2f, 0.04f, 0.4f, 0.8f, 0.45f);
    public static readonly PilotSkill Specialist = new("Specialist", 1f, 1f, 1f, 1f, 0f, 0f, 1f, 0.45f);
    public static readonly PilotSkill Veteran = new("Veteran", 0.8f, 1f, 0.8f, 0.9f, 0f, 0f, 1f, 0.4f);

    public static readonly PilotSkill[] All = { Novice, Cadet, Soldier, Specialist, Veteran };

    public static PilotSkill? Named(string name)
    {
        foreach (var s in All) if (string.Equals(s.Name, name, System.StringComparison.OrdinalIgnoreCase)) return s;
        return null;
    }
}
