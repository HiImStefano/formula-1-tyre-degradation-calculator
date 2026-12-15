namespace TyreDeg.Core.Model;

/// <summary>A point in a temperature profile: race progress (0 = start, 1 = finish) and temperature in °C.</summary>
public readonly record struct TemperaturePoint(double Progress, double Temperature);

/// <summary>
/// Temperature that changes over the race, defined by points along race progress
/// and linearly interpolated between them.
/// </summary>
public sealed class TemperatureProfile
{
    private readonly TemperaturePoint[] _points;

    public TemperatureProfile(IEnumerable<TemperaturePoint> points)
    {
        _points = points.OrderBy(p => p.Progress).ToArray();
        if (_points.Length == 0)
            throw new ArgumentException("A temperature profile needs at least one point.", nameof(points));
    }

    public IReadOnlyList<TemperaturePoint> Points => _points;

    public static TemperatureProfile Constant(double temperature) =>
        new([new TemperaturePoint(0, temperature)]);

    public static TemperatureProfile Linear(double start, double end) =>
        new([new TemperaturePoint(0, start), new TemperaturePoint(1, end)]);

    /// <summary>Temperature at the given race progress (clamped to 0–1).</summary>
    public double At(double progress)
    {
        progress = Math.Clamp(progress, 0, 1);
        if (progress <= _points[0].Progress) return _points[0].Temperature;
        for (var i = 1; i < _points.Length; i++)
        {
            var b = _points[i];
            if (progress <= b.Progress)
            {
                var a = _points[i - 1];
                var t = (progress - a.Progress) / (b.Progress - a.Progress);
                return a.Temperature + t * (b.Temperature - a.Temperature);
            }
        }
        return _points[^1].Temperature;
    }

    /// <summary>The same profile shifted by a fixed number of degrees.</summary>
    public TemperatureProfile Shift(double offset) =>
        offset == 0 ? this : new(_points.Select(p => p with { Temperature = p.Temperature + offset }));
}
