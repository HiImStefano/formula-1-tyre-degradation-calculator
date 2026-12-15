using TyreDeg.Core.Data;
using TyreDeg.Core.Model;

namespace TyreDeg.Core.Simulation;

/// <summary>One row of a temperature sensitivity study.</summary>
/// <param name="TemperatureOffset">°C added to the whole temperature profile.</param>
/// <param name="Best">Fastest strategy at this temperature.</param>
/// <param name="BaselineStrategyTime">Race time of the baseline (offset 0) best strategy at this temperature.</param>
/// <param name="BaselineLoss">How much slower the baseline plan is than the best plan at this temperature.</param>
public sealed record SensitivityRow(double TemperatureOffset, RankedStrategy Best, double BaselineStrategyTime, double BaselineLoss);

/// <summary>Shows how the optimal strategy changes if the race runs hotter or cooler than expected.</summary>
public sealed class SensitivityAnalyzer(TyreDatabase database, DegradationModel model)
{
    public SensitivityAnalyzer(TyreDatabase database) : this(database, new DegradationModel()) { }

    public static readonly double[] DefaultOffsets = [-10, -5, 0, 5, 10];

    public IReadOnlyList<SensitivityRow> Analyze(Track track, RaceConditions baseConditions,
        IEnumerable<double>? offsets = null, StrategyOptions? options = null)
    {
        var optimizer = new StrategyOptimizer(database, model);
        var race = new RaceSimulator(database, model);
        var baseline = optimizer.Optimize(track, baseConditions, (options ?? new()) with { Top = 1 })[0].Strategy;

        var rows = new List<SensitivityRow>();
        foreach (var offset in (offsets ?? DefaultOffsets).Order())
        {
            var conditions = baseConditions.WithTemperatureOffset(offset);
            var best = optimizer.Optimize(track, conditions, (options ?? new()) with { Top = 1 })[0];
            var baselineTime = race.Simulate(track, baseline, conditions).TotalTime;
            rows.Add(new SensitivityRow(offset, best, baselineTime, baselineTime - best.TotalTime));
        }
        return rows;
    }
}
