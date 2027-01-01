using Kart;
using Smoke.Physics;
using Smoke.Vehicles;
using System.Numerics;
using Xunit;

namespace Smoke.Samples.Tests;

public sealed class VehicleDriftTests(ITestOutputHelper output)
{
    private static VehicleSettings KartLike => VehicleSettings.DefaultUtility with
    {
        ChassisSize = new Vector3(1.2f, 0.4f, 1.9f),
        ChassisMassKg = 220f,
        WheelRadius = 0.2f,
        SuspensionRestLength = 0.22f,
        SuspensionStiffness = 14_000f,
        SuspensionDamping = 1_100f,
        MaxCompressionForce = 8_000f,
        MaxDriveForceNewtons = 2_600f,
        MaxBrakeForceNewtons = 3_500f,
        MaxForwardSpeedMetersPerSecond = 20f,
        WheelbaseHalfLength = 0.65f,
        TrackHalfWidth = 0.55f,
        WheelAttachHeightOffset = 0f
    };

    private sealed class Rig : IDisposable
    {
        public readonly PhysicsWorld World = new(new Vector3(0f, -9.81f, 0f), workerThreadCount: 1);
        public readonly VehicleController Car;
        public readonly VehicleDrift Drift;
        private readonly float _step;

        public Rig(float step = 1f / 60f, float slopeRadians = 0f, float runUpSeconds = 5f)
        {
            _step = step;
            var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, slopeRadians);
            var up = Vector3.Transform(Vector3.UnitY, tilt);
            World.AddStaticBox(new Vector3(4000f, 1f, 4000f), -0.5f * up, tilt);
            Car = new VehicleController(World, up * 0.5f, tilt, KartLike);
            Drift = new VehicleDrift(Car, World, VehicleDriftSettings.Default);
            Run(runUpSeconds, 0f, false);
        }

        public float Speed => new Vector2(Car.State.LinearVelocity.X, Car.State.LinearVelocity.Z).Length();

        /// <summary>Compass heading of the travel in radians; it grows when turning right.</summary>
        public float Course => MathF.Atan2(Car.State.LinearVelocity.X, -Car.State.LinearVelocity.Z);

        /// <summary>Angle from the travel to the nose; positive when the nose points further right.</summary>
        public float Slip => MathF.IEEERemainder(MathF.Atan2(Car.State.Forward.X, -Car.State.Forward.Z) - Course, MathF.Tau);

        public void Tick(in VehicleInput input, bool held, float grip = 1f)
        {
            Drift.Step(input, held, _step, grip);
            World.Step(_step);
            Car.RefreshState();
        }

        public void Run(float seconds, float steer, bool held, float throttle = 1f, float brake = 0f, float grip = 1f)
        {
            var steps = (int)MathF.Round(seconds / _step);
            for (var i = 0; i < steps; i++)
                Tick(new VehicleInput(throttle, steer, brake), held, grip);
        }

        /// <summary>Signed turn rate of the travel over the next second.</summary>
        public float TurnRate(float steer, bool held, float grip = 1f)
        {
            var before = Course;
            Run(1f, steer, held, grip: grip);
            return MathF.IEEERemainder(Course - before, MathF.Tau);
        }

