using Smoke;
using Smoke.Animation;
using Smoke.Assets;
using Smoke.Assets.World;
using Smoke.Characters;
using Smoke.Graphics.Abstractions;
using Smoke.Hosting;
using Smoke.Mathematics;
using Smoke.Physics;
using Smoke.Platform;
using System.Numerics;

namespace MovingIslands;

/// <summary>Rules only. The level GLB owns every position, collider, platform path, checkpoint and gem.</summary>
internal class Islands : Game
{
    internal const string Title = "Moving Islands   |   WASD move   Space jump, again in the air   Arrows look   R restart   Esc exit";
    private const float RunSpeed = 5f;
    // Metres the feet cover in one loop of each clip.
    private const float WalkStride = .55f, RunStride = 1.9f;
    private const float GemReach = 1.1f;

    internal static readonly CharacterControllerSettings PlayerSettings = new()
    {
        Height = 1.6f,
        JumpSpeed = 7.5f,
        CoyoteTime = .12f,
        MaxAirJumps = 1
    };

    private readonly CharacterControllerSettings _settings;
    private readonly KeyboardState _keys = new();
    private readonly FollowView _view = new();
    private readonly List<Vector3> _checkpoints = [];
    private readonly List<Entity> _gems = [];
    private ViewportOverlayRectangle[] _bars = [];
    private PhysicsWorld _world = null!;
    private AnimatedCharacter _avatar = null!;
    private Vector3 _goal, _facing;
    private float _fallHeight, _checkpointReach, _goalReach, _gemTime;
    private bool _jump;

    public Islands() : this(PlayerSettings) { }

    internal Islands(CharacterControllerSettings settings) => _settings = settings;

    internal CharacterController Body { get; private set; } = null!;
    internal List<MovingPlatform> Platforms { get; } = [];
    internal IReadOnlyList<Vector3> Checkpoints => _checkpoints;
    internal Entity Avatar => _avatar.Entity;
    internal Vector3 Goal => _goal;
    internal int GemCount => _gems.Count;
    internal int Gems { get; private set; }
    internal int Checkpoint { get; private set; }
    internal int Falls { get; private set; }
    internal bool Finished { get; private set; }

    protected override async ValueTask LoadAsync(CancellationToken cancellationToken)
    {
        var assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        var level = await AuthoredWorld.LoadAsync(Path.Combine(assets, "world", CookedWorldIndex.FileName), cancellationToken);
        var model = SkinnedModelAsset.LoadCooked(Path.Combine(assets, "player.smchar"));

        _world = new(new(0, -20, 0), workerThreadCount: 1);
        var platforms = new List<CookedRegionEntity>();
        level.Populate(Scene, _world, solid =>
        {
            if (solid.Role != "platform") return true;
            platforms.Add(solid);
            return false;
        });
        foreach (var platform in platforms)
            Platforms.Add(new(_world, Entity(level, platform.EffectiveId), platform));

        // Checkpoint 0 is the spawn.
        _checkpoints.Add(level.GetObject("spawn").WorldPosition);
        for (int i = 1; level.TryGetObject($"checkpoint.{i}", out var checkpoint); i++)
            _checkpoints.Add(checkpoint.WorldPosition);
        for (int i = 1; level.TryGetObject($"gem.{i}", out _); i++)
            _gems.Add(Entity(level, $"gem.{i}"));
        var goal = level.GetObject("goal");
        _goal = goal.WorldPosition;
        _goalReach = Number(goal, "radius");
        var rules = level.GetObject("rules");
        _fallHeight = ((Vector3)rules.WorldPosition).Y;
        _checkpointReach = Number(rules, "checkpointRadius");

        Body = new(_world, _settings, _checkpoints[0]);
        var locomotion = new LocomotionBlend(model.Skeleton,
            [new(model.GetClip("Idle"), 0), new(model.GetClip("Walk"), WalkStride), new(model.GetClip("Run"), RunStride)], 2.2f, .1f);
        _avatar = new(Scene, new CharacterAnimationSet(model, locomotion, model.GetClip("Jump")), _checkpoints[0]);
        _bars = new ViewportOverlayRectangle[_gems.Count];
        Restart();

        static Entity Entity(AuthoredWorld level, string id) => level.TryGetEntity(id, out var entity)
            ? entity
            : throw new InvalidDataException($"Level object '{id}' needs a mesh.");
        static float Number(CookedRegionEntity obj, string key) =>
            (float)(Array.Find(obj.Extras, extra => extra.Key == key)?.NumberValue
                ?? throw new InvalidDataException($"Level object '{obj.EffectiveId}' needs the number '{key}'."));
    }

