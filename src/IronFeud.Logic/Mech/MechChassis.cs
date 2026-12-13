using System;
using System.Numerics;
using IronFeud.Logic.Mech.Weapons;

namespace IronFeud.Logic.Mech;

public enum ChassisClass { Light, Medium, Heavy, Assault }

/// <summary>Body plan and look. Independent of the weight class, which sets size, speed and armour.</summary>
public enum MechModel
{
    /// <summary>The prototype's upright biped: boxy torso, hanging arms, forward knees.</summary>
    Bascinet,

    /// <summary>Chicken walker: a long, low hull with a nose cockpit, weapon pods instead of arms, digitigrade legs.</summary>
    Sicklefoot,

    /// <summary>Light jumper: an upright drum torso on tall digitigrade legs, thin arms ending in long barrels.</summary>
    Bodkin,

    /// <summary>Medium hull-down shooter: a high, level shoulder bar with the cockpit tucked just under it.</summary>
    Brigandine,

    /// <summary>Squat heavy breacher: short thick legs, wide stance, cockpit sunk between two shoulder humps.</summary>
    Harrow,

    /// <summary>Top-heavy assault fortress: stubby legs on huge feet, a wide chest, a visor slit under a brow plate.</summary>
    Barbican,

    /// <summary>Heavy walker pod: a long sloped hull on reverse-knee legs, a gun turret on its back, weapon pods for arms.</summary>
    Pavise,
}

public enum LegLayout
{
    /// <summary>Thigh, shin, flat foot; the knee points forward.</summary>
    Plantigrade,

    /// <summary>
    /// Thigh, shin, and a long raised foot bone (L3) held parallel to the thigh, walking on the toes: the knee points
    /// forward and the hock (ankle) backward, the "Z" leg of birds and chicken walkers.
    /// </summary>
    Digitigrade,
}

/// <summary>The rig joints a hit box can ride (see <see cref="BodyBox"/>).</summary>
public enum BodyJoint { Torso, Shoulder, Elbow, Hip, Knee, Ankle, Hock, Head }

/// <summary>
/// A hit box fitted to a block of the mech's model, in the frame of the joint that block follows (see
/// <see cref="MechChassis.BodyBoxes"/>). On a paired joint, <see cref="Side"/> 0 puts it on both sides (as defined on
/// the left, mirrored in x on the right), -1 on the left only, +1 on the right only. It belongs to that side's arm or
/// leg; a torso box names its <see cref="Section"/>.
/// </summary>
public struct BodyBox
{
    public BodyJoint Joint;
    public int Side;
    public Damage.MechSection Section;
    public Vector3 Center;
    public Vector3 Size;

    /// <summary>
    /// The box is given for exactly this side with its own section (boxes generated from the model, <see cref="HitData"/>):
    /// no mirroring, and <see cref="Section"/> holds for limb joints too.
    /// </summary>
    public bool Explicit;
}

/// <summary>A cover plate as a box in a shoulder's frame (see <see cref="MechChassis.ShoulderCover"/>).</summary>
public struct ShoulderPlate
{
    public Vector3 Center;
    public Vector3 Size;
}

/// <summary>
/// Everything that differs between mechs: kinematics, gait, rig dimensions, hit volumes, armour, hardpoints,
/// heat, plus the feel multipliers from the prototype's sliders. Each mech owns its own instance (the Godot side
/// writes the feel multipliers for live tuning). See docs/locomotion.md for what the gait constants mean.
/// Field defaults are the web prototype's walker (4.2 m/s); <see cref="Create"/> builds the game's mechs from a
/// model (body plan) and a weight class.
/// </summary>
public sealed class MechChassis
{
    public string Name = "Prototype";
    public ChassisClass Class = ChassisClass.Medium;
    public MechModel Model = MechModel.Bascinet;

    /// <summary>
    /// Rig size relative to the model's medium. All lengths below are already scaled; the gait's built-in lengths
    /// (lift, sway) and the rig's meshes are multiplied by it.
    /// </summary>
    public float Scale = 1f;

    // Body kinematics
    public float VMax = 4.2f;
    public float VRev = 1.8f;
    public float Accel = 1.5f;
    public float Decel = 2.8f;
    public float OmegaMax = 0.6f;
    public float OmegaAccel = 1.2f;
    public float TurnSpeedPenalty = 0.35f;
    public float TwistMax = 1.75f;
    public float TwistRate = 1.3f;
    public float AimMin = -0.35f;
    public float AimMax = 0.45f;
    public float AimRate = 0.8f;

    /// <summary>
    /// Arm aiming: the arms swing up to this far from the torso's aim (yaw ±20°, pitch ±25°) at
    /// <see cref="ArmRate"/>, 2.5x the torso twist rate (the genre's ratio), so arm weapons get onto a target before the
    /// torso does. Torso weapons fire along the torso.
    /// </summary>
    public float ArmYawMax = 0.35f, ArmPitchMax = 0.45f;

    public float ArmRate => 2.5f * TwistRate;

    // Gait. Duty blends from walking (Duty) to running (DutyRun) between RunStartSpeed and RunFullSpeed.
    public float Duty = 0.62f;
    public float DutyRun = 0.32f;
    public float RunStartSpeed = 5.2f;
    public float RunFullSpeed = 11.7f;
    public float DMax = 6.2f;
    public float FMin = 0.36f;
    public float AMax = 1.95f;

    // Legs. L3 is the raised foot bone of a digitigrade leg (0 for plantigrade). AnkleHeight is the height of the
    // IK end point above the ground when the foot is flat: the ankle, or the toe joint of a digitigrade leg.
    public LegLayout Legs = LegLayout.Plantigrade;
    public float L1 = 3.2f;
    public float L2 = 3.3f;
    public float L3;
    public float AnkleHeight = 0.62f;
    public float HipWidth = 1.6f;
    public float HipHeight = 5.75f;
    public float HipRootY = -0.15f;

    /// <summary>Foot pivots for heel-strike / toe-off: toe ahead of and heel behind the IK end point.</summary>
    public float ToeLength = 1.7f, HeelLength = 1.05f;

    /// <summary>Leg extension (hip-to-foot distance / leg length) with the foot under the hip; sets the hip height.</summary>
    public float StanceExtension = 0.766f;

    // Upper-body attachment points (MechRig builds the same hierarchy from these)
    public float TorsoBaseY = 0.55f;
    public float TorsoY = 0.6f;
    public Vector3 ShoulderOffset = new(2.4f, 1.9f, 0f);     // left arm mirrors X
    public Vector3 ElbowOffset = new(0.45f, -2.1f, 0f);      // left arm mirrors X
    public float AimOriginY = 1.2f;                            // torso-local height of the aim ray origin
    public Vector3 HeadOffset = new(0f, 2.75f, -1.0f);         // torso-local

    /// <summary>Gait arm swing multiplier (weapon pods on a hull barely swing).</summary>
    public float ArmSwing = 1f;

    /// <summary>
    /// How much of the gait reaches the upper body, per design (1 = the medium reference): the torso's counter-swing
    /// and roll with each step, the hips' shift over the stance leg, and the kick each footfall sends into the arm
    /// springs. A long gun arm or a tall torso turns the same angles into metres at the muzzle, so a gun platform
    /// carries itself steadier than a brawler. Unlike <see cref="Sway"/> and <see cref="Bob"/> (live feel dials the
    /// view overwrites every tick) these belong to the chassis.
    /// </summary>
    public float TorsoSwing = 1f, HipSway = 1f, ArmKick = 1f;

    /// <summary>How much rough ground ahead slows the mech (1 = fully; lights are nimble and keep their speed).</summary>
    public float RoughGroundCaution = 1f;

