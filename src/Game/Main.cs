using System.Collections.Generic;
using System.Linq;
using Godot;
using IronFeud.AI;
using IronFeud.Audio;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Mech;
using Vec3 = System.Numerics.Vector3;

namespace IronFeud.Game;

public enum GameMode { Range, Watch1v1, Watch2v2, WatchLance, Play1v1, Play2v2, Parade, Lineup, Mission }

/// <summary>Battle maps for the watch and play modes (T cycles). The parade uses open ground, hilly unless Flat.</summary>
public enum MapKind { NoMansLand, Hills, Flat }

/// <summary>
/// Test bed. Each mode builds a session: an <see cref="ArenaMap"/> + <see cref="BattleSim"/>, their Godot views,
/// cameras, HUD and debug overlays. Watch modes are AI vs AI (spectator); play modes put the player on team Alpha;
/// the firing range has target mechs and no AI. Switching mode or restarting rebuilds the session.
/// </summary>
public partial class Main : Node3D
{
    [Export] public uint ArenaSeed { get; set; } = 7;

    private static readonly (string Name, Vec3 Position, bool Circle)[] TargetSpawns =
    {
        ("Target A", new(0f, 0f, -60f), false),
        ("Target B", new(-22f, 0f, -95f), false),
        ("Target C", new(24f, 0f, -80f), false),
        ("Target D", new(10f, 0f, -135f), true),
    };

    private const string ModeKeys = "F5 range · F6 watch 1v1 · F7 watch 2v2 · F8 watch lance 4v4 · F9 play 1v1 · F10 play 2v2 · F11 gait parade";
    private const string PlayHelp =
        "W/S throttle (holds) · X stop · A/D turn legs · mouse twist & aim · arrows fine twist/aim · C center torso · Space jump jets · LMB/RMB/MMB or 1-6 weapon groups · [ ] pick weapon · Shift+N in/out of group N · Ctrl+N chain/alpha\n" +
        "V camera · Tab inspect · F3 gait debug · F4 AI overlay · L next class · M next model · R restart · T next map (no man's land / hills / flat) · P pause · O slow-mo · Esc mouse · hold the reticle on a target to lock arc missiles\n" + ModeKeys;
    private const string MissionHelp =
        "W/S throttle · X stop · A/D turn legs · mouse aim · C center torso · Space jets · LMB/RMB/MMB or 1-6 fire · V camera · P pause · R restart · M next chassis\n" +
        "T select the enemy or objective at the reticle · E wing attacks it · Z form on me · H hold here · Y free · N wing takes the other objective";
    private const string WatchHelp =
        "Tab next mech · B bookmark this moment · K change its personality · J its skill · 1 chase · 2 cockpit · 3 orbit · 4 overview (drag / wheel) · F3 gait debug · F4 AI overlay · R restart · T next map (no man's land / hills / flat) · P pause · O slow-mo\n" + ModeKeys;
    private const string ParadeHelp =
        "Tab next mech · 1 chase · 2 cockpit · 3 orbit (drag / wheel) · 4 overview · F3 gait debug · O slow-mo (¼ speed) · P pause · R restart · T next map (no man's land / hills / flat)\n" + ModeKeys;

    private GameMode _mode = GameMode.WatchLance;
    private ChassisClass _playerClass = ChassisClass.Medium;
    private MechModel _playerModel = MechModel.Bascinet;
    private (float Theta, float Phi, float Radius)? _orbit;
    private uint _round;
    private float _startAt;
    private float _bookmarkAt = -1f;
    private string? _selectName;
    private double _bannerUntil = -1;
    private bool _rangeDemo, _gaitDebug, _aiOverlay = true;
    private readonly List<MechSection> _strip = new();
    private MapKind _map = MapKind.NoMansLand;
    private CameraMode? _cameraOverride;
    private readonly Dictionary<string, Personality> _personalities = new();

