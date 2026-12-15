namespace TyreDeg.Core.Model;

/// <summary>
/// A dry slick compound (C1 = hardest ... C6 = softest).
/// All values are model estimates, not official Pirelli data.
/// </summary>
public sealed record Compound
{
    /// <summary>Pirelli compound id, e.g. "C3".</summary>
    public required string Id { get; init; }

    /// <summary>Fresh-tyre pace relative to C1, in seconds per lap (negative = faster).</summary>
    public double PaceOffset { get; init; }

    /// <summary>Laps until the cliff (wear = 1.0) on a track of severity 1.0, inside the operating window, at full fuel.</summary>
    public double BaseLife { get; init; }

    /// <summary>Seconds per lap lost to wear when wear reaches 1.0 (just before the cliff). Grows linearly with wear.</summary>
    public double DegAtCliff { get; init; }

    /// <summary>Lower bound of the operating window, track temperature in °C.</summary>
    public double WindowMin { get; init; }

    /// <summary>Upper bound of the operating window, track temperature in °C.</summary>
    public double WindowMax { get; init; }

    /// <summary>Time lost on the out-lap after a pit stop while the tyre comes up to temperature, in seconds.</summary>
    public double WarmupPenalty { get; init; }
}
