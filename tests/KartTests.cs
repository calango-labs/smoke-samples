using Kart;
using Kart.Authoring;
using Smoke.Assets.Authoring.World;
using Smoke.Assets.Gltf;
using Smoke.Navigation;
using Smoke.Platform;
using Smoke.Vehicles;
using System.Numerics;
using Xunit;

namespace Smoke.Samples.Tests;

public sealed class KartTests(ITestOutputHelper output)
{
    [Fact]
    public async Task TheRaceCanBeFinishedAndTheGhostRepeatsTheBestLap()
    {
        await using var run = await Run.StartAsync();
        var game = run.Game;
        run.Until(() => game.Rules.Lap == 1);
        Assert.False(game.GhostActive);

        // Remember where the kart was in every step of the first lap.
        var lap = new List<Vector3>();
        run.Until(() => game.Rules.Lap == 2, () => lap.Add(game.KartEntity.Position));
        lap.Add(game.KartEntity.Position);
        var first = game.Rules.LastSeconds;
        Assert.Equal(first, game.Rules.BestSeconds);
        Assert.Equal(first, game.Ghost!.Duration, .001f);

        var ghost = new List<Vector3>();
        var seen = 0;
        run.Until(() => game.Rules.Lap == 3 || !game.GhostActive, () =>
        {
            ghost.Add(game.GhostEntity.Position);
            if (game.GhostEntity.Visible) seen++;
        });
        Assert.True(seen > 0);
        Assert.True(ghost.Count > lap.Count * .9f, $"{ghost.Count} of {lap.Count}");
        for (int i = 0; i < ghost.Count; i++)
            Assert.True(Vector3.Distance(lap[i], ghost[i]) < .15f, $"step {i}: {lap[i]} {ghost[i]}");

        run.Until(() => game.Rules.Finished);
        Assert.False(game.GhostActive);
        Assert.Equal(0, game.Returns);
        output.WriteLine($"first lap {first:F2} s, best {game.Rules.BestSeconds:F2} s, race {run.Seconds:F1} s, {run.Boosts} boosts");
        Assert.True(run.Boosts > 0);

        // The ghost survives a restart and leaves with the next lap.
        run.Key(KeyCode.R);
        Assert.Equal((0, false), (game.Rules.Lap, game.GhostActive));
        run.Until(() => game.Rules.Lap == 1);
        Assert.True(game.GhostActive);
    }

    [Fact]
    public async Task DriftingMakesTheLapFaster()
    {
        var with = await LapAsync(true);
        var without = await LapAsync(false);
        output.WriteLine($"lap with drift {with:F2} s, without {without:F2} s");
        Assert.True(with < without - .5f, $"{with} {without}");

        static async Task<float> LapAsync(bool drift)
        {
            await using var run = await Run.StartAsync(drift);
            run.Until(() => run.Game.Rules.Lap == 2);
            Assert.Equal(drift, run.Boosts > 0);
            return run.Game.Rules.LastSeconds;
        }
    }

    [Fact]
    public async Task DrivingBackOverTheLineCountsNoLap()
    {
        await using var run = await Run.StartAsync();
        run.Until(() => run.Game.Rules.Lap == 1);
        for (int pass = 0; pass < 2; pass++)
        {
            DriveAcross(1, backwards: true);
            DriveAcross(-1, backwards: false);
        }
        Assert.Equal(1, run.Game.Rules.Lap);
        Assert.Null(run.Game.Ghost);

        void DriveAcross(float z, bool backwards)
        {
            for (int i = 0; run.Game.Rules.Distance > run.Game.Course.Length / 2 != backwards; i++)
            {
                Assert.True(i < 900, run.Describe());
                run.Step(1, new(0, 0, z));
            }
        }
    }

    [Fact]
    public async Task ALostKartReturnsToTheLastCheckpoint()
    {
        await using var run = await Run.StartAsync();
        var game = run.Game;
        run.Until(() => game.Rules.Distance > game.Course.Length * .6f && game.Rules.Lap == 1);
        var point = game.Rules.ReturnPoint;
        Assert.True(point.Distance > 50, run.Describe());
        game.Vehicle.SetPose(game.Vehicle.State.Position + new Vector3(0, 60, 0), game.Vehicle.State.Orientation);
        for (int i = 0; game.Returns == 0; i++)
        {
            Assert.True(i < 300, run.Describe());
            run.Step(1, default);
        }
        Assert.True(Vector3.Distance(point.Position, game.KartEntity.Position) < .3f, run.Describe());
        run.Until(() => game.Rules.Lap == 2);
        Assert.Equal(1, game.Returns);
    }

