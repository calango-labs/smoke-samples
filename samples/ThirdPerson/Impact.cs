using Smoke.Camera;
using Smoke.Graphics.Abstractions;
using Smoke.Hosting;
using System.Numerics;

namespace ThirdPerson;

internal sealed class Impact
{
    internal readonly ParticleSystem Dust = new(32);
    internal CameraTrauma Shake = new();
    internal int Pulses { get; private set; }
    internal Vector3 Origin { get; private set; }

    internal void Emit(GameEventBus events, Vector3 point, Vector3 normal, float intensity, bool impulse)
    {
        Origin = point;
        Dust.EmitBurst(point, ParticleEmitterConfig.DustImpact with
        {
            BaseDirection = normal, SpawnRadius = 0, MinLifetimeSeconds = .4f, MaxLifetimeSeconds = .4f
        }, 12);
        if (impulse)
            events.Publish(new CameraImpulseEvent(.3f, intensity));
    }

    internal void Consume(GameEventBus events)
    {
        foreach (var pulse in events.Read<CameraImpulseEvent>())
        {
            Pulses++;
            Shake.AddTrauma(pulse.Intensity);
            if (pulse.DurationSeconds > 0) Shake.DecayRate = Shake.Trauma / pulse.DurationSeconds;
        }
    }

    internal void Reset()
    {
        Dust.Clear();
        Shake.Reset();
        Pulses = 0;
        Origin = default;
    }
}
