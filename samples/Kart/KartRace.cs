using Smoke;
using Smoke.Assets.World;
using Smoke.Camera;
using Smoke.Graphics.Abstractions;
using Smoke.Hosting;
using Smoke.Mathematics;
using Smoke.Navigation;
using Smoke.Persistence;
using Smoke.Physics;
using Smoke.Platform;
using Smoke.Vehicles;
using System.Numerics;

namespace Kart;

/// <summary>Rules and tuning only. The level GLB owns the course, checkpoints, colliders and every placement.</summary>
internal class KartRace : Game
{
    internal const string Title = "Kart   |   WASD drive   Hold Space in a turn to drift, release to boost   R restart   Esc exit";
    private const uint RoadTag = 1;
    private const float GrassGrip = .7f, GrassPower = .4f, StuckSeconds = 1.5f, GhostGap = 2.5f, MaxLapSeconds = 300;

    // Wheelbase and track width come from the level's wheels.
    private static readonly VehicleSettings KartSettings = VehicleSettings.DefaultUtility with
    {
        ChassisSize = new(1.1f, .36f, 2.2f),
        ChassisMassKg = 220,
        WheelRadius = .3f,
        SuspensionRestLength = .22f,
        SuspensionStiffness = 14_000,
        SuspensionDamping = 1_100,
        MaxCompressionForce = 8_000,
        MaxDriveForceNewtons = 2_600,
        MaxBrakeForceNewtons = 3_500,
        MaxForwardSpeedMetersPerSecond = 20,
        // Full steer asks for about the grip there is at any speed, so a key press turns instead of spinning.
        MaxSteerAngleRadians = .42f,
        SpeedSteerFadeRange = .85f,
        MinSpeedSteerFactor = .14f,
        LateralGripCoefficient = 14,
        WheelAttachHeightOffset = 0
    };

    internal static readonly VehicleDriftSettings DriftSettings = VehicleDriftSettings.Default;

    private static readonly ChaseCameraSettings View = new()
    {
        PivotHeightMeters = 1.3f,
        RestDistanceMeters = 5.5f,
        FastDistanceMeters = 7.5f,
        FastLookAheadMeters = 2,
        FastFovGainRadians = .25f,
        FullFramingSpeedMetersPerSecond = 26
    };

    private readonly VehicleDriftSettings _driftSettings;
    private readonly KeyboardState _keys = new();
    private readonly Hud _hud = new();
    private readonly Entity[] _wheels = new Entity[VehicleController.WheelCount];
    private readonly PoseTrackRecorder _recorder = new(1 / 60f, 6, 0, MaxLapSeconds);
    private PhysicsWorld _world = null!;
    private Entity _kart, _ghost;
    private Vector3 _spawn, _heading, _toOrigin;
    private Quaternion _spawnOrientation;
    private Camera3D _camera;
    private float _lostDistance, _stuck, _viewSpeed;

    public KartRace() : this(DriftSettings) { }

    internal KartRace(VehicleDriftSettings driftSettings) => _driftSettings = driftSettings;

    internal CoursePath Course { get; private set; } = null!;
    internal LapRules Rules { get; private set; } = null!;
    internal VehicleController Vehicle { get; private set; } = null!;
    internal VehicleDrift Drift { get; private set; } = null!;
    internal Entity GhostEntity => _ghost;
    internal PoseTrack? Ghost { get; private set; }
    internal bool GhostActive { get; private set; }
    internal Entity KartEntity => _kart;
    internal int Returns { get; private set; }