    [Fact]
    public async Task ALapBehindTheGhostAllocatesNothing()
    {
        await using var run = await Run.StartAsync();
        run.Until(() => run.Game.Rules.Lap == 2);
        run.StepDriver(300);
        Assert.True(run.Game.GhostActive);
        var before = GC.GetAllocatedBytesForCurrentThread();
        run.StepDriver(600);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public async Task TheCommittedAssetsMatchTheirSource()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "smoke-samples.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var assets = Path.Combine(root.FullName, "samples", "Kart", "Assets");
        var temp = Directory.CreateTempSubdirectory("kart");
        try
        {
            var source = Path.Combine(assets, "level.glb");
            if (OperatingSystem.IsWindows())
            {
                // Trigonometry differs in the last bit between platforms.
                Assert.Equal(GlbSceneWriter.Encode(Level.Build()), File.ReadAllBytes(source));
            }
            var cooked = await GlbWorldPipeline.CookWorldAsync(source, temp.FullName,
                new WorldCookOptions { RequireSemanticIds = true }, TestContext.Current.CancellationToken);
            Assert.True(cooked.Published);
            Assert.Equal(Files(Path.Combine(assets, "circuit")), Files(temp.FullName));
        }
        finally
        {
            temp.Delete(true);
        }

        // Region and asset names contain the hash of their content.
        static string[] Files(string folder) => [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/')).Order(StringComparer.Ordinal)];
    }

    /// <summary>Drives with the keyboard events and fixed steps of the real window.</summary>
    private sealed class Run : IAsyncDisposable
    {
        private readonly NullViewportRenderer _renderer = new();
        private readonly GameWindow _window;
        private readonly bool _drift;
        private int _steps;
        private bool _held;

        private Run(KartRace game, GameWindow window, bool drift) => (Game, _window, _drift) = (game, window, drift);

        public KartRace Game { get; }
        public int Boosts { get; private set; }
        public float Seconds => _steps / 60f;

        public static async Task<Run> StartAsync(bool drift = true)
        {
            var game = new KartRace();
            var run = new Run(game, await GameWindow.CreateAsync(game, cancellationToken: TestContext.Current.CancellationToken), drift);
            run.Step(30, default);
            return run;
        }

        public void Step(int count, Vector3 direction)
        {
            for (int i = 0; i < count; i++, _steps++)
                _window.Step(1d / 60, direction);
        }

        public void Key(KeyCode key)
        {
            Send(key, true);
            Send(key, false);
        }

        public void Until(Func<bool> done, Action? eachStep = null)
        {
            for (int i = 0; !done(); i++)
            {
                Assert.True(i < 5400, "Waited too long. " + Describe());
                eachStep?.Invoke();
                StepDriver(1);
            }
        }

        /// <summary>Steers at a point ahead, brakes for curves and drifts through the long ones.</summary>
        public void StepDriver(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var state = Game.Vehicle.State;
                var speed = state.ForwardSpeedMetersPerSecond;
                var distance = Game.Rules.Distance;
                var target = Game.Course.Sample(Game.Course.WrapDistance(distance + 4 + speed * .45f)).Position - state.Position;
                var travel = speed > 4 ? state.LinearVelocity : state.Forward;
                var angle = MathF.Atan2(travel.X * target.Z - travel.Z * target.X, travel.X * target.X + travel.Z * target.Z);

                float now = Curvature(distance), ahead = Curvature(distance + speed * .4f);
                var hold = _drift && speed > 8 && (_held ? MathF.Abs(ahead) > .02f && Game.Drift.Direction * angle > -.12f
                    : MathF.Abs(now) > .03f && now * ahead > 0 && angle * now > 0 && MathF.Abs(angle) > .06f);
                if (_held && !hold && Game.Drift.Tier > 0) Boosts++;
                if (hold != _held) Send(KeyCode.Space, _held = hold);

                // The speed that still allows braking for each curve ahead. A drift turns faster than the tires do.
                var limit = float.MaxValue;
                for (int d = 0; d < 32; d += 2)
                {
                    var curvature = MathF.Max(MathF.Abs(Curvature(distance + d)), .001f);
                    var corner = _drift ? 1.1f / curvature : MathF.Sqrt(10 / curvature);
                    limit = MathF.Min(limit, MathF.Sqrt(corner * corner + 2 * 8 * d));
                }
                var throttle = speed < limit ? 1 : speed > limit + 1 ? -1 : 0;
                Step(1, new(Math.Clamp(angle * 3, -1, 1), 0, -throttle));
            }
        }

        public string Describe() => $"t={Seconds:F2} lap={Game.Rules.Lap} distance={Game.Rules.Distance:F1} of {Game.Course.Length:F1} " +
            $"offset={Game.Rules.Projection.LateralOffset:F2} speed={Game.Vehicle.State.ForwardSpeedMetersPerSecond:F1} " +
            $"drift={Game.Drift.Direction} returns={Game.Returns} at {Game.Vehicle.State.Position}";

        public ValueTask DisposeAsync() => _window.DisposeAsync();

        private float Curvature(float distance) => Game.Course.Sample(Game.Course.WrapDistance(distance)).Curvature;

        private void Send(KeyCode key, bool down) =>
            _window.ProcessInput(_renderer, new(InputEventKind.Key, (int)key, IsDown: down));
    }
}
