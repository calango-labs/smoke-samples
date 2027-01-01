using Smoke.Navigation;
using System.Numerics;

namespace Kart;

/// <summary>Counts laps and times them. Checkpoints only count in order, because progress follows the course.</summary>
/// <param name="course">The closed centreline, with the start line at distance zero.</param>
/// <param name="checkpoints">Increasing distances. The first is the start line, at zero.</param>
internal sealed class LapRules(CoursePath course, float[] checkpoints, int laps)
{
    private CourseProgress _progress;
    private double _start;
    private int _passed;

    public int Laps => laps;

    /// <summary>The current lap from 1, or 0 before the start line.</summary>
    public int Lap => Finished ? laps : (_passed + checkpoints.Length - 1) / checkpoints.Length;
    public float Seconds { get; private set; }
    public float LastSeconds { get; private set; }

    /// <summary>The best lap since the game started, or zero.</summary>
    public float BestSeconds { get; private set; }
    public bool Finished { get; private set; }
    public float Distance => _progress.Distance;
    public CourseProjection Projection => _progress.Projection;

    /// <summary>Where a lost kart returns: the last checkpoint, or the grid.</summary>
    public CourseSample ReturnPoint => course.Sample(course.WrapDistance((float)ReturnDistance));

    private double ReturnDistance => _passed == 0 ? _start : TargetOf(_passed - 1);

    public void Restart(Vector3 position)
    {
        _progress = CourseProgress.Start(course, position);
        _start = _progress.TotalDistance;
        _passed = 0;
        Seconds = LastSeconds = 0;
        Finished = false;
    }

    /// <summary>Continues from <see cref="ReturnPoint"/>. The clock keeps running.</summary>
    public void Return() => _progress.Reset(ReturnDistance);

    /// <returns>Whether the kart is still on the course, and whether this step crossed the start line in order.</returns>
    public (bool OnCourse, bool CrossedLine) Advance(Vector3 position, float deltaTime)
    {
        if (Finished) return (true, false);
        if (_passed > 0) Seconds += deltaTime;
        if (!_progress.Update(position)) return (false, false);
        if (_progress.TotalDistance < TargetOf(_passed)) return (true, false);

        if (_passed++ % checkpoints.Length != 0) return (true, false);
        if (_passed == 1) return (true, true);

        LastSeconds = Seconds;
        Seconds = 0;
        if (BestSeconds == 0 || LastSeconds < BestSeconds) BestSeconds = LastSeconds;
        Finished = _passed > laps * checkpoints.Length;
        return (true, true);
    }

    private double TargetOf(int index) => index / checkpoints.Length * (double)course.Length + checkpoints[index % checkpoints.Length];
}
