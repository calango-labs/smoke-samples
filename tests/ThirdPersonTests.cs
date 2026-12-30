using Smoke.Platform;
using Smoke.Hosting;
using Smoke.Mathematics;
using Smoke.Physics;
using System.Numerics;
using ThirdPerson;
using Xunit;

namespace Smoke.Samples.Tests;

public sealed class ThirdPersonTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void CourseUsesRealInputAndOneLanding(int fps)
    {
        var game = new Walk();
        using var window = new GameWindow(game);
        var renderer = new NullViewportRenderer();
        var step = 0;
        var forward = -Vector3.UnitZ;
        var height = game.Body.Height;
        Run(fps, Vector3.UnitZ);
        Check(game.Body.State.Position.Z is > 2.45f and < 2.51f && game.View.Reach < .3f);
        Key(KeyCode.F);
        Key(KeyCode.Right);
        Run(fps / 5, default);
        Key(KeyCode.Right, false);
        Run(fps / 5, default);
        Key(KeyCode.Left);
        Run(fps / 5, default);
        Key(KeyCode.Left, false);
        Key(KeyCode.C);
        Run(fps * 5 / 2, forward);
        Key(KeyCode.C, false);
        Run(fps / 2, default);
        Check(game.Body.Height < height && game.Body.State.Position.Z is > -5.1f and < -4.9f);
        Run(fps * 2, forward);
        Check(game.Body.Height == height && game.Body.State.Position.Z < -10.9f);
        Check(game.Landing.Pulses == 0);
        Key(KeyCode.Space);
        window.Step(0, default);
        Run(fps / 2, default);
        Check(game.Body.State.Position.Y > 1);
        Run(fps / 2 + 2, default);
        Check(game.Landing.Pulses == 1 && game.Landing.Dust.ActiveCount == 12);
        Check(Vector3.Distance(game.Landing.Origin, game.Body.State.Position) < .01f);
        Run(fps, default);
        Check(game.Landing.Pulses == 1 && game.Landing.Shake.Trauma == 0 && game.Landing.Dust.ActiveCount == 0);
        window.Restart();
        Run(fps, default);
        Check(game.Body.State.Position.Length() < .01f && game.Landing.Pulses == 0);

        void Key(KeyCode key, bool down = true) =>
            window.ProcessInput(renderer, new(InputEventKind.Key, (int)key, IsDown: down));

        void Run(int frames, Vector3 direction)
        {
            for (int i = 0; i < frames; i++)
            {
                step++;
                window.Step(1d / fps, direction);
                Check(float.IsFinite(game.Pose.Eye.Length()) && game.View.Reach <= game.View.Desired + 1e-5f);
            }
        }

        void Check(bool ok)
        {
            if (!ok) Assert.Fail($"frame={step} feet={game.Body.State} height={game.Body.Height} " +
                $"boom={game.View.Reach}/{game.View.Desired} impulses={game.Landing.Pulses} dust={game.Landing.Dust.ActiveCount}");
        }
    }

    [Fact]
    public void CameraChecksFinalOffsetAndRecoversWithoutOvershoot()
    {
        using var world = new PhysicsWorld(Vector3.Zero, workerThreadCount: 1);
        world.AddStaticBox(new(.4f, 2, .4f), new(.48f, 0, 2));
        var orbit = new Orbit { Pitch = 0 };
        var collapsed = orbit.Resolve(default, world, new(-.48f, 0, -orbit.Distance), 0);
        Assert.Equal(Vector3.Zero, collapsed.Eye);
        Assert.True(float.IsFinite(collapsed.CreateViewMatrix().M11));
        orbit.Reset();
        orbit.Pitch = 0;
        var pose = orbit.Resolve(default, world, new(.1f, 0, 0), 0);
        Assert.InRange(pose.Eye.Z, 1.63f, 1.66f);
        orbit.Swap();
        var blocked = orbit.Reach;
        orbit.Resolve(default, world, default, 0);
        Assert.True(orbit.Reach <= blocked + .01f);
        orbit.Resolve(new(.48f, 0, 2), world, default, .1f);
        Assert.Equal(0, orbit.Reach);
        for (int i = 0; i < 120; i++)
        {
            var previous = orbit.Reach;
            orbit.Resolve(default, null, default, 1f / 60);
            Assert.InRange(orbit.Reach, previous, orbit.Desired);
        }
        Assert.InRange(orbit.Desired - orbit.Reach, 0, .0001f);
        orbit.Reset();
        orbit.Resolve(default, null, default, 0);
        Assert.Equal(orbit.Desired, orbit.Reach);
        orbit.ApplyZoomDelta(-100);
        Assert.Equal(orbit.MinDistance, orbit.Distance);
        orbit.ApplyLookDelta(0, 1000);
        Assert.Equal(orbit.MaxPitch, orbit.Pitch);
    }

    [Fact]
    public void DustAloneAndTwoPulsesRespectIndependentCapacities()
    {
        var bus = new GameEventBus();
        var impact = new Impact();
        impact.Emit(bus, Vector3.Zero, Vector3.UnitY, 1, false);
        Assert.Equal(12, impact.Dust.ActiveCount);
        Assert.False(bus.HasEvents<CameraImpulseEvent>());
        bus.Reserve<CameraImpulseEvent>(1);
        impact.Emit(bus, Vector3.UnitX, Vector3.UnitY, .2f, true);
        Assert.False(bus.TryPublish(new CameraImpulseEvent(.1f, 1)));
        impact.Emit(bus, Vector3.UnitZ, Vector3.UnitY, .4f, true);
        Assert.Equal(32, impact.Dust.ActiveCount);
        Assert.Equal(.4f, bus.Read<CameraImpulseEvent>()[1].Intensity);
        impact.Consume(bus);
        Assert.Equal(2, impact.Pulses);
        Assert.Equal(.6f, impact.Shake.Trauma, 5);
        impact.Shake.Step(.31f);
        Assert.Equal(0, impact.Shake.Trauma);
        impact.Reset();
        Assert.Equal(0, impact.Dust.ActiveCount);
    }

    [Fact]
    public void PausedHostFreezesFeedbackAndDisposalReleasesController()
    {
        var game = new Walk();
        using var builder = new GameHostBuilder();
        using (var host = builder.AddSubsystem(game).Build())
        {
            host.Initialize();
            game.Landing.Emit(host.Events, default, Vector3.UnitY, .8f, true);
            host.StepFrame(1d / 60);
            Assert.Equal(1, game.Landing.Pulses);
            Assert.False(host.Events.HasEvents<CameraImpulseEvent>());
            var pose = game.Pose;
            for (int i = 0; i < 60; i++) host.StepFrame(1d / 60, true);
            Assert.Equal(pose, game.Pose);
            Assert.Equal(.8f, game.Landing.Shake.Trauma);
            Assert.Equal(12, game.Landing.Dust.ActiveCount);
        }
        Assert.Throws<ObjectDisposedException>(() => game.Body.TrySetHeight(1));
    }

    [Theory]
    [InlineData(-4, .24f)]
    [InlineData(4, .5f)]
    public void StepAndRampSupportAscentAndDescent(float x, float minimum)
    {
        var game = new Walk();
        using var window = new GameWindow(game);
        game.Teleport(new(x, 0, -1));
        window.Step(1d / 60, default);
        for (int i = 0; i < 60; i++)
            window.Step(1d / 60, -Vector3.UnitZ);
        Assert.True(game.Body.State.IsGrounded);
        Assert.True(game.Body.State.Position.Y >= minimum - .005f);
        for (int i = 0; i < 60; i++)
        {
            window.Step(1d / 60, Vector3.UnitZ);
            Assert.True(game.Body.State.IsGrounded);
        }
        Assert.InRange(game.Body.State.Position.Y, -.005f, .005f);
        Assert.Equal(0, game.Landing.Pulses);
    }

    [Fact]
    public void WarmPathsAllocateNoManagedMemory()
    {
        using var builder = new GameHostBuilder();
        using var host = builder.Build();
        host.Initialize();

        var view = new Orbit();
        Measure("Orbit", () => view.Resolve(default, null, default, 1f / 60));

        var impact = new Impact();
        Measure("Dust only", () =>
        {
            impact.Dust.Clear();
            impact.Emit(host.Events, default, Vector3.UnitY, 1, false);
            impact.Dust.Update(1f / 60);
        });
        Assert.False(host.Events.HasEvents<CameraImpulseEvent>());

        var game = new Walk();
        using var window = new GameWindow(game);
        int tick = 0;
        Measure("Course", () =>
        {
            var move = tick++ / 60 % 2 == 0 ? -Vector3.UnitZ : Vector3.UnitZ;
            window.Step(1d / 60, move);
        });

        void Measure(string label, Action action)
        {
            const int count = 10000;
            for (int i = 0; i < 20000; i++) action();
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < count; i++) action();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start);
            output.WriteLine($"{label} {bytes} B, {elapsed.TotalMilliseconds:F3} ms per {count}");
            Assert.Equal(0, bytes);
        }
    }

    [Fact]
    public void RestartPreservesHeldCrouchAndOrbitUntilRelease()
    {
        var game = new Walk();
        using var window = new GameWindow(game);
        var renderer = new NullViewportRenderer();
        Key(KeyCode.C, true);
        Key(KeyCode.Right, true);
        window.Step(1d / 60, default);
        Key(KeyCode.R, true);
        window.Step(1d / 60, default);
        Assert.True(game.Body.Height < game.Body.Settings.Height);
        var yaw = game.View.Yaw;
        Assert.True(yaw < 0);

        Key(KeyCode.C, false);
        Key(KeyCode.Right, false);
        window.Step(1d / 60, default);
        Assert.Equal(game.Body.Settings.Height, game.Body.Height);
        Assert.Equal(yaw, game.View.Yaw);

        void Key(KeyCode key, bool down) =>
            window.ProcessInput(renderer, new(InputEventKind.Key, (int)key, IsDown: down));
    }

    [Fact]
    public void TeleportClearsPendingInputBoomAndLiveEffects()
    {
        var game = new Walk();
        using var window = new GameWindow(game);
        var renderer = new NullViewportRenderer();
        window.Step(1d / 60, default);
        window.ProcessInput(renderer, new(InputEventKind.Key, (int)KeyCode.Space, IsDown: true));
        game.Landing.Shake.AddTrauma(1);
        game.Teleport(new(0, 0, -5));
        Assert.True(game.Body.Height < game.Body.Settings.Height);
        game.Teleport(new(0, 0, -14));
        Assert.Equal(game.Body.Settings.Height, game.Body.Height);
        Assert.Equal(game.View.Desired, game.View.Reach);
        Assert.Equal(0, game.Landing.Shake.Trauma);
        window.Step(1d / 30, default);
        Assert.True(game.Body.State.IsGrounded);
        Assert.Equal(0, game.Landing.Pulses);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void BlendedShoulderAndImpulseStayOutsideTheCorner(int fps)
    {
        using var world = new PhysicsWorld(Vector3.Zero, workerThreadCount: 1);
        using var body = new CharacterController(world, new() { EnableCharacterContacts = true }, default);
        var pivot = Vector3.UnitY;
        var orbit = new Orbit { Pitch = 0 };
        orbit.Resolve(pivot, world, default, 0);
        Assert.Equal(orbit.Desired, orbit.Reach);
        world.AddStaticBox(new(1, 2, .2f), new(.6f, 1, 1));
        var shake = new Smoke.Camera.CameraTrauma();
        shake.AddTrauma(1);
        orbit.Swap();
        for (int i = 0; i < fps; i++)
        {
            var camera = orbit.Resolve(pivot, world, shake.Evaluate().Translation, 1f / fps);
            Assert.False(world.SweepSphere(pivot, Orbit.Radius, camera.Eye - pivot, CollisionLayer.All, out _));
            if (i == 0) Assert.True(orbit.Reach < 1);
            shake.Step(1f / fps);
        }
        Assert.InRange(orbit.Desired - orbit.Reach, 0, .01f);
    }
}
