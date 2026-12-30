using Smoke;
using Smoke.Graphics.Abstractions;
using Smoke.Hosting;
using Smoke.Mathematics;
using Smoke.Physics;
using Smoke.Platform;
using System.Numerics;

namespace ThirdPerson;

internal sealed class Walk : Game
{
    internal readonly Orbit View = new();
    internal readonly Impact Landing = new();
    internal Camera3D Pose { get; private set; }
    internal CharacterController Body { get; private set; } = null!;
    private PhysicsWorld _world = null!;
    private readonly KeyboardState _keys = new();
    private readonly Entity[] _sparks = new Entity[32];
    private readonly ViewportMeshInstance[] _instances = new ViewportMeshInstance[32];
    private Entity _standing, _crouched, _nose;
    private bool _jump;
    private float _low;
    private float _eyeHeight;
    private Vector3 _facing;

    protected override void Load()
    {
        _world = new(new(0, -10, 0), workerThreadCount: 1);
        var settings = new CharacterControllerSettings();
        Body = new(_world, settings, default);
        _low = settings.Height * .6f;
        Course.Build(Scene, _world, settings, _low);
        Events.Reserve<CameraImpulseEvent>(8);
        _standing = Avatar(settings.Height);
        _crouched = Avatar(_low);
        _nose = Scene.Add(Primitives.Cube(.16f), default, new(1, .8f, .1f));
        for (int i = 0; i < _sparks.Length; i++)
            _sparks[i] = Scene.Add(Primitives.Cube(.08f), default, new(1, .65f, .1f));
        Restart();

        Entity Avatar(float height) =>
            Scene.Add(Primitives.Box(new(.48f, height, .48f)), default, new(.05f, .8f, .65f));
    }

    protected override void Restart() => Teleport(default);

    internal void Teleport(Vector3 feet)
    {
        // Destinations must fit the low capsule. Probe the remaining headroom on arrival.
        Body.TrySetHeight(_low);
        Body.Teleport(feet);
        Body.TrySetHeight(Body.Settings.Height);
        _keys.EndFrame();
        _jump = false;
        _facing = -Vector3.UnitZ;
        _eyeHeight = Body.Height * .83f;
        View.Reset();
        Landing.Reset();
        Events.Clear<CameraImpulseEvent>();
        PresentPose(0);
    }

    protected override bool HandleInput(in InputEvent input)
    {
        _keys.Process(input);
        if (input.Kind == InputEventKind.Focus && !input.IsDown) _jump = false;
        if (input.Kind != InputEventKind.Key || !input.IsDown || input.IsRepeat) return false;
        switch (input.Key)
        {
            case KeyCode.Space: _jump = true; break;
            case KeyCode.F: View.Swap(); break;
            case KeyCode.PageUp: View.ApplyZoomDelta(-.4f); break;
            case KeyCode.PageDown: View.ApplyZoomDelta(.4f); break;
            default: return false;
        }
        return true;
    }

    protected override void Update(float deltaTime)
    {
        var turn = 1.8f * deltaTime / View.LookRadiansPerPixel;
        View.ApplyLookDelta(turn * _keys.Axis(KeyCode.Right, KeyCode.Left),
            turn * _keys.Axis(KeyCode.Up, KeyCode.Down));
        Body.TrySetHeight(_keys.IsDown(KeyCode.C) ? _low : Body.Settings.Height);
        var motion = Camera3D.ProjectGroundMovement(new(Movement.X, -Movement.Z), View.Yaw);
        if (motion.LengthSquared() > 1e-6f)
            _facing = Vector3.Normalize(new Vector3(motion.X, 0, motion.Y));
        var before = Body.State;
        var after = Body.Step(new(motion * 3, _jump), deltaTime);
        _jump = false;
        _world.Step(deltaTime);
        Landing.Dust.Update(deltaTime);
        Landing.Shake.Step(deltaTime);
        if (!before.IsGrounded && after.IsGrounded && before.Velocity.Y < -1)
            Landing.Emit(Events, after.Position, after.GroundNormal, MathF.Min(1, -before.Velocity.Y / 6), true);
        _keys.EndFrame();
        _eyeHeight += (Body.Height * .83f - _eyeHeight) * (1 - MathF.Exp(-15 * deltaTime));
        _eyeHeight = MathF.Min(_eyeHeight, Body.Height);
    }

    protected override void OnLateUpdate(in FrameStepContext frame)
    {
        if (frame.IsSimulationPaused) return;
        Landing.Consume(Events);
        PresentPose(frame.SimulationDeltaSecondsF);
    }

    private void PresentPose(float dt)
    {
        var feet = Body.State.Position;
        Pose = View.Resolve(feet + _eyeHeight * Vector3.UnitY, _world, Landing.Shake.Evaluate().Translation, dt);
        bool visible = View.Reach > 1.35f;
        _standing.Visible = visible && Body.Height == Body.Settings.Height;
        _crouched.Visible = visible && !_standing.Visible;
        _standing.Position = _crouched.Position = feet + Vector3.UnitY * (Body.Height / 2);
        _nose.Visible = visible;
        _nose.Position = feet + Vector3.UnitY * (Body.Height * .75f) + _facing * .32f;
        var count = Landing.Dust.BuildInstances(Pose.Eye, _instances);
        for (int i = 0; i < _sparks.Length; i++)
        {
            _sparks[i].Visible = i < count;
            if (i < count) _sparks[i].Position = _instances[i].Position;
        }
    }

    protected override void Draw(IViewportRenderer renderer) => renderer.SetCamera(Pose);

    protected override void Unload()
    {
        Body?.Dispose();
        _world?.Dispose();
    }
}