    protected override void Restart()
    {
        foreach (var platform in Platforms)
            platform.Reset();
        foreach (var gem in _gems)
            gem.Visible = true;
        Gems = Checkpoint = Falls = 0;
        _gemTime = 0;
        Finished = false;
        Window.Title = Title;
        for (int i = 0; i < _bars.Length; i++)
            PaintBar(i);
        Respawn();
    }

    internal void Respawn()
    {
        var feet = _checkpoints[Checkpoint];
        _jump = false;
        _facing = -Vector3.UnitZ;
        Body.Teleport(feet);
        _avatar.Restart(feet, _facing);
        _view.Reset(feet, 0);
    }

    protected override bool HandleInput(in InputEvent input)
    {
        _keys.Process(input);
        if (input.Kind == InputEventKind.Focus && !input.IsDown) _jump = false;
        if (input.Kind != InputEventKind.Key || input.Key != KeyCode.Space) return false;
        _jump |= input.IsDown && !input.IsRepeat;
        return true;
    }

    protected override void Update(float deltaTime)
    {
        var turn = 2 * deltaTime / _view.LookRadiansPerPixel;
        _view.ApplyLookDelta(turn * _keys.Axis(KeyCode.Right, KeyCode.Left), turn * _keys.Axis(KeyCode.Up, KeyCode.Down));
        var motion = Finished ? Vector2.Zero : Camera3D.ProjectGroundMovement(new(Movement.X, -Movement.Z), _view.Yaw);
        if (motion.LengthSquared() > 1e-6f)
            _facing = new(motion.X, 0, motion.Y);

        // Platforms, then the character, then the world: a rider and its platform arrive together.
        foreach (var platform in Platforms)
            platform.Drive(deltaTime);
        var state = Body.Step(new(motion * RunSpeed, _jump && !Finished), deltaTime);
        _jump = false;
        _world.Step(deltaTime);
        foreach (var platform in Platforms)
            platform.Present();

        _facing = Vector3.Transform(_facing, Quaternion.CreateFromAxisAngle(Vector3.UnitY, Body.SupportYawDelta));
        if (state.Position.Y < _fallHeight)
        {
            Falls++;
            Respawn();
            return;
        }

        // The legs follow the speed over the platform, not over the world.
        _avatar.Advance(deltaTime, state with { Velocity = new(motion.X * RunSpeed, state.Velocity.Y, motion.Y * RunSpeed) }, _facing);
        _avatar.Commit();
        _view.Follow(state.Position, _world, deltaTime);
        Collect(state, deltaTime);
    }

    private void Collect(in CharacterState state, float deltaTime)
    {
        _gemTime += deltaTime;
        var spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _gemTime * 2 % MathF.Tau);
        var chest = state.Position + new Vector3(0, Body.Height / 2, 0);
        for (int i = 0; i < _gems.Count; i++)
        {
            var gem = _gems[i];
            if (!gem.Visible) continue;
            gem.Orientation = spin;
            if (Vector3.DistanceSquared(chest, gem.Position) > GemReach * GemReach) continue;
            gem.Visible = false;
            PaintBar(Gems++);
        }

        if (!state.IsGrounded) return;
        for (int i = Checkpoint + 1; i < _checkpoints.Count; i++)
            if (Vector3.DistanceSquared(state.Position, _checkpoints[i]) < _checkpointReach * _checkpointReach)
                Checkpoint = i;
        if (Finished || Vector3.DistanceSquared(state.Position, _goal) > _goalReach * _goalReach) return;
        Finished = true;
        Window.Title = $"Moving Islands   |   You made it!   Gems {Gems}/{_gems.Count}   Falls {Falls}   |   R to play again";
    }

    private void PaintBar(int i) => _bars[i] = new(new Vector4(24 + i * 40, 24, 32, 12),
        i < Gems ? new(.36f, .55f, 1, 1) : new(.1f, .17f, .26f, 1));

    public override Camera3D GetViewCamera() => _view.Camera;

    protected override void ConfigureRenderer(IViewportRenderer renderer) =>
        renderer.Atmosphere = new ViewportAtmosphere(
            new(.62f, .84f, .97f), new(.16f, .45f, .85f), 45, 190,
            new(.62f, .72f, .9f), new(.36f, .34f, .32f), toneMappingEnabled: true);

    protected override void Draw(IViewportRenderer renderer) => renderer.SetOverlayRectangles(_bars);

    protected override void Unload()
    {
        Body?.Dispose();
        _world?.Dispose();
    }
}