    protected override async ValueTask LoadAsync(CancellationToken cancellationToken)
    {
        var level = await AuthoredWorld.LoadAsync(
            Path.Combine(AppContext.BaseDirectory, "Assets", "circuit", CookedWorldIndex.FileName), cancellationToken);
        _world = new(new(0, -9.81f, 0), workerThreadCount: 1);
        level.Populate(Scene, _world);

        var points = new List<CoursePoint>();
        for (int i = 1; level.TryGetObject($"course.{i}", out var point); i++)
            points.Add(new(point.WorldPosition, Number(point, "left"), Number(point, "right"), Number(point, "bank")));
        Course = new(points.ToArray(), closed: true);

        var checkpoints = new List<float>();
        for (int i = 1; level.TryGetObject($"checkpoint.{i}", out var checkpoint); i++)
            checkpoints.Add(i == 1 ? 0 : CourseProgress.Start(Course, checkpoint.WorldPosition).Distance);
        var rules = level.GetObject("rules");
        _lostDistance = Number(rules, "lostDistance");
        Rules = new(Course, [.. checkpoints], (int)Number(rules, "laps"));

        _kart = Entity("kart");
        _ghost = Entity("ghost");
        for (int i = 0; i < _wheels.Length; i++)
            _wheels[i] = Entity($"kart.wheel.{i + 1}");
        var frontLeft = Vector3.Transform(_wheels[0].Position - _kart.Position, Quaternion.Conjugate(_kart.Orientation));
        var settings = KartSettings with { TrackHalfWidth = -frontLeft.X, WheelbaseHalfLength = -frontLeft.Z };

        // The model's origin is on the ground, below the chassis centre by the length of the loaded suspension.
        var sag = settings.ChassisMassKg / 4 * 9.81f / settings.SuspensionStiffness;
        _toOrigin = new(0, -(settings.SuspensionRestLength - sag + settings.WheelRadius), 0);
        var spawn = level.GetObject("spawn");
        _spawnOrientation = spawn.WorldRotation.Value;
        _spawn = (Vector3)spawn.WorldPosition - _toOrigin;
        Vehicle = new(_world, _spawn, _spawnOrientation, settings);
        Drift = new(Vehicle, _world, _driftSettings);
        Restart();

        Entity Entity(string id) => level.TryGetEntity(id, out var entity)
            ? entity
            : throw new InvalidDataException($"Level object '{id}' needs a mesh.");
        static float Number(CookedRegionEntity obj, string key) =>
            (float)(Array.Find(obj.Extras, extra => extra.Key == key)?.NumberValue
                ?? throw new InvalidDataException($"Level object '{obj.EffectiveId}' needs the number '{key}'."));
    }

    /// <summary>Starts the race again. The best lap and its ghost stay.</summary>
    protected override void Restart()
    {
        Returns = 0;
        Place(_spawn, _spawnOrientation);
        Rules.Restart(_spawn);
        _recorder.Reset();
        GhostActive = _ghost.Visible = false;
        Window.Title = Title;
        _hud.Update(Rules, 0, 0);
    }

    protected override bool HandleInput(in InputEvent input)
    {
        _keys.Process(input);
        return input.Kind == InputEventKind.Key && input.Key == KeyCode.Space;
    }

    protected override void Update(float deltaTime)
    {
        // W is -Z.
        var input = Rules.Finished
            ? new VehicleInput(0, 0, Brake: .5f)
            : new VehicleInput(-Movement.Z, Movement.X);
        var grass = 0f;
        var wheels = Vehicle.State.Wheels;
        for (int i = 0; i < _wheels.Length; i++)
            if (wheels[i].IsGrounded && wheels[i].SurfaceTag != RoadTag) grass += .25f;
        Drift.Step(input, _keys.IsDown(KeyCode.Space) && !Rules.Finished, deltaTime,
            float.Lerp(1, GrassGrip, grass), float.Lerp(1, GrassPower, grass));
        _world.Step(deltaTime);
        var state = Vehicle.RefreshState();

        var (onCourse, crossedLine) = Rules.Advance(state.Position, deltaTime);
        var fine = onCourse && !Vehicle.IsFlipped && MathF.Abs(Rules.Projection.LateralOffset) < _lostDistance;
        _stuck = fine ? 0 : _stuck + deltaTime;
        if (_stuck > StuckSeconds)
        {
            Returns++;
            var point = Rules.ReturnPoint;
            Place(point.Position - Vector3.Transform(_toOrigin, point.Orientation), point.Orientation);
            Rules.Return();
            _recorder.MarkDiscontinuity();
        }

        Present(deltaTime);
        Record(crossedLine);
        _hud.Update(Rules, _driftSettings.Tiers.Count == 0 ? 0 : Drift.ChargeSeconds / _driftSettings.Tiers[^1].ChargeSeconds, Drift.Tier);
    }