    /// <summary>
    /// The weapons, in fire-bit order (bit i fires <c>Loadout[i]</c>), each on a hardpoint of the body. Several weapons
    /// on one hardpoint stack (see <see cref="MountAnchor"/>); the muzzle sits the weapon's length ahead of its anchor.
    /// </summary>
    public MountDef[] Loadout = { new(WeaponSpec.Cannon, Hardpoint.RightArm), new(WeaponSpec.Laser, Hardpoint.LeftArm) };

    // Hardpoint anchors. Arms: the mount point in the elbow frame. Rack: the shoulder rack in the torso frame (its
    // side torso by x, left = -x). Chest: torso frame.
    public Vector3 RightArmMount = new(0f, 0.05f, -2f);
    public Vector3 LeftArmMount = new(0f, 0.1f, -2f);
    public Vector3 TorsoMount = new(1.1f, 1.7f, 0.3f);
    public Vector3 ChestMountLeft = new(-1.3f, 0.55f, -1.4f);
    public Vector3 ChestMountRight = new(1.3f, 0.55f, -1.4f);

    /// <summary>
    /// Point-defense turrets fitted (each shoots down ~1.5 enemy missiles a second within ~110 m, also over nearby
    /// teammates). One thins a volley; stopping one takes several, on this mech or across the lance.
    /// </summary>
    public int PointDefense;

    /// <summary>Where the first point-defense turret sits (torso frame); further turrets stack back. Rig only.</summary>
    public Vector3 PointDefenseMount = new(-1.1f, 1.75f, 0.4f);

    /// <summary>
    /// How far off it can be seen, as a share of a pilot's sight and radar range: small mechs are seen last (and, with
    /// the same sensors, see bigger ones first). Firing or a jet burn shows it at full size for a moment.
    /// </summary>
    public float Signature = 1f;

    /// <summary>
    /// A target designator: a completed lock also marks the target for the lance (see <see cref="Battle.BattleSim.Marked"/>).
    /// Lights carry one.
    /// </summary>
    public bool Designator;

    /// <summary>
    /// Carries an ECM jammer: it degrades, never blocks. Enemies inside its bubble lock slower, see less far on radar
    /// and share sightings late, and everyone near learns where the jammer is (see <see cref="Battle.BattleSim.Jammed"/>). The Sicklefoot light carries one.
    /// </summary>
    public bool Ecm;

    // Hit volumes (spheres). Torso/arms/legs from the prototype; the cockpit is a tiny sphere on the canopy glass.
    // The torso sphere is the envelope the centre and side torso spheres are derived from (MechPoseSolver); the legs'
    // radius covered both legs and now sizes one sphere per leg.
    public Vector3 TorsoHitOffset = new(0f, 1.2f, 0f);         // torso-local
    public float TorsoHitRadius = 2.4f;
    public Vector3 ArmHitOffset = new(0f, 0f, -1.7f);           // elbow-local (forearm)
    public float ArmHitRadius = 1.4f;
    public float LegsHitRadius = 2.0f;
    public Vector3 CockpitHitOffset = new(0f, 0.05f, -0.7f);  // head-local, just in front of the torso sphere
    public float CockpitHitRadius = 0.09f; // was 0.12, which only passed the cockpit test through a ray-sphere precision error

    /// <summary>
    /// Cover plates on the left shoulder (shoulder-local, the right one mirrored), part of that arm: hits on them strike
    /// the arm, not the core behind. The Bascinet's pauldrons, with a raised flange on the inner edge that screens the
    /// head and upper torso from the side; the rig draws exactly these boxes. A mech that twists a shoulder toward the
    /// fire takes it on the arm (and risks that arm's weapon) instead of the torso.
    /// </summary>
    /// <summary>
    /// Hit boxes fitted to the modelled body, on top of the section spheres: a shot at a visible thigh, shin, foot,
    /// upper arm or shoulder housing must land. Empty until a chassis has its model.
    /// </summary>
    public BodyBox[] BodyBoxes = System.Array.Empty<BodyBox>();

    public ShoulderPlate[] ShoulderCover =
    {
        new() { Center = new Vector3(-0.35f, 0.3f, 0f), Size = new Vector3(1.25f, 1.0f, 1.8f) },  // pauldron
        new() { Center = new Vector3(0.17f, 1.0f, -0.75f), Size = new Vector3(0.24f, 1.0f, 2.3f) },  // flange, swept forward to the canopy
    };

    /// <summary>
    /// Stability budget in impact points (a shell drains its damage, see <see cref="WeaponSpec.Impact"/>): grows with
    /// mass and stance. Drained, the aim wavers; emptied, the mech staggers (<see cref="MechSim.Stability"/>).
    /// </summary>
    public float StabilityMax = 70f;

    // Armour (section hit points)
    public float TorsoHp = 100f;

    /// <summary>
    /// Extra plate on the side torsos, as a factor on their share of <see cref="TorsoHp"/>: a chassis whose shoulder
    /// housings are part of its side torsos (hit boxes that used to be arm cover) carries their armour there.
    /// </summary>
    public float SideTorsoArmour = 1f;
    public float ArmHp = 45f;
    public float LegsHp = 70f;
    public float CockpitHp = 5f;

    /// <summary>
    /// Gyro-stabilised weapon mounts: the share of the body's motion (gait sway, torso springs, footfall and recoil
    /// kicks) the aim ray cancels. The torso still visibly moves; the guns stay on the pilot's line.
    /// </summary>
    public float AimStabilization = 0.85f;

    // Jump jets (JumpThrust 0 = none fitted)
    /// <summary>Upward acceleration while the jets burn, m/s²; must beat <see cref="MechLocomotion.Gravity"/>. 0 = no jets.</summary>
    public float JumpThrust;

    /// <summary>Seconds of burn on a full charge; it refills over <see cref="JumpRecharge"/> seconds on the ground.</summary>
    public float JumpFuel = 1.3f;
    public float JumpRecharge = 6f;

    /// <summary>Heat per second of burn.</summary>
    public float JumpHeat = 0.12f;

    /// <summary>Forward push while burning, m/s² along the legs' heading (the nozzles angle back): a jump carries you.</summary>
    public float JumpPush = 4f;

    public bool HasJumpJets => JumpThrust > 0f;


    // Damage effects
    public float CrippledSpeedFactor = 0.45f;
    public float CollapseDrop = 2.5f;
    public float CollapseTime = 1.4f;

    // Heat (unitless, weapons lock at >= 1)
    public float HeatStart = 0.1f;
    public float HeatFloor = 0.08f;
    public float HeatDissipation = 0.055f;
    public float HeatDissipationMovePenalty = 0.015f;

    // Feel multipliers (prototype sliders)
    public float Sway = 1f;
    public float Bob = 1f;
    public float Lift = 1f;
    public float Impact = 1f;
    public float Jank = 1f;

    public float LegLength => L1 + L2 + L3;

    /// <summary>0 = walking, 1 = fully running.</summary>
    public float RunBlend(float speed) => Core.MathUtil.Smoothstep(RunStartSpeed, RunFullSpeed, speed);

    /// <summary>Stance fraction at a given speed.</summary>
    public float DutyAt(float speed) => Core.MathUtil.Lerp(Duty, DutyRun, RunBlend(speed));

    /// <summary>The web prototype's walker, unchanged (4.2 m/s). Tests pin conventions against it.</summary>
    public static MechChassis Prototype() => new();

    public static MechChassis Light(MechModel model = MechModel.Bascinet) => Create(ChassisClass.Light, model);
    public static MechChassis Medium(MechModel model = MechModel.Bascinet) => Create(ChassisClass.Medium, model);
    public static MechChassis Heavy(MechModel model = MechModel.Bascinet) => Create(ChassisClass.Heavy, model);
    public static MechChassis Assault(MechModel model = MechModel.Bascinet) => Create(ChassisClass.Assault, model);