        public void Dispose()
        {
            Car.Dispose();
            World.Dispose();
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void DriftingTurnsTighterThanGripDrivingWithAVisibleSlipAngle(float side)
    {
        using var gripping = new Rig();
        using var drifting = new Rig();
        gripping.Run(1f, side, false);
        drifting.Run(1f, side, true);
        var gripRate = side * gripping.TurnRate(side, false);
        var driftRate = side * drifting.TurnRate(side, true);
        var gripRadius = gripping.Speed / gripRate;
        var driftRadius = drifting.Speed / driftRate;
        output.WriteLine($"grip: radius {gripRadius:F1} m at {gripping.Speed:F1} m/s, slip {gripping.Slip:F2}; " +
            $"drift: radius {driftRadius:F1} m at {drifting.Speed:F1} m/s, slip {drifting.Slip:F2}");

        Assert.Equal((int)side, drifting.Drift.Direction);
        Assert.InRange(driftRadius, 5f, gripRadius * 0.8f);
        Assert.InRange(side * drifting.Slip, 0.35f, 0.55f);
        Assert.InRange(drifting.Speed, 17f, 20.5f);
    }

    [Fact]
    public void LeftAndRightDriftsMirror()
    {
        using var left = new Rig();
        using var right = new Rig();
        left.Run(2f, -0.6f, true);
        right.Run(2f, 0.6f, true);
        left.Run(1f, 0f, false);
        right.Run(1f, 0f, false);

        Assert.Equal(-left.Car.State.Position.X, right.Car.State.Position.X, 0.2f);
        Assert.Equal(left.Car.State.Position.Z, right.Car.State.Position.Z, 0.2f);
        Assert.Equal(left.Speed, right.Speed, 0.1f);
    }

    [Fact]
    public void LongerDriftsEarnLongerAndFasterBoosts()
    {
        using var plain = new Rig();
        plain.Run(1f, 1f, false);
        plain.Run(0.6f, 0f, false);
        var tiers = VehicleDriftSettings.Default.Tiers;
        var previousPeak = plain.Speed;
        output.WriteLine($"no drift: {plain.Speed:F2} m/s after the corner");
        for (var tier = 1; tier <= tiers.Count; tier++)
        {
            using var rig = new Rig();
            rig.Run(tiers[tier - 1].ChargeSeconds + 0.1f, 1f, true);
            Assert.Equal(tier, rig.Drift.Tier);
            var released = rig.Speed;
            rig.Run(1f / 60f, 0f, false);
            Assert.False(rig.Drift.IsDrifting);
            Assert.Equal(tiers[tier - 1].BoostSeconds, rig.Drift.BoostSecondsRemaining, 0.02f);

            var peak = 0f;
            var boosted = 0f;
            while (rig.Drift.IsBoosting)
            {
                rig.Run(1f / 60f, 0f, false);
                peak = MathF.Max(peak, rig.Speed);
                boosted += 1f / 60f;
            }
            rig.Run(4f, 0f, false);
            output.WriteLine($"tier {tier}: release {released:F2}, peak {peak:F2}, boost {boosted:F2} s, 4 s later {rig.Speed:F2} m/s");
            Assert.True(peak > plain.Speed + 2f);
            Assert.True(peak >= previousPeak - 0.05f);
            Assert.InRange(peak, 20f, 26.1f);
            Assert.InRange(rig.Speed, 19f, 20.3f);
            previousPeak = peak;
        }
    }

    [Fact]
    public void SteeringBrieflyDuringABoostDoesNotSpinTheVehicle()
    {
        using var rig = new Rig();
        rig.Drift.Boost(1.5f);
        rig.Run(0.7f, 0f, false);
        rig.Run(0.4f, 1f, false);
        Assert.InRange(rig.TurnRate(0f, false), 0f, 0.3f);
        Assert.InRange(MathF.Abs(rig.Slip), 0f, 0.05f);
    }

    [Fact]
    public void AShortDriftGivesNoBoost()
    {
        using var rig = new Rig();
        rig.Run(0.5f, 1f, true);
        Assert.True(rig.Drift.IsDrifting);
        rig.Run(0.1f, 1f, false);
        Assert.False(rig.Drift.IsDrifting);
        Assert.False(rig.Drift.IsBoosting);
        rig.Run(1f, 0f, false);
        Assert.InRange(rig.Speed, 15f, 20.1f);
        Assert.InRange(MathF.Abs(rig.Slip), 0f, 0.05f);
    }

    [Fact]
    public void SteeringOutWidensTheDriftWithoutFlippingIt()
    {
        using var rig = new Rig();
        rig.Run(1f, 1f, true);
        var tight = rig.TurnRate(1f, true);
        rig.Run(0.5f, -1f, true);
        var wide = rig.TurnRate(-1f, true);

        Assert.Equal(1, rig.Drift.Direction);
        Assert.InRange(wide, 0.3f, tight * 0.5f);
        Assert.InRange(rig.Slip, 0.35f, 0.55f);
    }

    [Fact]
    public void AHeadOnImpactEndsTheDriftWithoutABoost()
    {
        using var rig = new Rig();
        rig.Run(1.5f, 0.5f, true);
        Assert.True(rig.Drift.Tier > 0);
        var ahead = Vector3.Normalize(rig.Car.State.LinearVelocity with { Y = 0f });
        rig.World.AddStaticBox(new Vector3(30f, 6f, 1f), rig.Car.State.Position + ahead * 4f,
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, -rig.Course));
        rig.Run(0.7f, 0.5f, true);
        Assert.False(rig.Drift.IsDrifting);
        rig.Run(0.1f, 0.5f, false);
        Assert.False(rig.Drift.IsBoosting);
    }

