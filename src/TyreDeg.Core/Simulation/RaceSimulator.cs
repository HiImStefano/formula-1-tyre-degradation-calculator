using TyreDeg.Core.Data;
using TyreDeg.Core.Model;

namespace TyreDeg.Core.Simulation;

public sealed record RaceResult(Strategy Strategy, IReadOnlyList<LapResult> Laps)
{
    public double TotalTime => Laps.Sum(l => l.TotalTime);
}

/// <summary>Simulates a whole race for a given strategy, lap by lap.</summary>
public sealed class RaceSimulator(TyreDatabase database, DegradationModel model)
{
    public RaceSimulator(TyreDatabase database) : this(database, new DegradationModel()) { }

    public RaceResult Simulate(Track track, Strategy strategy, RaceConditions conditions)
    {
        if (!StrategyRules.IsValid(strategy, track, out var error))
            throw new ArgumentException(error, nameof(strategy));

        var laps = new List<LapResult>(track.Laps);
        var raceLap = 1;
        for (var i = 0; i < strategy.Stints.Count; i++)
        {
            var stint = strategy.Stints[i];
            var compound = database.Compound(stint.Compound);
            var wear = 0.0;
            for (var s = 1; s <= stint.Laps; s++, raceLap++)
            {
                var lap = model.SimulateLap(track, compound, conditions, raceLap, s, wear);
                wear = lap.Wear;
                var isInLap = s == stint.Laps && i < strategy.Stints.Count - 1;
                laps.Add(isInLap ? lap with { PitLoss = track.PitLoss } : lap);
            }
        }
        return new RaceResult(strategy, laps);
    }
}