    /// <summary>
    /// A game mech, in three layers kept apart so a new chassis is mostly data: the model's <see cref="Body"/> (body plan
    /// at reference size: legs, frames, mounts, hit volumes, plates), the class's <see cref="ApplyClass"/> (size, speed,
    /// agility, armour, jets, heat) and the <see cref="ApplyLoadout"/> (weapons, rack, point defense, sensors).
    /// Speed bands: light 100-150 km/h, medium 60-100, heavy 50-70, assault 30-50.
    /// </summary>
    public static MechChassis Create(ChassisClass cls, MechModel model = MechModel.Bascinet)
    {
        var c = Body(model);
        c.Model = model;
        c.Class = cls;
        c.Name = $"{model} {cls}";
        ApplyClass(c, cls);
        ApplyLoadout(c, cls, model);
        ApplyDesign(c, model);
        if (cls == NativeClass(model)) ApplyOwnLoadout(c, model);
        c.FitGaitToLegs();
        c.ApplyModelArmour(model);
        return c;
    }

    /// <summary>The weight class a design is built for (rosters use these; <see cref="Create"/> builds any pairing).</summary>
    public static ChassisClass NativeClass(MechModel model) => model switch
    {
        MechModel.Sicklefoot or MechModel.Bodkin => ChassisClass.Light,
        MechModel.Bascinet or MechModel.Brigandine => ChassisClass.Medium,
        MechModel.Harrow or MechModel.Pavise => ChassisClass.Heavy,
        MechModel.Barbican => ChassisClass.Assault,
        _ => throw new ArgumentOutOfRangeException(nameof(model)),
    };

    /// <summary>A design in its own weight class.</summary>
    public static MechChassis Design(MechModel model) => Create(NativeClass(model), model);

    /// <summary>The body plan at its reference (medium) size.</summary>
    public static MechChassis Body(MechModel model)
    {
        var c = HandBody(model);
        HitData.Apply(c, model);
        return c;
    }

    /// <summary>The body as written here, before the model's generated hit volumes replace the hand-set ones.</summary>
    private static MechChassis HandBody(MechModel model) => model switch
    {
        MechModel.Bascinet => BascinetBody(),
        MechModel.Sicklefoot => SicklefootBody(),
        MechModel.Bodkin => BodkinBody(),
        MechModel.Brigandine => BrigandineBody(),
        MechModel.Harrow => HarrowBody(),
        MechModel.Pavise => PaviseBody(),
        MechModel.Barbican => BarbicanBody(),
        _ => throw new ArgumentOutOfRangeException(nameof(model)),
    };

    /// <summary>
    /// Per-design quirks on top of the class: agility within the class band, armour split, loadout. Quirks waiting for
    /// systems that don't exist yet (stability, bracing, shoving, melee, logistics) are noted on each design.
    /// </summary>
    /// <summary>
    /// A design's own weapons, in its own weight class (the class loadouts above stay for a design built in another
    /// class). The roster plan gives every chassis its own loadout so that no two fight alike
    /// (art/chassis/ROSTER.md); the arms keep fire bits 0 and 1. Chassis not listed keep their class's loadout.
    /// </summary>
    private static void ApplyOwnLoadout(MechChassis c, MechModel model)
    {
        float s = c.Scale;
        MountDef At(WeaponSpec w, Hardpoint h, Vector3 reference) => new MountDef(w, h) { Position = reference * s };
        switch (model)
        {
            case MechModel.Harrow:
                // The line trooper: the big gun, a laser in the hand arm, the launcher, two machine guns for what gets close.
                c.Loadout =
                [
                    new(WeaponSpec.HeavyCannon, Hardpoint.RightArm), new(WeaponSpec.Laser, Hardpoint.LeftArm), new(WeaponSpec.ArcMissiles, Hardpoint.Rack),
                    At(WeaponSpec.MachineGun, Hardpoint.Centre, c.ChestMountLeft / s), new(WeaponSpec.MachineGun, Hardpoint.ChestRight),
                ];
                break;
            case MechModel.Pavise:
                // An energy boat: a particle cannon in each pod, an autocannon in the back turret, two small lasers under the
                // nose. No missiles. It runs hot.
                c.Loadout =
                [
                    new(WeaponSpec.ParticleCannon, Hardpoint.RightArm), new(WeaponSpec.ParticleCannon, Hardpoint.LeftArm),
                    At(WeaponSpec.Autocannon, Hardpoint.Centre, new Vector3(0f, 3.435f, 0.35f)),
                    At(WeaponSpec.SmallLaser, Hardpoint.Centre, c.ChestMountLeft / s + new Vector3(-0.25f, 0f, 0f)),
                    At(WeaponSpec.SmallLaser, Hardpoint.Centre, c.ChestMountLeft / s + new Vector3(0.25f, 0f, 0f)),
                ];
                break;
            case MechModel.Bascinet:
                // The jumper: its rifle, a pulse laser on the other arm, a rocket pod on the pack for the pass, two small guns.
                c.Loadout =
                [
                    new(WeaponSpec.HeavyCannon, Hardpoint.RightArm), new(WeaponSpec.PulseLaser, Hardpoint.LeftArm), new(WeaponSpec.RocketPod, Hardpoint.Rack),
                    new(WeaponSpec.SmallLaser, Hardpoint.ChestLeft), new(WeaponSpec.MachineGun, Hardpoint.ChestRight),
                ];
                break;
            case MechModel.Brigandine:
                // The gun platform: two guns in each arm, one over the other, a machine gun in the hull. No missiles.
                c.Loadout =
                [
                    new(WeaponSpec.ParticleCannon, Hardpoint.RightArm), new(WeaponSpec.Laser, Hardpoint.LeftArm),
                    At(WeaponSpec.Autocannon, Hardpoint.RightArm, c.ChestMountRight / s), At(WeaponSpec.Autocannon, Hardpoint.LeftArm, c.ChestMountLeft / s),
                    At(WeaponSpec.MachineGun, Hardpoint.Centre, new Vector3(0f, 0.9f, -1.3f)),
                ];
                break;
            case MechModel.Sicklefoot:
                // The scout: a flamethrower under the nose, a pulse laser on each wing, a rocket pod, a small laser.
                c.Loadout =
                [
                    new(WeaponSpec.PulseLaser, Hardpoint.RightArm), new(WeaponSpec.PulseLaser, Hardpoint.LeftArm), new(WeaponSpec.RocketPod, Hardpoint.Rack),
                    At(WeaponSpec.Flamethrower, Hardpoint.Centre, c.ChestMountLeft / s), new(WeaponSpec.SmallLaser, Hardpoint.ChestRight),
                ];
                break;
        }
    }

