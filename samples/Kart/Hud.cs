using Smoke.Graphics.Abstractions;
using System.Numerics;

namespace Kart;

/// <summary>Lap, times and drift charge, drawn as rectangles because the sample ships no font.</summary>
internal sealed class Hud
{
    private const int PerDigit = 7, TimeDigits = 5;
    private static readonly byte[] Segments = [0x77, 0x24, 0x5D, 0x6D, 0x2E, 0x6B, 0x7B, 0x25, 0x7F, 0x6F];
    private static readonly Vector4 Panel = new(.04f, .07f, .12f, 1), Dim = new(.09f, .13f, .2f, 1), White = new(1, 1, 1, 1);
    private static readonly Vector4 Gold = new(1, .78f, .2f, 1);
    private static readonly Vector4[] TierColors = [new(.55f, .62f, .7f, 1), new(.25f, .65f, 1, 1), new(1, .6f, .1f, 1), new(1, .3f, .75f, 1)];

    private readonly List<ViewportOverlayRectangle> _build = [];
    private readonly ViewportOverlayRectangle[] _rectangles;
    private readonly int _lap, _laps, _time, _best, _charge;

    public Hud()
    {
        _build.Add(new(new(16, 16, 236, 158), Panel));
        _lap = Digit(28, 28, 18, 31);
        _build.Add(new(new(54, 42, 10, 3), White));
        _laps = Digit(72, 28, 18, 31);
        _time = Time(28, 70, 22, 39);
        _best = Time(28, 118, 14, 25);
        _charge = _build.Count;
        _build.Add(new(new(28, 152, 212, 10), Dim));
        _build.Add(new(new(28, 152, 0, 10), White));
        _rectangles = [.. _build];
    }

    public ReadOnlyMemory<ViewportOverlayRectangle> Rectangles => _rectangles;

    /// <param name="charge">Share of the bar to fill.</param>
    public void Update(LapRules rules, float charge, int tier)
    {
        Paint(_lap, rules.Lap, White);
        Paint(_laps, rules.Laps, White);
        PaintTime(_time, rules.Finished ? rules.LastSeconds : rules.Seconds, White);
        PaintTime(_best, rules.BestSeconds, Gold);
        _rectangles[_charge + 1] = new(new(28, 152, 212 * Math.Clamp(charge, 0, 1), 10), TierColors[Math.Min(tier, TierColors.Length - 1)]);
    }

    private int Digit(float x, float y, float width, float height)
    {
        // Odd heights keep the middle segment on whole pixels.
        const float T = 3;
        var half = (height - T) / 2;
        int first = _build.Count;
        Span<Vector4> parts =
        [
            new(x + T, y, width - 2 * T, T), new(x, y + T, T, half - T), new(x + width - T, y + T, T, half - T),
            new(x + T, y + half, width - 2 * T, T), new(x, y + half + T, T, half - T), new(x + width - T, y + half + T, T, half - T),
            new(x + T, y + height - T, width - 2 * T, T)
        ];
        foreach (var part in parts) _build.Add(new(part, Dim));
        return first;
    }

    // Minutes, seconds, hundredths.
    private int Time(float x, float y, float width, float height)
    {
        int first = _build.Count;
        for (int i = 0; i < TimeDigits; i++)
        {
            Digit(x, y, width, height);
            x += width + 5;
            if (i is not (0 or 2)) continue;
            _build.Add(new(new(x, y + height - 4, 4, 4), White));
            x += 9;
        }
        return first;
    }

    private void PaintTime(int first, float seconds, Vector4 color)
    {
        var hundredths = Math.Min((int)MathF.Round(seconds * 100), 59999);
        Paint(first, hundredths / 6000, color);
        Paint(first + PerDigit + 1, hundredths / 1000 % 6, color);
        Paint(first + 2 * PerDigit + 1, hundredths / 100 % 10, color);
        Paint(first + 3 * PerDigit + 2, hundredths / 10 % 10, color);
        Paint(first + 4 * PerDigit + 2, hundredths % 10, color);
    }

    private void Paint(int first, int digit, Vector4 color)
    {
        int lit = Segments[Math.Clamp(digit, 0, 9)];
        for (int i = 0; i < PerDigit; i++)
            _rectangles[first + i] = _rectangles[first + i] with { Color = (lit >> i & 1) != 0 ? color : Dim };
    }
}
