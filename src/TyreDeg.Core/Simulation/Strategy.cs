using TyreDeg.Core.Model;

namespace TyreDeg.Core.Simulation;

/// <summary>One stint of a race strategy: a compound run for a number of laps on a new set.</summary>
public sealed record Stint(string Compound, int Laps);

/// <summary>A full race plan: a sequence of stints whose laps add up to the race distance.</summary>
public sealed record Strategy(IReadOnlyList<Stint> Stints)
{
    public int Stops => Stints.Count - 1;

    /// <summary>Race laps on which the car pits (the last lap of each stint except the final one).</summary>
    public IReadOnlyList<int> PitLaps
    {
        get
        {
            var laps = new List<int>();
            var lap = 0;
            for (var i = 0; i < Stints.Count - 1; i++)
            {
                lap += Stints[i].Laps;
                laps.Add(lap);
            }
            return laps;
        }
    }

    public string CompoundSequence => string.Join("-", Stints.Select(s => s.Compound));

    public override string ToString() => string.Join(" → ", Stints.Select(s => $"{s.Compound} ({s.Laps})"));

    public string Describe(Track track) =>
        string.Join(" → ", Stints.Select(s => $"{track.RoleOf(s.Compound)?.ToString() ?? s.Compound} {s.Compound} ({s.Laps})"));
}

/// <summary>Sporting rules a dry-race strategy must satisfy.</summary>
public static class StrategyRules
{
    /// <summary>
    /// Checks a dry strategy: at least one stop, laps add up to the race distance,
    /// only nominated compounds, and at least two different dry compounds used.
    /// </summary>
    public static bool IsValid(Strategy strategy, Track track, out string? error)
    {
        error = null;
        if (strategy.Stints.Count < 2)
            error = "A dry race needs at least one pit stop.";
        else if (strategy.Stints.Any(s => s.Laps < 1))
            error = "Every stint needs at least one lap.";
        else if (strategy.Stints.Sum(s => s.Laps) != track.Laps)
            error = $"Stints add up to {strategy.Stints.Sum(s => s.Laps)} laps, but the race is {track.Laps} laps.";
        else if (strategy.Stints.FirstOrDefault(s => track.RoleOf(s.Compound) is null) is { } bad)
            error = $"{bad.Compound} is not nominated for {track.Name} ({string.Join(", ", track.NominatedCompounds)}).";
        else if (strategy.Stints.Select(s => s.Compound).Distinct().Count() < 2)
            error = "At least two different dry compounds must be used.";
        return error is null;
    }
}