    private static void ApplyDesign(MechChassis c, MechModel model)
    {
        switch (model)
        {
            case MechModel.Bodkin:
                // Both chest guns sit under the windscreen, in the centre torso.
                c.Move(Hardpoint.ChestLeft, 0, Hardpoint.Centre, c.ChestMountLeft / c.Scale);
                c.Move(Hardpoint.ChestRight, 0, Hardpoint.Centre, c.ChestMountRight / c.Scale);
                // The roster's best jumper and widest twist; fragile legs, a small reactor that runs hot.
                // Later: mid-air heading change, landing strikes (melee).
                c.TwistMax = 2.0f;
                c.JumpFuel = 1.7f;
                c.JumpThrust = 26f;
                c.LegsHp *= 0.85f;
                c.HeatDissipation -= 0.006f;
                c.StabilityMax *= 0.9f; // tall and light on its feet
                break;
            case MechModel.Brigandine:
                // Arms ride high under the shoulder bar: when its eyes clear a crest, so do its guns, with little torso
                // showing. Particle cannon and autocannon (the hull-down shooter's long, fast guns).
                c.SetWeapons(WeaponSpec.ParticleCannon, WeaponSpec.Autocannon);
                // Two guns in each arm, one over the other: the chest guns move under the arm guns.
                c.Move(Hardpoint.ChestLeft, 0, Hardpoint.LeftArm, c.ChestMountLeft / c.Scale);
                c.Move(Hardpoint.ChestRight, 0, Hardpoint.RightArm, c.ChestMountRight / c.Scale);
                // Its particle cannon runs hot: better sinks keep it out of the running-hot band (without them a
                // brawling Brigandine lost the shipped 1v1 28-12 once running hot cost speed and aim).
                c.HeatDissipation += 0.0025f;
                break;
            case MechModel.Pavise:
                // The main gun rides in the turret on its back (centre torso); the pods carry the second gun and the
                // first chest gun; the other chest gun sits under the nose.
                c.Move(Hardpoint.ChestRight, 0, Hardpoint.Centre, c.ChestMountRight / c.Scale);
                c.Move(Hardpoint.RightArm, 0, Hardpoint.Centre, new Vector3(0f, 3.435f, 0.35f));
                c.Move(Hardpoint.ChestLeft, 0, Hardpoint.RightArm, c.RightArmMount / c.Scale);
                c.TwistMax = 1.3f;
                c.StabilityMax *= 1.1f;
                break;
            case MechModel.Sicklefoot:
                // No arms: the left-arm weapon is the chin gun under the nose; a pod on each stub wing.
                c.Move(Hardpoint.LeftArm, 0, Hardpoint.Centre, c.ChestMountLeft / c.Scale);
                c.Move(Hardpoint.ChestLeft, 0, Hardpoint.LeftArm, c.LeftArmMount / c.Scale);
                break;
            case MechModel.Harrow:
                // The first chest gun sits in the belly, on the centre line.
                c.Move(Hardpoint.ChestLeft, 0, Hardpoint.Centre, c.ChestMountLeft / c.Scale);
                // Slow, narrow twist (lights inside its arc are safe), quick off the mark, a heavy front, hard to stagger.
                // Later: cover breaking, shoves, thin rear plate.
                c.TwistMax = 1.25f;
                c.TwistRate = 1.3f;
                c.Accel *= 1.3f;
                c.TorsoHp *= 1.1f;
                c.StabilityMax *= 1.25f; // low and wide: hard to rock
                break;
            case MechModel.Barbican:
                // The slowest, narrowest twist in the roster, the most armour, the steadiest; a cowled visor. Later:
                // bracing, logistics cost, short sensors.
                // Its weapons: the chest pair becomes a chin battery in the centre torso; the main gun leaves the arm
                // for the right side torso, high beside the cockpit (it aims with the torso and outlives the arm); a
                // second left-arm weapon, if it has one, moves to the emptied right gun pod.
                c.Move(Hardpoint.ChestLeft, 0, Hardpoint.Centre, c.ChestMountLeft / c.Scale);
                c.Move(Hardpoint.ChestRight, 0, Hardpoint.Centre, c.ChestMountRight / c.Scale);
                c.Move(Hardpoint.RightArm, 0, Hardpoint.ChestRight, new Vector3(2.115f, 2.31f, -2.31f));
                c.Move(Hardpoint.LeftArm, 1, Hardpoint.RightArm, c.RightArmMount / c.Scale);
                c.TwistMax = 1.05f;
                c.TwistRate = 1.1f;
                c.TorsoHp *= 1.1f;
                c.ArmHp *= 1.1f;
                c.StabilityMax *= 1.25f; // huge feet, low centre of mass
                break;
        }
    }

    /// <summary>Weight-class stats: size, speed and agility, armour, jets, heat sinks.</summary>
    private static void ApplyClass(MechChassis c, ChassisClass cls)
    {
        switch (cls)
        {
            case ChassisClass.Light:
                c.Steadier(0.8f, 0.9f, 0.8f);
                // Small, leggy and very fast: quick turns and twist, thin armour. Legs 10 % longer relative to the body.
                c.Scaled(0.72f);
                c.L1 *= 1.1f;
                c.L2 *= 1.1f;
                c.L3 *= 1.1f;
                c.FMin = 0.6f;
                c.SetSpeed(36f, rev: 8f, accel: 10f, decel: 16f, omega: 1.8f, omegaAccel: 5f, twistRate: 3f, aimRate: 1.6f);
                // Agile at speed (1.26 rad/s flat out, a 29 m circle): enough to out-turn a heavy's or an assault's
                // legs up close and get at their rear armour.
                c.TurnSpeedPenalty = 0.3f;
                // Jets: ~23 m on a full burn (enough to vault an assault), a hop over a crest on a tap.
                c.JumpThrust = 24f;
                c.JumpFuel = 1.4f;
                c.JumpRecharge = 5f;
                c.JumpHeat = 0.1f;
                c.SetArmour(60f, 30f, 45f, 4f);
                c.RoughGroundCaution = 0.5f;
                c.HeatDissipation = 0.06f;
                c.CollapseTime = 1.1f;
                break;
            case ChassisClass.Medium:
                c.Steadier(0.7f, 0.8f, 0.7f);
                // Quick to reposition, and one hard-hitting gun.
                c.SetSpeed(22f, rev: 6f, accel: 6f, decel: 10f, omega: 1.1f, omegaAccel: 3f, twistRate: 2f, aimRate: 1.2f);
                c.RoughGroundCaution = 0.8f;
                c.TurnSpeedPenalty = 0.5f;
                // Jets: ~13 m on a full burn, enough to pop up over a crest, fire and drop back behind it.
                c.JumpThrust = 21f;
                c.JumpFuel = 1.3f;
                c.JumpRecharge = 6f;
                c.JumpHeat = 0.12f;
                break;
            case ChassisClass.Heavy:
                c.Steadier(0.55f, 0.7f, 0.5f);
                // Bigger and tougher, a ponderous run.
                c.Scaled(1.15f);
                c.SetSpeed(16.5f, rev: 4.5f, accel: 4f, decel: 7f, omega: 0.65f, omegaAccel: 2f, twistRate: 1.2f, aimRate: 1f);
                c.TurnSpeedPenalty = 0.45f;
                c.SetArmour(140f, 60f, 95f, 6f);
                c.HeatDissipation = 0.065f; // big guns need big heat sinks
                c.CollapseTime = 1.7f;
                break;
            case ChassisClass.Assault:
                c.Steadier(0.5f, 0.65f, 0.45f);
                // The wall: never quite breaks into a run, heaviest armour.
                // Sluggish by design (Philipp, 2026-12-12): legs 24 deg/s, torso 46 deg/s. Its back is there for whoever gets
                // round it; what it faces gets the most firepower in the game.
                c.Scaled(1.3f);
                c.SetSpeed(11f, rev: 3.5f, accel: 2.8f, decel: 5f, omega: 0.42f, omegaAccel: 1.5f, twistRate: 0.8f, aimRate: 0.9f);
                c.TurnSpeedPenalty = 0.4f;
                c.SetArmour(180f, 75f, 120f, 7f);
                c.HeatDissipation = 0.09f; // the most guns on the field, and the sinks to run them
                c.CollapseTime = 2f;
                break;
        }
        // 4-6 weapons a mech (the loadouts below) cut the mean lance battle from 91 to 74 s: armour up 20 % to match.
        float fitted = FittedArmour(cls);
        c.TorsoHp *= LoadoutArmour * fitted;
        c.ArmHp *= LoadoutArmour * fitted;
        c.LegsHp *= LoadoutArmour * fitted;
        c.Signature = cls switch { ChassisClass.Light => 0.6f, ChassisClass.Medium => 0.8f, ChassisClass.Assault => 1.15f, _ => 1f };
        c.StabilityMax = cls switch { ChassisClass.Light => 40f, ChassisClass.Medium => 70f, ChassisClass.Heavy => 100f, _ => 135f };
        // Torso twist range narrows with weight (the genre's numbers: assaults +-62-90 deg, lights far wider), so a light
        // inside an assault's arc is safe and a big mech must turn its legs to follow one. The rate already falls with
        // tonnage^-0.75 (light 3, medium 2, heavy 1.5, assault 1.2 rad/s).
        c.TwistMax = cls switch { ChassisClass.Light => 1.9f, ChassisClass.Medium => 1.75f, ChassisClass.Heavy => 1.45f, _ => 1.15f };
    }