    /// <summary>Pilot skills by "mode:unit" (J in a watch mode) or "mode:Alpha" / "mode:Bravo" (--skill).</summary>
    private readonly Dictionary<string, PilotSkill> _skills = new();
    private readonly List<(string? Side, PilotSkill Skill)> _skillArgs = new();
    private PilotSkill? _guardSkill;
    private float _difficulty = 1f;

    private Node3D? _session;
    private Battlefield _battlefield = null!;
    private CameraRig _camera = null!;
    private Hud _hud = null!;
    private AiPanel _panel = null!;
    private AiDebugDraw _aiDraw = null!;
    private GaitDebugDraw _gait = null!;
    private MechNode? _player, _selected;
    private RaidMission? _mission;
    private bool _modelChosen, _aiLead;
    private double _clock, _restartAt = -1;
    private int _selectAtStart = -1;

    private bool Watching => _mode is GameMode.Watch1v1 or GameMode.Watch2v2 or GameMode.WatchLance;

    /// <summary>
    /// Gait parade lanes, inner to outer: every design in its own class, slow classes inside, lights (widest turning
    /// circles) outside.
    /// </summary>
    private static readonly (ChassisClass Class, MechModel Model, float Radius)[] ParadeLanes =
    {
        (ChassisClass.Assault, MechModel.Barbican, 100f), (ChassisClass.Heavy, MechModel.Harrow, 126f), (ChassisClass.Heavy, MechModel.Pavise, 139f),
        (ChassisClass.Medium, MechModel.Brigandine, 152f), (ChassisClass.Medium, MechModel.Bascinet, 178f),
        (ChassisClass.Light, MechModel.Bodkin, 208f), (ChassisClass.Light, MechModel.Sicklefoot, 238f),
    };