    [Fact]
    public void LowSpeedEndsTheDriftAndOnePressAllowsOneDrift()
    {
        using var rig = new Rig();
        rig.Run(1.2f, 1f, true);
        rig.Run(1.5f, 1f, true, throttle: 0f, brake: 1f);
        Assert.False(rig.Drift.IsDrifting);
        Assert.False(rig.Drift.IsBoosting);
        rig.Run(4f, 0.5f, true);
        Assert.False(rig.Drift.IsDrifting);
        rig.Run(0.1f, 0.5f, false);
        rig.Run(0.1f, 0.5f, true);
        Assert.True(rig.Drift.IsDrifting);
    }

    [Fact]
    public void ADriftNeedsSpeedAndSteering()
    {
        using var slow = new Rig(runUpSeconds: 0.5f);
        slow.Run(0.1f, 1f, true);
        Assert.False(slow.Drift.IsDrifting);

        using var straight = new Rig();
        straight.Run(0.5f, 0f, true);
        Assert.False(straight.Drift.IsDrifting);
        straight.Run(0.1f, -1f, true);
        Assert.Equal(-1, straight.Drift.Direction);
    }

    [Fact]
    public void AirTimeEndsTheDriftOnlyWhenItLasts()
    {
        using var rig = new Rig();
        rig.Run(1.2f, 1f, true);
        rig.World.ApplyLinearImpulse(rig.Car.ChassisBodyId, Vector3.UnitY * (KartLike.ChassisMassKg * 2f));
        rig.Run(1f, 1f, true);
        Assert.True(rig.Drift.IsDrifting);
        rig.World.ApplyLinearImpulse(rig.Car.ChassisBodyId, Vector3.UnitY * (KartLike.ChassisMassKg * 9f));
        rig.Run(1f, 1f, true);
        Assert.False(rig.Drift.IsDrifting);
        Assert.False(rig.Drift.IsBoosting);
        rig.Run(2f, 0f, false);
        Assert.InRange(MathF.Abs(rig.Slip), 0f, 0.05f);
    }

    [Fact]
    public void ABoostPadRaisesTheTopSpeedAndResetClearsEverything()
    {
        using var rig = new Rig();
        rig.Drift.Boost(1f);
        rig.Drift.Boost(0.2f);
        Assert.Equal(1f, rig.Drift.BoostSecondsRemaining);
        rig.Run(0.9f, 0f, false);
        Assert.InRange(rig.Speed, 25f, 26.1f);
        rig.Run(0.5f, 1f, true);
        rig.Drift.Boost(1f);
        rig.Drift.Reset();
        Assert.False(rig.Drift.IsDrifting);
        Assert.False(rig.Drift.IsBoosting);
        Assert.Equal(0f, rig.Drift.ChargeSeconds);
        rig.Run(0.2f, 1f, true);
        Assert.False(rig.Drift.IsDrifting);
    }

    [Fact]
    public void LowGripWidensTheDriftAndACrossSlopeDoesNotDragItDownhill()
    {
        using var normal = new Rig();
        using var slippery = new Rig();
        normal.Run(1f, 0.5f, true);
        slippery.Run(1f, 0.5f, true, grip: 0.5f);
        Assert.InRange(slippery.TurnRate(0.5f, true, 0.5f), 0.1f, normal.TurnRate(0.5f, true) * 0.7f);

        using var slope = new Rig(slopeRadians: 0.12f);
        slope.Run(1f, 0.5f, true);
        Assert.True(slope.Drift.IsDrifting);
        Assert.InRange(slope.TurnRate(0.5f, true), 0.8f, 1.35f);
    }