    /// <summary>Weapons, shoulder rack, point defense and sensor kit for a model in a class.</summary>
    private static void ApplyLoadout(MechChassis c, ChassisClass cls, MechModel model)
    {
        bool sf = model == MechModel.Sicklefoot;
        switch (cls)
        {
            // Sicklefoot light: machine guns and a flamethrower (heat it, then shred what the plates don't cover);
            // Bascinet light: incendiary cannon and pulse laser.
            case ChassisClass.Light:
                if (sf) c.SetWeapons(WeaponSpec.MachineGun, WeaponSpec.Flamethrower);
                else c.SetWeapons(WeaponSpec.IncendiaryCannon, WeaponSpec.PulseLaser);
                break;
            case ChassisClass.Medium:
                if (sf) c.SetWeapons(WeaponSpec.ParticleCannon, WeaponSpec.Autocannon);
                else c.SetWeapons(WeaponSpec.HeavyCannon, WeaponSpec.Laser);
                break;
            case ChassisClass.Heavy:
                c.SetWeapons(sf ? WeaponSpec.ParticleCannon : WeaponSpec.HeavyCannon, WeaponSpec.HeavyLaser);
                break;
            case ChassisClass.Assault:
                c.SetWeapons(WeaponSpec.SiegeCannon, sf ? WeaponSpec.ParticleCannon : WeaponSpec.HeavyLaser);
                break;
        }
        // Shoulder racks and point defense: lights a rocket pod for in-close bursts, mediums a strike rack, heavies
        // the guided arc missiles (their support role), assaults one point-defense turret (and a strike rack, below). A Bascinet medium with a
        // second turret made every default lance a two-turret screen that shot down ~3/4 of arc volleys.
        WeaponSpec? rack = cls switch
        {
            ChassisClass.Light => WeaponSpec.RocketPod,
            ChassisClass.Medium => WeaponSpec.StrikeRack,
            ChassisClass.Heavy => WeaponSpec.ArcMissiles,
            _ => null,
        };
        if (rack != null) c.Loadout = [.. c.Loadout, new MountDef(rack, Hardpoint.Rack)];
        // Chest guns and second arm weapons: lights, mediums and heavies 5 weapons, assaults 6, every mech mixing
        // weapon families (energy pays in heat, guns and racks in rounds).
        MountDef[] extra = cls switch
        {
            // Lights: a pulse laser and a small laser (one small laser left them out-gunned: kills 0.69 -> 0.45 a game
            // when everyone else armed up; two small lasers, once armour rose 20 %, 0.36).
            ChassisClass.Light => [new(WeaponSpec.PulseLaser, Hardpoint.ChestLeft), new(WeaponSpec.SmallLaser, Hardpoint.ChestRight)],
            ChassisClass.Medium => [new(WeaponSpec.SmallLaser, Hardpoint.ChestLeft), new(WeaponSpec.MachineGun, Hardpoint.ChestRight)],
            ChassisClass.Heavy => [new(WeaponSpec.Laser, Hardpoint.ChestLeft), new(WeaponSpec.MachineGun, Hardpoint.ChestRight)],
            _ => [new(WeaponSpec.Laser, Hardpoint.ChestLeft), new(WeaponSpec.Laser, Hardpoint.ChestRight),
                  new(WeaponSpec.StrikeRack, Hardpoint.Rack), new(WeaponSpec.HeavyCannon, Hardpoint.LeftArm)],
        };
        c.Loadout = [.. c.Loadout, .. extra];
        c.PointDefense = cls == ChassisClass.Assault ? 1 : 0;
        c.Designator = cls == ChassisClass.Light;
        c.Ecm = cls == ChassisClass.Light && sf;
    }

    /// <summary>
    /// Sicklefoot at medium size: a long, low hull carried forward of the hips, cockpit in the nose, weapon pods on
    /// short side pylons, digitigrade legs. About a metre lower than the Bascinet but longer.
    /// </summary>
    private static MechChassis SicklefootBody() => new()
    {
        Legs = LegLayout.Digitigrade,
        L1 = 2.3f,
        L2 = 3.0f,
        L3 = 1.9f,
        AnkleHeight = 0.35f,
        HipWidth = 1.6f,
        HipRootY = -0.1f,
        StanceExtension = 0.72f,
        ToeLength = 1.0f,
        HeelLength = 0.35f,

        TorsoBaseY = 0.45f,
        TorsoY = 0.55f,
        ShoulderOffset = new Vector3(2.153f, 0.486f, -0.417f),
        ElbowOffset = new Vector3(0.625f, -0.139f, -0.139f),
        AimOriginY = 0.9f,
        HeadOffset = new Vector3(0f, 1.319f, -2.083f),
        ArmSwing = 0.25f,
        TwistMax = 1.9f,

        RightArmMount = new Vector3(0f, 0f, -1.042f),
        LeftArmMount = new Vector3(0f, 0f, -1.042f),

        ChestMountLeft = new Vector3(0f, -0.486f, -3.056f),
        ChestMountRight = new Vector3(0.764f, 0.417f, -3.819f),
        TorsoHitOffset = new Vector3(0f, 0.9f, -0.4f),
        TorsoHitRadius = 2f,
        ArmHitOffset = new Vector3(0f, 0f, -0.3f),
        ArmHitRadius = 0.8f,
        CockpitHitOffset = new Vector3(0f, 0.2f, -0.3f),
        CockpitHitRadius = 0.08f, // its head juts out of the torso sphere: no shield round the canopy, so a smaller window
        ShoulderCover = System.Array.Empty<ShoulderPlate>(), // weapon pods on bare pylons: nothing screens the hull
        CollapseDrop = 2.8f,
        TorsoMount = new Vector3(0.35f, 1.694f, 1.806f),
    };