    private void Record(bool crossedLine)
    {
        if (Rules.Lap == 0) return;
        if (!Rules.Finished || crossedLine)
            _recorder.TryAppend(_kart.Position, _kart.Orientation);
        if (crossedLine)
        {
            if (Rules.LastSeconds > 0)
            {
                // The best lap replaces the ghost. A lap too long to record leaves none.
                if (Rules.LastSeconds == Rules.BestSeconds)
                    Ghost = _recorder.IsFull ? null : _recorder.ToTrack();
                Window.Title = Rules.Finished
                    ? $"Kart   |   Finished! Best lap {Rules.BestSeconds:F2} s   |   R to race your ghost"
                    : $"Kart   |   Lap {Rules.LastSeconds:F2} s   Best {Rules.BestSeconds:F2} s   |   Space drift   R restart";
            }
            _recorder.Reset();
            _recorder.TryAppend(_kart.Position, _kart.Orientation);
        }

        var wasActive = GhostActive;
        GhostActive = Ghost is not null && !Rules.Finished && Rules.Seconds <= Ghost.Duration;
        if (GhostActive) (_ghost.Position, _ghost.Orientation) = Ghost!.Sample(Rules.Seconds);
        if (!wasActive || crossedLine) _ghost.ResetMotion();
        // It would hide the player's kart while they overlap.
        _ghost.Visible = GhostActive && Vector3.DistanceSquared(_ghost.Position, _kart.Position) > GhostGap * GhostGap;
    }

    private void Place(Vector3 position, Quaternion orientation)
    {
        Vehicle.SetPose(position, orientation);
        Drift.Reset();
        _stuck = _viewSpeed = 0;
        _heading = Vehicle.State.Forward;
        Present(0);
        _kart.ResetMotion();
        foreach (var wheel in _wheels) wheel.ResetMotion();
    }

    private void Present(float deltaTime)
    {
        var state = Vehicle.State;
        _kart.Orientation = state.Orientation;
        _kart.Position = state.Position + Vector3.Transform(_toOrigin, state.Orientation);
        for (int i = 0; i < _wheels.Length; i++)
        {
            var wheel = state.Wheels[i];
            // The hub follows the pose after the step. The wheel state is from before it.
            var hub = Vehicle.LocalWheelOffset(i) - new Vector3(0, wheel.SuspensionLength, 0);
            _wheels[i].Position = state.Position + Vector3.Transform(hub, state.Orientation);
            _wheels[i].Orientation = Quaternion.Normalize(state.Orientation
                * Quaternion.CreateFromAxisAngle(Vector3.UnitY, wheel.SteerAngleRadians)
                * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -wheel.SpinAngleRadians));
        }

        // The camera follows the travel, so a drift shows the kart's side.
        var travel = state.LinearVelocity with { Y = 0 };
        var target = state.ForwardSpeedMetersPerSecond > 4 ? Vector3.Normalize(travel) : state.Forward with { Y = 0 };
        _heading = Vector3.Lerp(_heading, target, 1 - MathF.Exp(-7 * deltaTime));
        _viewSpeed += (state.ForwardSpeedMetersPerSecond - _viewSpeed) * (1 - MathF.Exp(-4 * deltaTime));
        _camera = VehicleChaseCamera.CreateCamera(VehicleChaseCamera.Frame(_kart.Position, _heading, _viewSpeed, View),
            _heading, Vector3.UnitY, .3f);
    }

    public override Camera3D GetViewCamera() => _camera;

    protected override void ConfigureRenderer(IViewportRenderer renderer) =>
        renderer.Atmosphere = new ViewportAtmosphere(
            new(.62f, .84f, .97f), new(.16f, .45f, .85f), 90, 420,
            new(.62f, .72f, .9f), new(.36f, .34f, .32f), toneMappingEnabled: true);

    protected override void Draw(IViewportRenderer renderer) => renderer.SetOverlayRectangles(_hud.Rectangles);

    protected override void Unload()
    {
        Vehicle?.Dispose();
        _world?.Dispose();
    }
}
