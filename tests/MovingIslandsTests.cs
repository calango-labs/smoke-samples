using MovingIslands;
using MovingIslands.Authoring;
using Smoke.Assets.Authoring.World;
using Smoke.Assets.Gltf;
using Smoke.Platform;
using Smoke.Physics;
using System.Numerics;
using Xunit;

namespace Smoke.Samples.Tests;

public sealed class MovingIslandsTests(ITestOutputHelper output)
{
    [Fact]
    public async Task TheWholeCourseCanBeFinishedThroughRealInput()
    {
        await using var run = await Run.StartAsync();
        run.RideTheFerry();
        Assert.Equal(1, run.Game.Checkpoint);
        run.WalkTo(-2, -20);
        run.JumpToTheHighIsland();
        run.RideTheLift();
        Assert.Equal(2, run.Game.Checkpoint);

        run.WalkTo(0, -41);
        run.JumpTo(0, -45.6f);
        // The disc keeps turning under the feet, so only pass near the gem.
        run.Until(() => run.Feet.X > 1, 1.6f, -45.6f);
        run.Until(() => MathF.Abs(run.Shuttle.X) < 1 && MathF.Abs(run.Feet.X) < 1, 0, -47.3f);
        run.JumpTo(0, -51.4f);
        Assert.Equal(run.Game.Platforms[3].Body, run.Game.Body.SupportBody);
        run.Until(() => MathF.Abs(run.Shuttle.X) < 2, null, -52.2f);
        run.JumpTo(0, -57);
        run.Until(() => run.Game.Finished, 0, -59.4f);

        Assert.Equal(0, run.Game.Falls);
        output.WriteLine($"{run.Seconds:F1} s, {run.Game.Gems}/{run.Game.GemCount} gems");
        Assert.Equal(6, run.Game.GemCount);
        Assert.Equal(run.Game.GemCount, run.Game.Gems);
    }