    /// <summary>
    /// Bodkin at reference size: an upright drum torso on tall digitigrade legs, the cockpit on its front face, thin arms
    /// hanging from high shoulders with long-barrelled forearms reaching forward. Taller and narrower than a Sicklefoot.
    /// </summary>
    private static MechChassis BodkinBody() => new()
    {
        Legs = LegLayout.Digitigrade,
        L1 = 2.5f,
        L2 = 3.3f,
        L3 = 2.1f,
        AnkleHeight = 0.35f,
        HipWidth = 1.18f,
        HipRootY = -0.1f,
        StanceExtension = 0.74f,
        ToeLength = 1.05f,
        HeelLength = 0.35f,

        TorsoBaseY = 0.45f,
        TorsoY = 0.5f,
        ShoulderOffset = new Vector3(2.083f, 1.806f, -0.139f),
        ElbowOffset = new Vector3(0.347f, -1.25f, 0f),
        AimOriginY = 1.1f,
        HeadOffset = new Vector3(0f, 0.764f, -2.569f),
        ArmSwing = 0.6f,

        RightArmMount = new Vector3(0f, -0.139f, -0.694f),
        LeftArmMount = new Vector3(0f, 0.347f, -0.972f),
        TorsoMount = new Vector3(0.35f, 3.222f, 0.694f),

        ChestMountLeft = new Vector3(-0.625f, 0.861f, -2.639f),
        ChestMountRight = new Vector3(0.625f, 0.861f, -2.639f),
        TorsoHitOffset = new Vector3(0f, 1.9f, -0.4f),
        TorsoHitRadius = 1.9f,
        ArmHitOffset = new Vector3(0f, 0f, -0.6f),
        ArmHitRadius = 0.8f,
        LegsHitRadius = 1.8f,
        CockpitHitOffset = new Vector3(0f, 1.6f, 0.3f),
        CockpitHitRadius = 0.09f,
        ShoulderCover = System.Array.Empty<ShoulderPlate>(),
        CollapseDrop = 2.7f,
    };

    /// <summary>
    /// Bascinet at reference size: the "jumper" (picked at gate 1, 2026-12-12). Long open legs under a short V-shaped
    /// torso; wide, high shoulders with a tall jet nacelle behind each (fixed to the torso), a small head sunk forward
    /// between them, slim arms with the guns slung under the forearms. Its legs keep the reference lengths.
    /// </summary>
    private static MechChassis BascinetBody() => new()
    {
        HipWidth = 1.15f,
        TorsoY = 0.55f,
        ShoulderOffset = new Vector3(2.15f, 2.45f, 0f),
        ElbowOffset = new Vector3(0.25f, -1.9f, -0.1f),
        HeadOffset = new Vector3(0f, 3.3f, -0.3f),
        RightArmMount = new Vector3(0f, -0.57f, -0.47f),
        LeftArmMount = new Vector3(0f, 0.5f, -0.9f),
        TorsoMount = new Vector3(0.35f, 3.15f, 1.6f),
        ChestMountLeft = new Vector3(-0.75f, 1.9f, -1f),
        ChestMountRight = new Vector3(0.6f, 0.7f, -0.75f),
        // The shoulder yokes and nacelles are part of the torso: nothing rides the arms.
        ShoulderCover = System.Array.Empty<ShoulderPlate>(),
        // A slim body: small section spheres as a core, boxes fitted to the model's blocks (measured from
        // assets/mechs/bascinet.glb) for the open legs, the strut arms, the yokes and the nacelles.
        TorsoHitOffset = new Vector3(0f, 1.6f, 0f),
        TorsoHitRadius = 2.1f,
        ArmHitOffset = new Vector3(0f, 0f, -1f),
        ArmHitRadius = 0.9f,
        LegsHitRadius = 1.6f,
        CockpitHitOffset = new Vector3(0f, 0.1f, -0.45f),
        CockpitHitRadius = 0.075f, // the helmet stands clear of the torso: a smaller window, as on the Sicklefoot
    };

    /// <summary>
    /// Brigandine at reference size: Bascinet-like legs under a torso whose shoulder joints sit on a high, level bar
    /// above the cockpit, which is tucked in just under it; the arms hang from the bar and their forearm guns ride high.
    /// </summary>
    private static MechChassis BrigandineBody() => new()
    {
        L1 = 3.3f,
        L2 = 3.4f,
        HipWidth = 1.55f,
        TorsoBaseY = 0.55f,
        TorsoY = 0.55f,
        ShoulderOffset = new Vector3(2.75f, 2.35f, 0f),
        ElbowOffset = new Vector3(0.5f, 0f, -0.3f),
        AimOriginY = 2f,
        HeadOffset = new Vector3(0f, 3.25f, -0.55f),
        ArmSwing = 0.3f,

        RightArmMount = new Vector3(0f, 0.4f, -1.35f),
        LeftArmMount = new Vector3(0f, 0.4f, -1.35f),
        TorsoMount = new Vector3(0.35f, 2.6f, 1.15f),
        PointDefenseMount = new Vector3(1.4f, 3.2f, 0.6f),

        ChestMountLeft = new Vector3(0f, -0.42f, -1.35f),
        ChestMountRight = new Vector3(0f, -0.42f, -1.35f),
        TorsoHitOffset = new Vector3(0f, 1.5f, 0f),
        TorsoHitRadius = 2.2f,
        ArmHitOffset = new Vector3(0f, 0f, -0.2f),
        ArmHitRadius = 1.1f,
        CockpitHitOffset = new Vector3(0f, 0.1f, -0.45f),
        CockpitHitRadius = 0.08f, // the dome stands clear on top of the barrel
        ShoulderCover = System.Array.Empty<ShoulderPlate>(),
        CollapseDrop = 2.5f,
    };

    /// <summary>
    /// Pavise at reference size (added 2026-12-12; the "prow" variant kept from Harrow's first gate): a walker pod. A
    /// long hull carried forward of the hips on reverse-knee legs, its front a sloped prow with a glazed top; a gun
    /// turret on its back; a weapon pod on a drum either side instead of arms.
    /// </summary>
    private static MechChassis PaviseBody() => new()
    {
        Legs = LegLayout.Digitigrade,
        L1 = 2.3f,
        L2 = 2.9f, // a long shin, as on the Sicklefoot: with thigh and shin equal the knee folded past its limit on rough ground
        L3 = 2.0f,
        AnkleHeight = 0.7f,
        HipWidth = 2.0f,
        HipRootY = -0.15f,
        StanceExtension = 0.8f, // stands tall on its reverse knees: at 0.72 the knees folded past their limit on rough ground
        ToeLength = 2.17f,
        HeelLength = 0.96f,

        TorsoBaseY = 0.61f,
        TorsoY = 0.48f,
        ShoulderOffset = new Vector3(2.65f, 1.17f, -0.52f),
        ElbowOffset = new Vector3(0.65f, -0.22f, 0f),
        AimOriginY = 1.3f,
        HeadOffset = new Vector3(0f, 1.96f, -2.61f),
        ArmSwing = 0.2f,

        RightArmMount = new Vector3(0f, 0.087f, -1.74f),
        LeftArmMount = new Vector3(0f, 0.087f, -1.74f),
        TorsoMount = new Vector3(0.35f, 2.96f, 1.65f), // the rack on the rear deck
        PointDefenseMount = new Vector3(-1.2f, 2.4f, 1.2f),

        ChestMountLeft = new Vector3(0f, 0.39f, -3.83f),
        ChestMountRight = new Vector3(0f, 0.39f, -3.83f),
        TorsoHitOffset = new Vector3(0f, 1.3f, -0.4f),
        TorsoHitRadius = 2.6f,
        ArmHitOffset = new Vector3(0f, 0f, -0.2f),
        ArmHitRadius = 1.2f,
        LegsHitRadius = 2.1f,
        CockpitHitOffset = new Vector3(0f, 0f, 0f),
        CockpitHitRadius = 0.1f,
        ShoulderCover = System.Array.Empty<ShoulderPlate>(),
        CollapseDrop = 2.4f,
    };