    /// <summary>Parade lane selected at the start (the Bascinet medium, the reference body).</summary>
    private const int ParadeStartLane = 3;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always; // keys work while paused; the session itself is pausable
        GameInput.Ensure();
        var viewport = GetViewport();
        viewport.Msaa3D = Viewport.Msaa.Msaa4X; // mechs are all hard edges: without MSAA they shimmer and stair-step
        viewport.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            switch (arg)
            {
                case "--range": _mode = GameMode.Range; break;
                case "--range-demo": _mode = GameMode.Range; _rangeDemo = true; break;
                case "--autopilot": _mode = GameMode.Range; break;
                case "--watch=1v1": _mode = GameMode.Watch1v1; break;
                case "--watch=2v2": _mode = GameMode.Watch2v2; break;
                case "--watch=lance": _mode = GameMode.WatchLance; break;
                case "--play=1v1": _mode = GameMode.Play1v1; break;
                case "--play=2v2": _mode = GameMode.Play2v2; break;
                case "--parade": _mode = GameMode.Parade; break;
                case "--lineup": _mode = GameMode.Lineup; break;
                case "--mission=raid": _mode = GameMode.Mission; break;
                case "--lead=ai": _aiLead = true; break; // an AI flies the leader's mech (captures of a mission)
                case "--light": _playerClass = ChassisClass.Light; break;
                case "--heavy": _playerClass = ChassisClass.Heavy; break;
                case "--assault": _playerClass = ChassisClass.Assault; break;
                case "--sicklefoot": _playerModel = MechModel.Sicklefoot; break;
                case "--debug": _gaitDebug = true; break;
                case "--boxes": MechRig.ForceBoxes = true; break;
                case "--flat" or "--map=flat": _map = MapKind.Flat; break;
                case "--map=hills": _map = MapKind.Hills; break;
                case "--map=nml": _map = MapKind.NoMansLand; break;
                case "--camera=chase": _cameraOverride = CameraMode.Chase; break;
                case "--camera=cockpit": _cameraOverride = CameraMode.Cockpit; break;
                case "--camera=orbit": _cameraOverride = CameraMode.Orbit; break;
                case "--camera=overview": _cameraOverride = CameraMode.Overview; break;
            }
            if (arg.StartsWith("--seed=") && uint.TryParse(arg[7..], out uint seed)) ArenaSeed = seed;
            // --skill=cadet (every AI pilot; in the mission: the garrison), --skill=bravo:cadet (one side of a watch match).
            if (arg.StartsWith("--skill="))
            {
                string[] parts = arg[8..].Split(':');
                if (PilotSkill.Named(parts[^1]) is { } level)
                {
                    _skillArgs.Add((parts.Length > 1 ? char.ToUpperInvariant(parts[0][0]) + parts[0][1..].ToLowerInvariant() : null, level));
                    if (parts.Length == 1) _guardSkill = level;
                }
            }
            // --difficulty=0.7: factor on the damage the player's mech takes in the mission.
            if (arg.StartsWith("--difficulty=") && float.TryParse(arg[13..], System.Globalization.CultureInfo.InvariantCulture, out float diff)) _difficulty = diff;
            if (arg.StartsWith("--round=") && uint.TryParse(arg[8..], out uint round) && round > 0) _round = round - 1;
            // --bookmark=T writes a bookmark when the battle reaches T seconds (to check that a replay matches the game).
            if (arg.StartsWith("--bookmark=") && float.TryParse(arg[11..], System.Globalization.CultureInfo.InvariantCulture, out float mark)) _bookmarkAt = mark;
            if (arg.StartsWith("--at=") && float.TryParse(arg[5..], System.Globalization.CultureInfo.InvariantCulture, out float at)) _startAt = at;
            if (arg.StartsWith("--select=") && !int.TryParse(arg[9..], out _)) _selectName = arg[9..];
            // --model=brigandine: the player's mech is that chassis in its own class (range, autopilot, play modes).
            if (arg.StartsWith("--model=") && System.Enum.TryParse(arg[8..], true, out MechModel chosen))
            {
                _playerModel = chosen;
                _playerClass = MechChassis.NativeClass(chosen);
                _modelChosen = true;
            }
            // --strip=ArmLeft,TorsoRight,...: every mech starts with these sections destroyed (damage looks, captures).
            if (arg.StartsWith("--strip="))
                foreach (string name in arg[8..].Split(','))
                    if (System.Enum.TryParse(name, true, out MechSection lost)) _strip.Add(lost);
            if (arg.StartsWith("--select=") && int.TryParse(arg[9..], out int sel)) _selectAtStart = sel;
            // --orbit=theta,phi,radius: a fixed orbit camera for captures (radians, radius in the target's size units).
            if (arg.StartsWith("--orbit=") && arg[8..].Split(',') is { Length: 3 } o
                && float.TryParse(o[0], System.Globalization.CultureInfo.InvariantCulture, out float th)
                && float.TryParse(o[1], System.Globalization.CultureInfo.InvariantCulture, out float ph)
                && float.TryParse(o[2], System.Globalization.CultureInfo.InvariantCulture, out float ra))
                _orbit = (th, ph, ra);
        }
        // He flies a light first (package 01): the mission starts in one unless a chassis was asked for.
        if (_mode == GameMode.Mission && !_modelChosen) _playerModel = MechModel.Sicklefoot;
        foreach (var watch in new[] { GameMode.Watch1v1, GameMode.Watch2v2, GameMode.WatchLance })
        foreach (var (side, level) in _skillArgs)
        foreach (string team in side != null ? new[] { side } : new[] { "Alpha", "Bravo" })
            _skills[$"{watch}:{team}"] = level;
        StartSession(_mode);
    }

    private void StartSession(GameMode mode)
    {
        if (_session != null)
        {
            RemoveChild(_session);
            _session.QueueFree();
        }
        _mode = mode;
        _round++;
        _restartAt = -1;
        _session = new Node3D { Name = "Session", ProcessMode = ProcessModeEnum.Pausable };
        AddChild(_session);

        BattleSim battle;
        _mission = null;
        if (mode == GameMode.Mission)
        {
            // The player's chassis in its own class, with a medium and a heavy on its wing.
            _mission = new RaidMission(ArenaSeed, new[] { _playerModel, MechModel.Bascinet, MechModel.Harrow }, _aiLead ? Personality.Balanced : null,
                guards: _guardSkill, difficulty: _difficulty);
            battle = _mission.Battle;
        }
        else if (mode == GameMode.Range)
        {
            var map = ArenaMap.Scatter(1337, 160f, 150, (-45f, -170f, 45f, -5f));
            battle = new BattleSim(map, _round) { TrackOutcome = false };
            battle.AddUnit("Player", 0, MechChassis.Create(_playerClass, _playerModel), Vec3.Zero, 0f);
            for (int i = 0; i < TargetSpawns.Length; i++)
            {
                var (name, pos, _) = TargetSpawns[i];
                battle.AddUnit(name, 1, i % 2 == 0 ? MechChassis.Medium() : MechChassis.Light(MechModel.Sicklefoot), pos, Mathf.Pi);
            }
        }
        else if (mode == GameMode.Lineup)
        {
            // Silhouette check: every design in its own class, standing in a row on flat ground, facing +z.
            battle = new BattleSim(ArenaMap.Open(ArenaSeed, false), _round) { TrackOutcome = false };
            var designs = System.Enum.GetValues<MechModel>();
            for (int i = 0; i < designs.Length; i++)
            {
                var c = MechChassis.Design(designs[i]);
                battle.AddUnit(c.Name, 0, c, new Vec3((i - (designs.Length - 1) / 2f) * 22f, 0f, 0f), Mathf.Pi);
            }
        }
        else if (mode == GameMode.Parade)
        {
            battle = new BattleSim(ArenaMap.Open(ArenaSeed, _map != MapKind.Flat), _round) { TrackOutcome = false };
            foreach (var (cls, model, radius) in ParadeLanes)
            {
                var c = MechChassis.Create(cls, model);
                battle.AddUnit(c.Name, 0, c, new Vec3(radius, 0f, 0f), 0f);
            }
        }
        else
        {
            battle = new BattleSim(WatchBattle.Map(MapName, ArenaSeed), WatchBattle.BattleSeed(ArenaSeed, _round));
            SpawnTeams(battle, mode);
        }
        Arena.Build(_session, battle.Map, ArenaSeed);

        var effects = new Effects { Name = "Effects" };
        var audio = new AudioDirector { Name = "Audio" };
        _battlefield = new Battlefield { Name = "Battlefield", Effects = effects, Audio = audio, Mission = _mission };
        effects.Battlefield = _battlefield;
        _session.AddChild(effects);
        _session.AddChild(audio);
        _session.AddChild(_battlefield);
        _battlefield.Begin(battle, teamColors: mode != GameMode.Range);
        // With an AI in the leader's seat the mission is watched like a watch match (Tab, cameras), not flown.
        _player = mode is GameMode.Range or GameMode.Play1v1 or GameMode.Play2v2 || mode == GameMode.Mission && !_aiLead ? _battlefield.Mechs[0] : null;

        _camera = new CameraRig { Name = "Camera", Mechs = _battlefield.Mechs, Ground = battle.Map.Height };
        _session.AddChild(_camera);
        _camera.MakeCurrent();
        _camera.SetMode(_cameraOverride ?? (_player != null ? CameraMode.Chase : mode is GameMode.Parade or GameMode.Lineup ? CameraMode.Orbit : CameraMode.Overview));
        if (_orbit is { } orbit) _camera.SetOrbit(orbit.Theta, orbit.Phi, orbit.Radius);
        _cameraOverride = null;

        PlayerMechController? pilot = null;
        if (_player != null)
        {
            pilot = new PlayerMechController { Name = "Pilot", Mech = _player, Camera = _camera, Battlefield = _battlefield };
            _camera.Pilot = pilot;
            _session.AddChild(pilot);
        }
        else Input.MouseMode = Input.MouseModeEnum.Visible;

        foreach (var mech in _battlefield.Mechs)
            foreach (var lost in _strip)
                for (int i = 0; i < 400 && !mech.Sim.Damage.IsDestroyed(lost); i++)
                    mech.OnDamaged(mech.Sim.Damage.Apply(lost, 5f));

        if (mode == GameMode.Range)
        {
            for (int i = 0; i < TargetSpawns.Length; i++)
                _battlefield.Mechs[i + 1].AddChild(new TargetDummy { Mech = _battlefield.Mechs[i + 1], Circle = TargetSpawns[i].Circle });
            if (_rangeDemo) AddRangeDemo();
        }
        if (mode == GameMode.Parade)
        {
            var parade = new ParadeDirector { Name = "Parade" };
            for (int i = 0; i < ParadeLanes.Length; i++) parade.Lanes.Add((_battlefield.Mechs[i], ParadeLanes[i].Radius));
            _session.AddChild(parade);
        }

        _gait = new GaitDebugDraw { Name = "GaitDebug", AllMechs = _battlefield.Mechs, Visible = _gaitDebug };
        _session.AddChild(_gait);
        _aiDraw = new AiDebugDraw { Name = "AiDebug", Battle = battle, Player = _player, ShowAi = _aiOverlay && Watching };
        _session.AddChild(_aiDraw);
        _hud = new Hud
        {
            Name = "Hud", Mech = _player, Camera = _camera, Pilot = pilot, Battlefield = _battlefield,
            HelpText = mode == GameMode.Mission && pilot != null ? MissionHelp : mode == GameMode.Parade ? ParadeHelp : Watching ? WatchHelp : PlayHelp,
        };
        if (_mission != null && pilot != null)
        {
            var director = new MissionDirector { Name = "Mission", Mission = _mission, Pilot = pilot!, Camera = _camera, Hud = _hud };
            _hud.Director = director;
            _session.AddChild(director);
        }
        _session.AddChild(_hud);
        _panel = new AiPanel { Name = "AiPanel", Battle = battle, Visible = _aiOverlay && Watching };
        _session.AddChild(_panel);

        int first = _selectAtStart >= 0 ? Mathf.Min(_selectAtStart, _battlefield.Mechs.Count - 1) : mode == GameMode.Parade ? ParadeStartLane : 0;
        var named = _selectName != null ? _battlefield.Mechs.FirstOrDefault(m => m.Unit.Name == _selectName) : null;
        Select(_player ?? named ?? _battlefield.Mechs[first]); // parade: start on the medium Sicklefoot
        if (named != null && _rangeDemo) _camera.Target = named; // captures: watch a demo target being shot (--select="Target B" --camera=orbit)
        if (named != null && _startAt > 0f) _camera.SetMode(CameraMode.Chase);
        if (_startAt > 0f && Watching) _battlefield.FastForward(_startAt);
        _startAt = 0f;
    }

    private string MapName => WatchBattle.Maps[(int)_map];
    private static WatchKind Kind(GameMode mode) => mode switch { GameMode.Watch1v1 => WatchKind.Duel, GameMode.Watch2v2 => WatchKind.Pairs, _ => WatchKind.Lance };

    /// <summary>The personalities the viewer changed in this mode (K), by unit name.</summary>
    private Dictionary<string, Personality> PersonalitiesOf(GameMode mode) =>
        _personalities.Where(p => p.Key.StartsWith($"{mode}:")).ToDictionary(p => p.Key[($"{mode}:".Length)..], p => p.Value);

    private Dictionary<string, PilotSkill> SkillsOf(GameMode mode) =>
        _skills.Where(p => p.Key.StartsWith($"{mode}:")).ToDictionary(p => p.Key[($"{mode}:".Length)..], p => p.Value);

    /// <summary>
    /// Writes the moment being watched to bookmarks.log in the project folder: enough to play the same battle again
    /// headless (<c>BalanceDiag.Bookmark</c>) or to start the game there (<c>--at</c>).
    /// </summary>
    private void WriteBookmark()
    {
        if (!Watching || _selected == null) return;
        var u = _selected.Unit;
        var mark = new Bookmark(Kind(_mode), MapName, ArenaSeed, _round, _battlefield.Battle.Time, u.Name, u.Position.X, u.Position.Z, PersonalitiesOf(_mode)) { Skills = SkillsOf(_mode) };
        string path = ProjectSettings.GlobalizePath("res://bookmarks.log");
        int n = System.IO.File.Exists(path) ? System.IO.File.ReadAllLines(path).Count(l => l.Trim().Length > 0) + 1 : 1;
        System.IO.File.AppendAllText(path, $"{n} {System.DateTime.Now:yyyy-MM-dd_HH:mm} {mark.Format()}\n");
        _hud.ShowBanner($"BOOKMARK {n}", Colors.White, $"{u.Name} at {_battlefield.Battle.Time:0} s");
        _bannerUntil = _clock + 1.5;
    }

    private void SpawnTeams(BattleSim b, GameMode mode)
    {
        // Alpha starts at +z facing -z, Bravo at -z facing +z (the prototype's spawns, mirrored into Godot's frame).
        void Ai(string name, int team, ChassisClass c, float x, float z, Personality p, MechModel model = MechModel.Bascinet) =>
            b.AddUnit(name, team, MechChassis.Create(c, model), new Vec3(x, 0f, z), team == 0 ? 0f : Mathf.Pi,
                _personalities.GetValueOrDefault($"{mode}:{name}", p));
        void Player(float x, float z) => b.AddUnit("Player", 0, MechChassis.Create(_playerClass, _playerModel), new Vec3(x, 0f, z), 0f);

        const ChassisClass M = ChassisClass.Medium;
        const MechModel BR = MechModel.Brigandine;
        const float z = ArenaMap.ArenaSpawnZ, z2 = z + 17f, x = 30f;
        switch (mode)
        {
            case GameMode.Watch1v1 or GameMode.Watch2v2 or GameMode.WatchLance:
                WatchBattle.Spawn(b, Kind(mode), _round, PersonalitiesOf(mode), SkillsOf(mode));
                break;
            case GameMode.Play1v1:
                Player(0f, z);
                Ai("Bravo-1", 1, M, 0f, -z, Personality.Balanced, BR);
                break;
            case GameMode.Play2v2:
                Player(x, z);
                Ai("Alpha-2", 0, M, -x, z2, Personality.Sniper);
                Ai("Bravo-1", 1, M, -x, -z, Personality.Balanced);
                Ai("Bravo-2", 1, M, x, -z2, Personality.Brawler, BR);
                break;
        }
    }

    /// <summary>Scripted shooting for captures: cockpit kill, torso kill, arm and a leg off.</summary>
    private void AddRangeDemo()
    {
        var t = _battlefield.Mechs;
        var demo = new RangeDemoPilot { Name = "RangeDemo", Mech = _player };
        demo.Tasks.Add((t[1], MechSection.Cockpit, 0b01u));
        demo.Tasks.Add((t[2], MechSection.Torso, 0b11u));
        demo.Tasks.Add((t[3], MechSection.ArmLeft, 0b10u));
        demo.Tasks.Add((t[3], MechSection.LegLeft, 0b01u));
        _session!.AddChild(demo);
    }

    private void Select(MechNode m)
    {
        _selected = m;
        _gait.Mech = m;
        _aiDraw.Selected = m;
        _panel.Selected = m;
        _camera.Target = _player ?? m;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!e.IsPressed() || e.IsEcho()) return;
        // 1-4 pick a camera only when watching: a pilot's number keys fire weapon groups. V cycles in every mode.
        if (_player == null && e.IsAction("cam_chase")) _camera.SetMode(CameraMode.Chase);
        else if (_player == null && e.IsAction("cam_cockpit")) _camera.SetMode(CameraMode.Cockpit);
        else if (_player == null && e.IsAction("cam_orbit")) _camera.SetMode(CameraMode.Orbit);
        else if (_player == null && e.IsAction("cam_overview")) _camera.SetMode(CameraMode.Overview);
        else if (e.IsAction("cam_cycle")) _camera.SetMode((CameraMode)(((int)_camera.Mode + 1) % 4));
        else if (e.IsAction("select_next"))
        {
            var mechs = _battlefield.Mechs.ToList();
            Select(mechs[(mechs.IndexOf(_selected!) + 1) % mechs.Count]);
        }
        else if (e.IsAction("cycle_personality") && _selected?.Unit.Ai is { } ai)
        {
            int i = System.Array.IndexOf(Personality.All, ai.Personality);
            ai.Personality = Personality.All[(i + 1) % Personality.All.Length];
            _personalities[$"{_mode}:{_selected.Unit.Name}"] = ai.Personality;
        }
        else if (e.IsAction("cycle_skill") && Watching && _selected?.Unit.Ai is { } pilot)
        {
            // Kept for the next rounds and written into bookmarks, like the personality.
            pilot.Skill = PilotSkill.All[(System.Array.IndexOf(PilotSkill.All, pilot.Skill) + 1) % PilotSkill.All.Length];
            _skills[$"{_mode}:{_selected.Unit.Name}"] = pilot.Skill;
        }
        else if (e.IsAction("debug_draw")) _gait.Visible = _gaitDebug = !_gait.Visible;
        else if (e.IsAction("ai_overlay"))
        {
            _aiOverlay = !_aiDraw.ShowAi;
            _aiDraw.ShowAi = _panel.Visible = _aiOverlay;
        }
        else if (e.IsAction("bookmark")) WriteBookmark();
        else if (e.IsAction("pause")) GetTree().Paused = !GetTree().Paused;
        else if (e.IsAction("slow_motion")) Engine.TimeScale = Engine.TimeScale < 1.0 ? 1.0 : 0.25;
        else if (e.IsAction("restart")) StartSession(_mode);
        else if (e.IsAction("cycle_chassis") && _mode != GameMode.Mission)
        {
            _playerClass = (ChassisClass)(((int)_playerClass + 1) % System.Enum.GetValues<ChassisClass>().Length);
            if (_player != null) StartSession(_mode);
        }
        else if (e.IsAction("toggle_terrain") && _mode != GameMode.Mission)
        {
            _map = (MapKind)(((int)_map + 1) % System.Enum.GetValues<MapKind>().Length);
            if (_mode != GameMode.Range) StartSession(_mode);
        }
        else if (e.IsAction("cycle_model"))
        {
            _playerModel = (MechModel)(((int)_playerModel + 1) % System.Enum.GetValues<MechModel>().Length);
            if (_player != null) StartSession(_mode);
        }
        else if (e.IsAction("mode_range")) StartSession(GameMode.Range);
        else if (e.IsAction("mode_watch_1v1")) StartSession(GameMode.Watch1v1);
        else if (e.IsAction("mode_watch_2v2")) StartSession(GameMode.Watch2v2);
        else if (e.IsAction("mode_watch_lance")) StartSession(GameMode.WatchLance);
        else if (e.IsAction("mode_play_1v1")) StartSession(GameMode.Play1v1);
        else if (e.IsAction("mode_play_2v2")) StartSession(GameMode.Play2v2);
        else if (e.IsAction("mode_parade")) StartSession(GameMode.Parade);
    }

    public override void _Process(double delta)
    {
        if (GetTree().Paused) return;
        _clock += delta;
        var battle = _battlefield.Battle;
        if (_bookmarkAt >= 0f && battle.Time >= _bookmarkAt)
        {
            WriteBookmark();
            _bookmarkAt = -1f;
        }
        if (battle.Over && _restartAt < 0)
        {
            _restartAt = _clock + 9.0;
            string text = battle.Winner < 0 ? "DRAW" : $"{Battlefield.TeamName[battle.Winner]} WINS";
            _hud.ShowBanner(text, battle.Winner < 0 ? Colors.White : Battlefield.TeamColor[battle.Winner],
                "next round in a few seconds · R to restart now");
        }
        else if (_restartAt > 0 && _clock > _restartAt) StartSession(_mode);
        if (_bannerUntil > 0 && _clock > _bannerUntil && _restartAt < 0)
        {
            _hud.ShowBanner(null, Colors.White);
            _bannerUntil = -1;
        }
    }
}