    [Fact]
    public async Task PlatformsCarryAPlayerWhoStandsStill()
    {
        await using var run = await Run.StartAsync();
        run.BoardTheFerry();
        run.Step(60, default);
        var offset = run.Feet - run.Game.Platforms[0].Position;
        var start = run.Feet;
        run.Step(180, default);
        Assert.True(Vector3.Distance(start, run.Feet) > 3, run.Describe());
        Assert.True(Vector3.Distance(offset, run.Feet - run.Game.Platforms[0].Position) < .01f, run.Describe());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task TheHighIslandNeedsTheSecondJump(int airJumps, bool reaches)
    {
        await using var run = await Run.StartAsync(Islands.PlayerSettings with { MaxAirJumps = airJumps });
        run.RideTheFerry();
        run.JumpToTheHighIsland(check: false);
        Assert.Equal(reaches, run.Feet.Y > 2 && run.Game.Body.State.IsGrounded);
        Assert.Equal(reaches ? 0 : 1, run.Game.Falls);
    }

    [Theory]
    [InlineData(.12f, true)]
    [InlineData(0, false)]
    public async Task AJumpJustAfterTheEdgeStillCounts(float coyoteTime, bool jumps)
    {
        await using var run = await Run.StartAsync(Islands.PlayerSettings with { CoyoteTime = coyoteTime, MaxAirJumps = 0 });
        for (int i = 0; run.Game.Body.State.IsGrounded; i++)
        {
            Assert.True(i < 300, run.Describe());
            run.Step(1, -Vector3.UnitZ);
        }
        run.Step(3, -Vector3.UnitZ);
        run.PressJump();
        run.Step(1, -Vector3.UnitZ);
        Assert.Equal(jumps, run.Game.Body.State.Velocity.Y > 5);
    }

    [Fact]
    public async Task FallingReturnsToTheLastCheckpointAndRestartToTheSpawn()
    {
        await using var run = await Run.StartAsync();
        var ferry = new Vector3(0, 0, -6.6f);
        run.RideTheFerry();
        var gems = run.Game.Gems;
        Assert.True(gems > 0);
        for (int i = 0; run.Game.Falls == 0; i++)
        {
            Assert.True(i < 600, run.Describe());
            run.Step(1, Vector3.UnitX);
        }
        Assert.Equal(run.Game.Checkpoints[1], run.Feet);
        Assert.Equal(run.Feet, run.Game.Avatar.Position);
        Assert.Equal(gems, run.Game.Gems);

        run.Key(KeyCode.R);
        Assert.Equal(run.Game.Checkpoints[0], run.Feet);
        Assert.Equal((0, 0, 0), (run.Game.Gems, run.Game.Falls, run.Game.Checkpoint));
        Assert.Equal(ferry, run.Game.Platforms[0].Position);
        run.Step(30, default);
        Assert.True(run.Game.Body.State.IsGrounded);
        run.RideTheFerry();
    }

    [Fact]
    public async Task ASteadyRideAllocatesNothing()
    {
        await using var run = await Run.StartAsync();
        run.BoardTheFerry();
        run.Step(3000, default);
        var before = GC.GetAllocatedBytesForCurrentThread();
        run.Step(3000, default);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public async Task TheCommittedAssetsMatchTheirSource()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "smoke-samples.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var assets = Path.Combine(root.FullName, "samples", "MovingIslands", "Assets");
        var temp = Directory.CreateTempSubdirectory("moving-islands");
        try
        {
            var source = Path.Combine(assets, "level.glb");
            if (OperatingSystem.IsWindows())
            {
                // Trigonometry differs in the last bit between platforms.
                Assert.Equal(GlbSceneWriter.Encode(Level.Build()), File.ReadAllBytes(source));
                Assert.Equal(Player.Build(), File.ReadAllBytes(Path.Combine(assets, "player.glb")));
            }
            var cooked = await GlbWorldPipeline.CookWorldAsync(source, temp.FullName,
                new WorldCookOptions { RequireSemanticIds = true }, TestContext.Current.CancellationToken);
            Assert.True(cooked.Published);
            Assert.Equal(Files(Path.Combine(assets, "world")), Files(temp.FullName));
        }
        finally
        {
            temp.Delete(true);
        }

        // Region and asset names contain the hash of their content.
        static string[] Files(string folder) => [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/')).Order(StringComparer.Ordinal)];
    }

    /// <summary>Plays with the keyboard events and fixed steps of the real window.</summary>
    private sealed class Run : IAsyncDisposable
    {
        private readonly NullViewportRenderer _renderer = new();
        private readonly GameWindow _window;
        private int _steps;

        private Run(Islands game, GameWindow window) => (Game, _window) = (game, window);

        public Islands Game { get; }
        public Vector3 Feet => Game.Body.State.Position;
        public Vector3 Shuttle => Game.Platforms[3].Position;
        public float Seconds => _steps / 60f;

        public static async Task<Run> StartAsync(CharacterControllerSettings? settings = null)
        {
            var game = new Islands(settings ?? Islands.PlayerSettings);
            var run = new Run(game, await GameWindow.CreateAsync(game, cancellationToken: TestContext.Current.CancellationToken));
            run.Step(10, default);
            return run;
        }

        public void Step(int count, Vector3 direction)
        {
            for (int i = 0; i < count; i++, _steps++)
                _window.Step(1d / 60, direction);
        }

        public void Key(KeyCode key)
        {
            _window.ProcessInput(_renderer, new(InputEventKind.Key, (int)key, IsDown: true));
            _window.ProcessInput(_renderer, new(InputEventKind.Key, (int)key, IsDown: false));
        }

        public void PressJump() => Key(KeyCode.Space);

        /// <summary>Holds a place until the condition is true. A null axis stays with the platform.</summary>
        public void Until(Func<bool> done, float? x, float? z)
        {
            for (int i = 0; !done(); i++)
            {
                Assert.True(i < 1200, "Waited too long. " + Describe());
                Step(1, Toward(x ?? Feet.X, z ?? Feet.Z));
            }
        }

        public void WalkTo(float x, float z) => Until(() => Near(x, z), x, z);

        public void JumpTo(float x, float z, bool twice = false, bool check = true)
        {
            int falls = Game.Falls;
            PressJump();
            Step(1, Toward(x, z));
            for (int i = 0; !Game.Body.State.IsGrounded && Game.Falls == falls; i++)
            {
                Assert.True(i < 300, Describe());
                if (twice && Game.Body.State.Velocity.Y < .5f)
                {
                    PressJump();
                    twice = false;
                }
                Step(1, Toward(x, z));
            }
            if (check) Assert.True(Game.Falls == falls, Describe());
        }

        public void BoardTheFerry()
        {
            WalkTo(0, -3.5f);
            Until(() => Game.Platforms[0].Position.Z > -6.8f, 0, -3.5f);
            JumpTo(0, -6.6f);
            Assert.Equal(Game.Platforms[0].Body, Game.Body.SupportBody);
        }

        public void RideTheFerry()
        {
            BoardTheFerry();
            Until(() => Game.Platforms[0].Position.Z < -13.4f, null, null);
            WalkTo(0, -14.6f);
            JumpTo(0, -18.4f);
            WalkTo(1.6f, -18.4f);
        }

        public void JumpToTheHighIsland(bool check = true)
        {
            WalkTo(0, -22.6f);
            JumpTo(0, -28.5f, twice: true, check);
        }

        public void RideTheLift()
        {
            Until(() => Game.Platforms[1].Position.Y < 2.2f, 0, -30.2f);
            WalkTo(0, -32.6f);
            Until(() => Game.Platforms[1].Position.Y > 6.9f, 0, -32.6f);
            JumpTo(0, -36.4f);
            WalkTo(-1.4f, -36.4f);
        }

        public string Describe() => $"t={Seconds:F2} {Game.Body.State} checkpoint={Game.Checkpoint} falls={Game.Falls} " +
            string.Join(" ", Game.Platforms.Select(static p => p.Position));

        public ValueTask DisposeAsync() => _window.DisposeAsync();

        private bool Near(float x, float z) => Vector2.Distance(new(Feet.X, Feet.Z), new(x, z)) < .12f;

        private Vector3 Toward(float x, float z)
        {
            var way = new Vector3(x - Feet.X, 0, z - Feet.Z);
            return Near(x, z) ? Vector3.Zero : way.LengthSquared() > .25f ? Vector3.Normalize(way) : way;
        }
    }
}