    [Fact]
    public void SixtyAndOneHundredTwentyHertzAgree()
    {
        using var slow = new Rig();
        using var fast = new Rig(1f / 120f);
        foreach (var rig in new[] { slow, fast })
        {
            rig.Run(2f, 0.8f, true);
            rig.Run(1f, 0f, false);
        }
        var distance = Vector3.Distance(slow.Car.State.Position, fast.Car.State.Position);
        output.WriteLine($"60 Hz and 120 Hz end {distance:F2} m apart at {slow.Speed:F2} and {fast.Speed:F2} m/s");
        Assert.InRange(distance, 0f, 2.5f);
        Assert.Equal(slow.Speed, fast.Speed, 0.3f);
        Assert.InRange(MathF.Abs(MathF.IEEERemainder(slow.Course - fast.Course, MathF.Tau)), 0f, 0.06f);
    }

    [Fact]
    public void AnUnusedDriftLeavesTheVehicleUntouched()
    {
        using var rig = new Rig(runUpSeconds: 0f);
        using var world = new PhysicsWorld(new Vector3(0f, -9.81f, 0f), workerThreadCount: 1);
        world.AddStaticBox(new Vector3(4000f, 1f, 4000f), new Vector3(0f, -0.5f, 0f));
        using var plain = new VehicleController(world, new Vector3(0f, 0.5f, 0f), Quaternion.Identity, KartLike);
        for (var i = 0; i < 400; i++)
        {
            var input = i < 200 ? new VehicleInput(1f, 0f) : i < 300 ? new VehicleInput(0.7f, 0.8f) : new VehicleInput(0f, -0.5f, 0.6f);
            rig.Tick(input, held: false);
            plain.ApplyForces(input, 1f / 60f);
            world.Step(1f / 60f);
            plain.RefreshState();
        }
        Assert.Equal(plain.State.Position, rig.Car.State.Position);
        Assert.Equal(plain.State.LinearVelocity, rig.Car.State.LinearVelocity);
        Assert.Equal(plain.State.Orientation, rig.Car.State.Orientation);
    }

    [Fact]
    public void SteppingDoesNotAllocate()
    {
        using var rig = new Rig();
        long Cycle()
        {
            var allocated = 0L;
            for (var i = 0; i < 180; i++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                rig.Drift.Step(new VehicleInput(1f, 0.5f), i < 90, 1f / 60f);
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                rig.World.Step(1f / 60f);
                rig.Car.RefreshState();
            }
            return allocated;
        }
        Cycle();
        Assert.Equal(0L, Cycle());
    }

    [Fact]
    public void RejectsUnsupportedVehiclesAndInvalidSettings()
    {
        using var rig = new Rig(runUpSeconds: 0f);
        using var bike = new VehicleController(rig.World, new Vector3(20f, 1f, 0f), Quaternion.Identity, VehicleSettings.DefaultMotorbike);
        Assert.Throws<ArgumentException>(() => new VehicleDrift(bike, rig.World, VehicleDriftSettings.Default));
        rig.Car.EnableWheelDynamics(VehicleDynamicsSettings.Default);
        Assert.Throws<ArgumentException>(() => new VehicleDrift(rig.Car, rig.World, VehicleDriftSettings.Default));
        Assert.Throws<InvalidOperationException>(() => rig.Drift.Step(default, false, 1f / 60f));

        var defaults = VehicleDriftSettings.Default;
        VehicleDriftSettings[] invalid =
        [
            defaults with { SlipAngleRadians = float.NaN },
            defaults with { WideTurnRate = 0f },
            defaults with { TightTurnRate = 0.1f },
            defaults with { BoostTopSpeedFactor = 0.9f },
            defaults with { Tiers = [new(2f, 1f), new(1f, 2f)] },
            defaults with { Tiers = [new(1f, 0f)] }
        ];
        foreach (var settings in invalid)
            Assert.ThrowsAny<ArgumentException>(settings.Validate);
    }
}
