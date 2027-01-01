using Smoke.Extensions;

namespace Kart;

/// <summary>Boost earned by releasing a drift held for at least <paramref name="ChargeSeconds"/>.</summary>
internal readonly record struct VehicleDriftTier(float ChargeSeconds, float BoostSeconds);

/// <summary>Tuning for <see cref="VehicleDrift"/>. The initial values suit a light kart around 20 m/s.</summary>
internal sealed record VehicleDriftSettings
{
    public static VehicleDriftSettings Default { get; } = new();

    /// <summary>Forward speed needed to start a drift.</summary>
    public float MinStartSpeedMetersPerSecond { get; init; } = 10f;

    /// <summary>A drift whose forward speed falls below this ends without a boost.</summary>
    public float MinSpeedMetersPerSecond { get; init; } = 7f;

    /// <summary>Steer input needed to start a drift, in (0, 1].</summary>
    public float MinStartSteer { get; init; } = 0.3f;

    /// <summary>Angle between the nose and the direction of travel, in (0, π/3].</summary>
    public float SlipAngleRadians { get; init; } = 0.45f;

    /// <summary>How fast the slip angle builds up in a drift and disappears after it, per second.</summary>
    public float SlipResponse { get; init; } = 7f;

    /// <summary>
    /// Turn rate of the direction of travel, in rad/s, when steering fully out of the turn. A boosted
    /// vehicle is also stabilized around this rate at full steer.
    /// </summary>
    public float WideTurnRate { get; init; } = 0.45f;

    /// <summary>Turn rate of the direction of travel, in rad/s, when steering fully into the turn.</summary>
    public float TightTurnRate { get; init; } = 1.3f;

    /// <summary>Top speed under power while drifting, as a share of the vehicle's maximum forward speed.</summary>
    public float DriftTopSpeedFactor { get; init; } = 0.95f;

    /// <summary>A drift with fewer than two wheels on the ground for longer than this ends without a boost.</summary>
    public float MaxAirborneSeconds { get; init; } = 0.4f;

    /// <summary>Boost tiers in ascending order. Empty disables drift boosts.</summary>
    public IReadOnlyList<VehicleDriftTier> Tiers { get; init; } = [new(0.9f, 0.6f), new(1.8f, 1.1f), new(3f, 1.8f)];

    /// <summary>Forward acceleration a boost adds, in m/s².</summary>
    public float BoostAcceleration { get; init; } = 14f;

    /// <summary>Top speed while boosting, as a multiple of the vehicle's maximum forward speed.</summary>
    public float BoostTopSpeedFactor { get; init; } = 1.3f;

    /// <summary>Share of the excess speed lost per second after a boost.</summary>
    public float BoostSettleRate { get; init; } = 1.5f;

    /// <exception cref="ArgumentOutOfRangeException">A parameter is invalid.</exception>
    /// <exception cref="ArgumentException">The tiers are not in ascending order.</exception>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(MinSpeedMetersPerSecond);
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(MinStartSpeedMetersPerSecond);
        ArgumentOutOfRangeException.ThrowIfLessThan(MinStartSpeedMetersPerSecond, MinSpeedMetersPerSecond);
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(MinStartSteer);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MinStartSteer, 1f);
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(SlipAngleRadians);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(SlipAngleRadians, MathF.PI / 3f);
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(SlipResponse);
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(WideTurnRate);
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(TightTurnRate);
        ArgumentOutOfRangeException.ThrowIfLessThan(TightTurnRate, WideTurnRate);
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(DriftTopSpeedFactor);
        ArgumentOutOfRangeException.ThrowIfNotFiniteNonNegative(MaxAirborneSeconds);
        ArgumentOutOfRangeException.ThrowIfNotFiniteNonNegative(BoostAcceleration);
        ArgumentOutOfRangeException.ThrowIfNotFinitePositive(BoostTopSpeedFactor);
        ArgumentOutOfRangeException.ThrowIfLessThan(BoostTopSpeedFactor, 1f);
        ArgumentOutOfRangeException.ThrowIfNotFiniteNonNegative(BoostSettleRate);
        ArgumentNullException.ThrowIfNull(Tiers);
        var previous = default(VehicleDriftTier);
        foreach (var tier in Tiers)
        {
            ArgumentOutOfRangeException.ThrowIfNotFinitePositive(tier.ChargeSeconds);
            ArgumentOutOfRangeException.ThrowIfNotFinitePositive(tier.BoostSeconds);
            if (tier.ChargeSeconds <= previous.ChargeSeconds || tier.BoostSeconds < previous.BoostSeconds)
                throw new ArgumentException("Tiers must have increasing charge times and non-decreasing boosts.", nameof(Tiers));
            previous = tier;
        }
    }
}