    /// <summary>
    /// Harrow at reference size: short thick legs on a wide stance, a broad torso with two raised shoulder humps and the
    /// cockpit sunk between them; heavy forearms with the guns above the fists. The humps are cover plates (part of
    /// the arms), screening the cockpit from the side.
    /// </summary>
    private static MechChassis HarrowBody() => new()
    {
        // Proportions of the 2026-12 redesign ("gun shoulder", art/chassis/harrow.py): a taller, wider upper body on
        // shorter legs, hips at about half the height instead of 62 %.
        L1 = 2.7f,
        L2 = 2.83f,
        AnkleHeight = 0.7f,
        HipWidth = 1.52f,
        HipRootY = -0.2f,
        StanceExtension = 0.75f, // crouched deep in its legs: shorter, straighter legs left too little bend for trenches
        ToeLength = 1.9f,
        HeelLength = 1.25f,

        TorsoBaseY = 0.696f,
        TorsoY = 0.609f,
        ShoulderOffset = new Vector3(3.043f, 2.348f, 0f),
        ElbowOffset = new Vector3(0.304f, -2f, 0.087f),
        AimOriginY = 1.3f,
        HeadOffset = new Vector3(0f, 3.26f, -0.652f),
        // A gun platform: it carries the cannon a little steadier than its class. With the reference values the taller
        // torso and long gun arm swayed the shoulders 0.76 m and swung the gun arm 23 degrees per step.
        ArmSwing = 0.5f,
        TorsoSwing = 0.9f,
        HipSway = 0.85f,
        ArmKick = 0.8f,

        RightArmMount = new Vector3(0f, 0f, -1.13f),
        LeftArmMount = new Vector3(0f, 0.652f, -1.043f),
        TorsoMount = new Vector3(-2.87f, 4.348f, 0.609f),
        PointDefenseMount = new Vector3(0f, 2.2f, 0.9f),

        ChestMountLeft = new Vector3(0f, 0.435f, -1.609f),
        ChestMountRight = new Vector3(1.13f, 0.174f, -1.391f),
        TorsoHitOffset = new Vector3(0f, 1.7f, 0f),
        TorsoHitRadius = 2.6f,
        // The limbs' spheres shrink to a core inside the model (the forearm, the knee): the boxes below carry the shape.
        ArmHitOffset = new Vector3(0f, 0f, -1.3f),
        ArmHitRadius = 1.1f,
        LegsHitRadius = 2.1f,
        CockpitHitOffset = new Vector3(0f, 0.05f, -0.75f),
        CockpitHitRadius = 0.1f,
        // The shoulder housings are part of the torso now (fixed over the arm's ball joint), and the limbs are boxes
        // fitted to the model's blocks (measured from assets/mechs/harrow.glb, at reference size).
        ShoulderCover = System.Array.Empty<ShoulderPlate>(),
        CollapseDrop = 2.2f,
    };

    /// <summary>
    /// Barbican at reference size: the "hunch" (picked 2026-12-12; the modelled "carapace" shell was rejected). A
    /// forward-leaning hulk: the chest is a prow thrust out over the hips with the cockpit slit low in its face and a
    /// reactor hump on its back; square shoulder blocks level with the hump, long arms hanging from under them with gun
    /// pods at hip height; a waist stepping down to armoured hips; short heavy legs. Its weapons are placed in
    /// <see cref="ApplyDesign"/>: the siege cannon is built into the right side torso, high beside the cockpit.
    /// </summary>
    private static MechChassis BarbicanBody() => new()
    {
        L1 = 2.15f,
        L2 = 2.15f,
        AnkleHeight = 0.8f,
        HipWidth = 1.92f,
        HipRootY = -0.2f,
        StanceExtension = 0.75f, // crouched: stubby legs need bend in reserve for trenches and mounds
        ToeLength = 2.3f,
        HeelLength = 1.3f,

        TorsoBaseY = 0.77f,
        TorsoY = 0.615f,
        ShoulderOffset = new Vector3(3.85f, 2.08f, -0.15f),
        ElbowOffset = new Vector3(0.31f, -2.31f, -0.385f), // long arms: the gun pods hang at hip height
        AimOriginY = 1.8f,
        HeadOffset = new Vector3(0f, 1.69f, -2.85f),
        ArmSwing = 0.5f,

        RightArmMount = new Vector3(0f, 0f, -2.385f), // the mouth of the gun pod
        LeftArmMount = new Vector3(0f, 0f, -2.385f),
        TorsoMount = new Vector3(0.69f, 4.21f, 1.69f), // the rack on the reactor hump
        PointDefenseMount = new Vector3(-0.77f, 3.9f, 1.3f),

        ChestMountLeft = new Vector3(-0.615f, 0.577f, -2.23f), // the lasers under the prow
        ChestMountRight = new Vector3(0.615f, 0.577f, -2.23f),
        TorsoHitOffset = new Vector3(0f, 1.8f, 0f),
        TorsoHitRadius = 2.75f,
        ArmHitOffset = new Vector3(0f, 0f, -1.2f),
        ArmHitRadius = 1.2f,
        LegsHitRadius = 2.2f,
        CockpitHitOffset = new Vector3(0f, 0f, -0.2f),
        CockpitHitRadius = 0.09f,
        ShoulderCover = System.Array.Empty<ShoulderPlate>(), // the shoulder blocks are part of the torso
        CollapseDrop = 2.2f,
    };



    /// <summary>
    /// Hip height from the stance extension, stride limit from the leg's horizontal reach (70 % of it at 95 %
    /// extension), walk-to-run speeds from the Froude number.
    /// </summary>
    private void FitGaitToLegs()
    {
        float l = LegLength, h = StanceExtension * l;
        HipHeight = AnkleHeight + h - HipRootY;
        AMax = 0.7f * MathF.Sqrt((0.95f * l) * (0.95f * l) - h * h);
        SetRunSpeedsFromLegs();
    }

    /// <summary>
    /// Armour multiplier per body plan, on torso, arms and legs (the cockpit stays fragile). Balanced against headless
    /// duels: the Bascinet is the bigger, taller target (more sphere area, a torso that shows over crests), so it gets
    /// the heavier plate. 1.0 = the class's base values.
    /// </summary>
    public static float ArmourFactor(MechModel model) => model switch
    {
        MechModel.Bascinet => BascinetArmour,
        // The same humanoid target size, but no shoulder cover to soak hits into its arms: at 1.2 it lost every duel
        // series (23-17 .. 26-14); at 1.3, once side torsos shrank the centre sphere and the Bascinet's plates caught
        // more of the fire, 25-15 (1.4: 24-16, 1.5: 21-19).
        MechModel.Brigandine => 1.5f,
        _ => 1f,
    };

    private const float BascinetArmour = 1.3f;

    /// <summary>Armour on every class since the loadouts grew to 4-6 weapons (time to kill kept near the old).</summary>
    private const float LoadoutArmour = 1.2f;

    /// <summary>
    /// Armour since the hit volumes are generated from the models (<see cref="HitData"/>) and cover about 90 % of a
    /// mech's silhouette instead of 55 %: shots that used to pass through a visible leg or shoulder now land (a light's
    /// hit rate against an assault rose from about 50 % to 78 %, and it killed the assault alone, from the front, in
    /// 46 s). The factor is what each class's damage taken rose by in lance games, so time to kill stays near the old:
    /// lights and mediums take about 50 % more, heavies about 30 % more and assaults hardly more (they were already big
    /// enough to be hit). One factor of 1.5 for all had made bigger simply better again (kills 0.27 / 0.58 / 0.90 / 0.95).
    /// </summary>
    public static float FittedArmour(ChassisClass cls) => cls switch { ChassisClass.Light or ChassisClass.Medium => 1.5f, ChassisClass.Heavy => 1.3f, _ => 1.15f };

    private void ApplyModelArmour(MechModel model)
    {
        float k = ArmourFactor(model);
        TorsoHp *= k;
        ArmHp *= k;
        LegsHp *= k;
    }

