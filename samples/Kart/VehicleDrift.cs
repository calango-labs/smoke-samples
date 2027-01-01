using Smoke.Extensions;
using Smoke.Physics;
using Smoke.Vehicles;
using System.Numerics;

namespace Kart;

/// <summary>
/// Arcade drifting with a charged boost for a four-wheel <see cref="VehicleController"/> on the default tire model.
/// Call <see cref="Step"/> in place of <see cref="VehicleController.ApplyForces"/>, before <see cref="PhysicsWorld.Step"/>.
/// Until the first drift or boost, and once their effects fade, the vehicle handles as it does without this class.
/// </summary>
internal sealed class VehicleDrift
{
    private const int MinGroundedWheels = 2;

    private readonly VehicleController _vehicle;
    private readonly PhysicsWorld _world;
    private readonly VehicleDriftSettings _settings;
    private readonly VehicleDriftTier[] _tiers;
    private float _airborneSeconds;
    private bool _wasHeld;
    private bool _armed;
    private bool _settling;
    private float _recoverySeconds;

    /// <exception cref="ArgumentException">The vehicle is not a four-wheeler on the default tire model, or the tiers are out of order.</exception>
    public VehicleDrift(VehicleController vehicle, PhysicsWorld world, VehicleDriftSettings settings)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(settings);
        if (vehicle.Settings.WheelLayout != VehicleWheelLayout.FourWheel)
            throw new ArgumentException("Drifting requires the four-wheel layout.", nameof(vehicle));
        if (vehicle.WheelDynamics is not null)
            throw new ArgumentException("Drifting requires the default tire model.", nameof(vehicle));
        settings.Validate();
        _vehicle = vehicle;
        _world = world;
        _settings = settings;
        _tiers = [.. settings.Tiers];
    }

    public bool IsDrifting => Direction != 0;

    /// <summary>Side the current drift turns to: -1 left, 1 right, 0 when not drifting.</summary>
    public int Direction { get; private set; }

    /// <summary>Time the current drift has spent on the ground.</summary>
    public float ChargeSeconds { get; private set; }

    /// <summary>Number of boost tiers the current drift has reached.</summary>
    public int Tier
    {
        get
        {
            var tier = 0;
            while (tier < _tiers.Length && ChargeSeconds >= _tiers[tier].ChargeSeconds)
                tier++;
            return tier;
        }
    }

    public float BoostSecondsRemaining { get; private set; }

    public bool IsBoosting => BoostSecondsRemaining > 0f;

    /// <summary>Boosts for <paramref name="seconds"/>, or for the time already remaining if that is longer.</summary>
    public void Boost(float seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNotFiniteNonNegative(seconds);
        BoostSecondsRemaining = MathF.Max(BoostSecondsRemaining, seconds);
    }

    /// <summary>Drops the drift, its charge and any boost. A button still held must be pressed again to drift.</summary>
    public void Reset()
    {
        EndDrift();
        _armed = false;
        _settling = false;
        _recoverySeconds = 0f;
        BoostSecondsRemaining = 0f;
    }

    /// <summary>
    /// Applies the vehicle's forces for one fixed step. Each press of <paramref name="driftHeld"/> allows one drift,
    /// which starts once the vehicle is fast enough, steering and on the ground. Releasing it grants the boost of
    /// <see cref="Tier"/>. A drift that ends for any other reason grants none.
    /// </summary>
    /// <exception cref="InvalidOperationException">Wheel dynamics were enabled on the vehicle.</exception>
    public VehicleState Step(in VehicleInput input, bool driftHeld, float deltaSeconds,
        float surfaceGripMultiplier = 1f, float enginePowerMultiplier = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(deltaSeconds);
        if (_vehicle.WheelDynamics is not null)
            throw new InvalidOperationException("Drifting requires the default tire model.");

        if (_vehicle.IsFrozen)
        {
            EndDrift();
            _recoverySeconds = 0f;
            return _vehicle.ApplyForces(input, deltaSeconds, surfaceGripMultiplier, enginePowerMultiplier);
        }

        var steer = float.IsFinite(input.Steer) ? Math.Clamp(input.Steer, -1f, 1f) : 0f;
        UpdateDrift(steer, driftHeld, deltaSeconds);

        VehicleState state;
        if (IsDrifting)
        {
            // Without grip the tires only carry the chassis, and SteerDrift moves it along the ground.
            Span<VehicleWheelCondition> conditions = stackalloc VehicleWheelCondition[VehicleController.WheelCount];
            conditions.Fill(VehicleWheelCondition.Healthy with { GripScale = 0f });
            state = _vehicle.ApplyForces(input, deltaSeconds, surfaceGripMultiplier, enginePowerMultiplier, conditions);
        }
        else
        {
            state = _vehicle.ApplyForces(input, deltaSeconds, surfaceGripMultiplier, enginePowerMultiplier);
        }

        if (state.GroundedWheelCount >= MinGroundedWheels)
        {
            var normal = GroundNormal(state);
            if (IsDrifting)
                SteerDrift(input, steer, normal, deltaSeconds, surfaceGripMultiplier, enginePowerMultiplier);
            else if (_recoverySeconds > 0f || IsBoosting || _settling)
                Stabilize(steer, normal, deltaSeconds);
            ApplyBoost(normal, deltaSeconds);
        }

        if (IsBoosting)
        {
            BoostSecondsRemaining = MathF.Max(0f, BoostSecondsRemaining - deltaSeconds);
            _settling = true;
        }
        return state;
    }

    private void UpdateDrift(float steer, bool driftHeld, float deltaSeconds)
    {
        _armed = driftHeld && (_armed || !_wasHeld);
        _wasHeld = driftHeld;

        var body = _world.GetBodyState(_vehicle.ChassisBodyId);
        var forwardSpeed = Vector3.Dot(body.LinearVelocity, Vector3.Transform(-Vector3.UnitZ, body.Orientation));
        var grounded = _vehicle.State.GroundedWheelCount >= MinGroundedWheels;

        if (IsDrifting)
        {
            _airborneSeconds = grounded ? 0f : _airborneSeconds + deltaSeconds;
            if (forwardSpeed < _settings.MinSpeedMetersPerSecond || _airborneSeconds > _settings.MaxAirborneSeconds)
            {
                EndDrift();
            }
            else if (!driftHeld)
            {
                if (Tier is > 0 and var tier)
                    Boost(_tiers[tier - 1].BoostSeconds);
                EndDrift();
            }
            else if (grounded)
            {
                ChargeSeconds += deltaSeconds;
            }
        }
        else if (_armed && grounded && forwardSpeed >= _settings.MinStartSpeedMetersPerSecond &&
            MathF.Abs(steer) >= _settings.MinStartSteer)
        {
            _armed = false;
            _recoverySeconds = 0f;
            Direction = MathF.Sign(steer);
        }
    }

    private void EndDrift()
    {
        Direction = 0;
        ChargeSeconds = 0f;
        _airborneSeconds = 0f;
        // Three time constants remove 95% of the slide.
        _recoverySeconds = 3f / _settings.SlipResponse;
    }

    /// <summary>Turns the direction of travel, holds the nose at the slip angle and drives or brakes along the travel.</summary>
    private void SteerDrift(in VehicleInput input, float steer, Vector3 normal, float deltaSeconds, float surfaceGrip, float enginePower)
    {
        var grip = float.IsFinite(surfaceGrip) ? Math.Clamp(surfaceGrip, 0.1f, 2f) : 1f;
        var body = _world.GetBodyState(_vehicle.ChassisBodyId);
        var velocity = OntoGround(body.LinearVelocity, normal);
        var speed = velocity.Length();
        if (speed < 1e-3f)
            return;
        var travel = velocity / speed;

        var turnRate = grip * float.Lerp(_settings.WideTurnRate, _settings.TightTurnRate, 0.5f + 0.5f * steer * Direction);
        // Positive yaw turns left, positive steer turns right.
        var newTravel = Vector3.Transform(travel, Quaternion.CreateFromAxisAngle(normal, -Direction * turnRate * deltaSeconds));
        var newSpeed = MathF.Max(0f, speed + DriftAcceleration(input, speed, grip, enginePower, deltaSeconds) * deltaSeconds);
        // The tires would have resisted gravity's pull across the slope.
        var gravity = OntoGround(_world.Gravity, normal);
        var crossGravity = gravity - travel * Vector3.Dot(gravity, travel);
        var linear = body.LinearVelocity - velocity + newTravel * newSpeed - crossGravity * deltaSeconds;

        var forward = OntoGround(Vector3.Transform(-Vector3.UnitZ, body.Orientation), normal);
        var slip = -Direction * SignedAngle(travel, forward, normal);
        var yawRate = -Direction * (turnRate + (_settings.SlipAngleRadians - slip) * _settings.SlipResponse);
        var yawBlend = 1f - MathF.Exp(-3f * _settings.SlipResponse * deltaSeconds);
        var angular = body.AngularVelocity + normal * ((yawRate - Vector3.Dot(body.AngularVelocity, normal)) * yawBlend);

        _world.SetBodyVelocity(_vehicle.ChassisBodyId, linear, angular);
    }

    /// <summary>
    /// Turns a slide into forward motion and brings the spin to the steered rate, after a drift and above
    /// the normal top speed. The tires alone are saturated there and would keep sliding and turning for seconds.
    /// </summary>
    private void Stabilize(float steer, Vector3 normal, float deltaSeconds)
    {
        _recoverySeconds = MathF.Max(0f, _recoverySeconds - deltaSeconds);
        var body = _world.GetBodyState(_vehicle.ChassisBodyId);
        var velocity = OntoGround(body.LinearVelocity, normal);
        var forward = OntoGround(Vector3.Transform(-Vector3.UnitZ, body.Orientation), normal);
        if (Vector3.Dot(velocity, forward) < _settings.MinSpeedMetersPerSecond)
        {
            _recoverySeconds = 0f;
            return;
        }
        var blend = 1f - MathF.Exp(-_settings.SlipResponse * deltaSeconds);
        var turn = SignedAngle(velocity, forward, normal) * blend;
        var aligned = Vector3.Transform(velocity, Quaternion.CreateFromAxisAngle(normal, turn));
        var yawChange = (-steer * _settings.WideTurnRate - Vector3.Dot(body.AngularVelocity, normal)) * blend;
        _world.SetBodyVelocity(_vehicle.ChassisBodyId, body.LinearVelocity - velocity + aligned,
            body.AngularVelocity + normal * yawChange);
    }

    private float DriftAcceleration(in VehicleInput input, float speed, float grip, float enginePower, float deltaSeconds)
    {
        var vehicle = _vehicle.Settings;
        var throttle = float.IsFinite(input.Throttle) ? Math.Clamp(input.Throttle, -1f, 1f) : 0f;
        var brake = float.IsFinite(input.Brake) ? Math.Clamp(input.Brake, 0f, 1f) : 0f;
        brake = input.Handbrake ? 1f : MathF.Max(brake, -throttle);
        if (brake > 0.01f)
            return -brake * grip * vehicle.MaxBrakeForceNewtons / vehicle.ChassisMassKg;

        var power = float.IsFinite(enginePower) ? Math.Clamp(enginePower, 0f, 2f) : 0f;
        if (throttle <= 0.01f || power <= 0.001f)
            return -speed * MathF.Min(vehicle.RollingResistance, 0.85f / deltaSeconds);

        // Above the drift top speed this turns negative and brings the vehicle back to it.
        var speedRatio = speed / (vehicle.MaxForwardSpeedMetersPerSecond * _settings.DriftTopSpeedFactor);
        var fade = MathF.Max(-1f, 1f - speedRatio * speedRatio);
        if (IsBoosting)
            fade = MathF.Max(0f, fade);
        return throttle * power * grip * fade * vehicle.MaxDriveForceNewtons / vehicle.ChassisMassKg;
    }

    private void ApplyBoost(Vector3 normal, float deltaSeconds)
    {
        if (!IsBoosting && !_settling)
            return;

        var body = _world.GetBodyState(_vehicle.ChassisBodyId);
        var heading = OntoGround(IsDrifting ? body.LinearVelocity : Vector3.Transform(-Vector3.UnitZ, body.Orientation), normal);
        if (heading.LengthSquared() < 1e-6f)
            return;
        heading = Vector3.Normalize(heading);
        var speed = Vector3.Dot(body.LinearVelocity, heading);
        var topSpeed = _vehicle.Settings.MaxForwardSpeedMetersPerSecond;

        float change;
        if (IsBoosting)
        {
            var room = MathF.Max(0f, topSpeed * _settings.BoostTopSpeedFactor - speed);
            change = MathF.Min(room, _settings.BoostAcceleration * MathF.Min(deltaSeconds, BoostSecondsRemaining));
        }
        else
        {
            // The default tires do not slow a vehicle above its top speed while the throttle is held.
            var excess = speed - topSpeed;
            _settling = excess > 0.05f;
            change = _settling ? -excess * (1f - MathF.Exp(-_settings.BoostSettleRate * deltaSeconds)) : 0f;
        }
        if (change != 0f)
            _world.ApplyLinearImpulse(_vehicle.ChassisBodyId, heading * (change * _vehicle.Settings.ChassisMassKg));
    }

    private static Vector3 GroundNormal(in VehicleState state)
    {
        var sum = Vector3.Zero;
        var wheels = state.Wheels;
        for (var i = 0; i < VehicleController.WheelCount; i++)
        {
            if (wheels[i].IsGrounded)
                sum += wheels[i].ContactNormal;
        }
        return sum.LengthSquared() > 1e-6f ? Vector3.Normalize(sum) : state.Up;
    }

    /// <summary>Angle from <paramref name="from"/> to <paramref name="to"/> about <paramref name="axis"/>; positive turns left.</summary>
    private static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis) =>
        MathF.Atan2(Vector3.Dot(Vector3.Cross(from, to), axis), Vector3.Dot(from, to));

    private static Vector3 OntoGround(Vector3 vector, Vector3 normal) => vector - normal * Vector3.Dot(vector, normal);
}