    /// <summary>Puts one weapon in each arm (fire bits 0 and 1), keeping whatever else is mounted.</summary>
    private void SetWeapons(WeaponSpec right, WeaponSpec left)
    {
        var rest = Array.FindAll(Loadout, m => m.At is not (Hardpoint.RightArm or Hardpoint.LeftArm));
        Loadout = [new MountDef(right, Hardpoint.RightArm), new MountDef(left, Hardpoint.LeftArm), .. rest];
    }

    /// <summary>
    /// Moves weapon <paramref name="index"/> of the loadout to a hardpoint and a spot of this design's own (given at
    /// reference size, in the hardpoint's frame: elbow for arms, torso otherwise). Weapon placement is part of a
    /// chassis' design: one carries its main gun in an arm, another low in a side torso or over a shoulder. The weapon
    /// keeps its place in the loadout (its fire bit).
    /// </summary>
    public void Place(int index, Hardpoint at, Vector3 position) => Loadout[index] = Loadout[index] with { At = at, Position = position * Scale };

    /// <summary>
    /// <see cref="Place"/> for the <paramref name="k"/>-th weapon now on a hardpoint (0 = the first), whatever its
    /// index: a design's layout must hold for every class's loadout. Does nothing if there is no such weapon.
    /// </summary>
    public void Move(Hardpoint from, int k, Hardpoint to, Vector3 position)
    {
        for (int i = 0; i < Loadout.Length; i++)
            if (Loadout[i].At == from && Loadout[i].Position == null && k-- == 0) { Place(i, to, position); return; }
    }

    /// <summary>The weapon on the right arm (the first one), if any.</summary>
    public WeaponSpec? RightArmWeapon => Array.Find(Loadout, m => m.At == Hardpoint.RightArm).Weapon;

    /// <summary>The weapon on the left arm (the first one), if any.</summary>
    public WeaponSpec? LeftArmWeapon => Array.Find(Loadout, m => m.At == Hardpoint.LeftArm).Weapon;

    /// <summary>
    /// Where weapon <paramref name="index"/> is bolted on, in its hardpoint's frame (elbow for arms, torso otherwise),
    /// at this chassis' size. The k-th weapon on a hardpoint sits k x 0.55 m (medium size) below the first on an arm,
    /// and as far further out on the chest and rack.
    /// </summary>
    public Vector3 MountAnchor(int index)
    {
        if (Loadout[index].Position is { } placed) return placed;
        var at = Loadout[index].At;
        int k = 0;
        for (int i = 0; i < index; i++) if (Loadout[i].At == at) k++;
        float step = 0.55f * Scale * k;
        return at switch
        {
            Hardpoint.RightArm => RightArmMount - new Vector3(0f, step, 0f),
            Hardpoint.LeftArm => LeftArmMount - new Vector3(0f, step, 0f),
            Hardpoint.Rack => TorsoMount + new Vector3(MathF.Sign(TorsoMount.X) * step, 0f, 0f),
            Hardpoint.ChestLeft => ChestMountLeft - new Vector3(step, 0f, 0f),
            Hardpoint.Centre => new Vector3(0f, 0.5f * (ChestMountLeft.Y + ChestMountRight.Y) - step, 0.5f * (ChestMountLeft.Z + ChestMountRight.Z)),
            _ => ChestMountRight + new Vector3(step, 0f, 0f),
        };
    }

    /// <summary>
    /// The class's share of the reference upper-body motion (see <see cref="TorsoSwing"/>), on top of the body's own:
    /// the heavier the machine, the steadier it carries itself. The reference values (all 1) read as "a drunk man
    /// walking home" on every class: 11 degrees of torso counter-swing and 19-26 degrees of arm swing per step.
    /// </summary>
    private void Steadier(float torsoSwing, float hipSway, float armKick)
    {
        TorsoSwing *= torsoSwing;
        HipSway *= hipSway;
        ArmKick *= armKick;
    }

    private void SetArmour(float torso, float arm, float legs, float cockpit)
    {
        TorsoHp = torso;
        ArmHp = arm;
        LegsHp = legs;
        CockpitHp = cockpit;
    }

    private void SetSpeed(float vMax, float rev, float accel, float decel, float omega, float omegaAccel, float twistRate, float aimRate)
    {
        VMax = vMax;
        VRev = rev;
        Accel = accel;
        Decel = decel;
        OmegaMax = omega;
        OmegaAccel = omegaAccel;
        TwistRate = twistRate;
        AimRate = aimRate;
    }

    /// <summary>
    /// Walk-to-run transition from leg length via the Froude number v²/(g·h): animals start to run around 0.5 and
    /// run fully by ~2.5. h is the hip joint height.
    /// </summary>
    private void SetRunSpeedsFromLegs()
    {
        float h = HipHeight + HipRootY;
        RunStartSpeed = MathF.Sqrt(0.5f * 9.81f * h);
        RunFullSpeed = MathF.Sqrt(2.5f * 9.81f * h);
    }

    /// <summary>Uniformly scales every length (rig, hit volumes, hardpoints, stride) by <paramref name="s"/>.</summary>
    private MechChassis Scaled(float s)
    {
        Scale *= s;
        DMax *= s;
        AMax *= s;
        L1 *= s;
        L2 *= s;
        L3 *= s;
        AnkleHeight *= s;
        ToeLength *= s;
        HeelLength *= s;
        HipWidth *= s;
        HipHeight *= s;
        HipRootY *= s;
        TorsoBaseY *= s;
        TorsoY *= s;
        ShoulderOffset *= s;
        ElbowOffset *= s;
        AimOriginY *= s;
        HeadOffset *= s;
        RightArmMount *= s;
        LeftArmMount *= s;
        TorsoMount *= s;
        ChestMountLeft *= s;
        ChestMountRight *= s;
        PointDefenseMount *= s;
        TorsoHitOffset *= s;
        TorsoHitRadius *= s;
        ArmHitOffset *= s;
        ArmHitRadius *= s;
        LegsHitRadius *= s;
        CockpitHitOffset *= s;
        CockpitHitRadius *= s;
        var cover = new ShoulderPlate[ShoulderCover.Length];
        for (int i = 0; i < cover.Length; i++) cover[i] = new ShoulderPlate { Center = ShoulderCover[i].Center * s, Size = ShoulderCover[i].Size * s };
        ShoulderCover = cover;
        var boxes = new BodyBox[BodyBoxes.Length];
        for (int i = 0; i < boxes.Length; i++) boxes[i] = BodyBoxes[i] with { Center = BodyBoxes[i].Center * s, Size = BodyBoxes[i].Size * s };
        BodyBoxes = boxes;
        CollapseDrop *= s;
        return this;
    }
}

/// <summary>Where on the body a weapon is bolted: an arm, the shoulder rack, or a chest anchor.</summary>
/// <summary>
/// Where a weapon is carried, which decides what it rides, how it aims and what takes it away. Arm mounts ride the
/// forearm, aim with the arm (fast, wide) and go with the arm. The others are fixed to the torso and aim with it:
/// ChestLeft / ChestRight are anywhere in that side torso (low in the hull, high over the shoulder), Centre is in the
/// centre torso (a chin or spine mount), Rack is on the back or deck in whichever torso section it stands over.
/// </summary>
public enum Hardpoint { RightArm, LeftArm, Rack, ChestLeft, ChestRight, Centre }

/// <summary>One weapon of a loadout and the hardpoint it sits on.</summary>
public readonly record struct MountDef(WeaponSpec Weapon, Hardpoint At)
{
    /// <summary>
    /// Its own anchor in the hardpoint's frame at the chassis' size (see <see cref="MechChassis.Place"/>); null = the
    /// chassis' standard spot for that hardpoint.
    /// </summary>
    public Vector3? Position { get; init; }
}
