using TyreDeg.Core.Data;
using TyreDeg.Core.Model;

namespace TyreDeg.Core.Simulation;

public sealed record StrategyOptions
{
    /// <summary>Most pit stops to consider (1–3 by default).</summary>
    public int MaxStops { get; init; } = 3;
    /// <summary>Shortest stint allowed, in laps.</summary>
    public int MinStintLaps { get; init; } = 5;
    /// <summary>How many strategies to return.</summary>
    public int Top { get; init; } = 10;
    /// <summary>A pit lap is inside the window if the race is at most this many seconds slower than the optimum.</summary>
    public double PitWindowTolerance { get; init; } = 2.0;
}

/// <summary>Range of laps a stop can be made on while staying within the tolerance of the best time.</summary>
public sealed record PitWindow(int Stop, int OptimalLap, int EarliestLap, int LatestLap);

public sealed record RankedStrategy(Strategy Strategy, double TotalTime, double GapToBest, IReadOnlyList<PitWindow> PitWindows);

/// <summary>
/// Finds the fastest strategies for a track: every compound sequence of 1..MaxStops stops
/// over the nominated compounds (at least two different compounds), each with the best stint lengths.
/// Assumes every stint starts on a new set of tyres.
/// </summary>
public sealed class StrategyOptimizer(TyreDatabase database, DegradationModel model)
{
    public StrategyOptimizer(TyreDatabase database) : this(database, new DegradationModel()) { }

    public IReadOnlyList<RankedStrategy> Optimize(Track track, RaceConditions conditions, StrategyOptions? options = null)
    {
        options ??= new StrategyOptions();
        var laps = track.Laps;
        var min = Math.Max(1, options.MinStintLaps);
        var compounds = track.NominatedCompounds.Distinct().ToArray();
        var costs = compounds.ToDictionary(c => c, c => BuildCostTable(track, database.Compound(c), conditions));

        var results = new List<RankedStrategy>();
        for (var stops = 1; stops <= options.MaxStops; stops++)
        {
            if ((stops + 1) * min > laps) break;
            foreach (var sequence in Sequences(compounds, stops + 1))
            {
                if (sequence.Distinct().Count() < 2) continue;
                var tables = sequence.Select(c => costs[c]).ToArray();
                var ends = BestStintEnds(tables, laps, min, out var stintTime);
                var stints = new List<Stint>();
                var prev = 0;
                for (var i = 0; i < ends.Length; i++)
                {
                    stints.Add(new Stint(sequence[i], ends[i] - prev));
                    prev = ends[i];
                }
                var total = stintTime + stops * track.PitLoss;
                var windows = PitWindows(tables, ends, min, stintTime, options.PitWindowTolerance);
                results.Add(new RankedStrategy(new Strategy(stints), total, 0, windows));
            }
        }

        if (results.Count == 0) return results;
        var best = results.Min(r => r.TotalTime);
        return results
            .OrderBy(r => r.TotalTime)
            .Take(Math.Max(1, options.Top))
            .Select(r => r with { GapToBest = r.TotalTime - best })
            .ToList();
    }

    /// <summary>
    /// cost[start, length] = time of a stint on a new set starting on race lap <c>start</c>
    /// and running <c>length</c> laps (pit losses excluded).
    /// </summary>
    private double[,] BuildCostTable(Track track, Compound compound, RaceConditions conditions)
    {
        var laps = track.Laps;
        var cost = new double[laps + 2, laps + 2];
        for (var start = 1; start <= laps; start++)
        {
            var wear = 0.0;
            var acc = 0.0;
            for (var len = 1; start + len - 1 <= laps; len++)
            {
                var lap = model.SimulateLap(track, compound, conditions, start + len - 1, len, wear);
                wear = lap.Wear;
                acc += lap.LapTime;
                cost[start, len] = acc;
            }
        }
        return cost;
    }

    /// <summary>Dynamic programme over stint end laps. Returns the end lap of each stint.</summary>
    private static int[] BestStintEnds(double[][,] tables, int laps, int min, out double total)
    {
        var n = tables.Length;
        var f = new double[n, laps + 1];
        var parent = new int[n, laps + 1];
        for (var i = 0; i < n; i++)
            for (var e = 0; e <= laps; e++)
                f[i, e] = double.PositiveInfinity;

        for (var e = min; e <= laps; e++)
            f[0, e] = tables[0][1, e];

        for (var i = 1; i < n; i++)
        {
            for (var e = (i + 1) * min; e <= laps; e++)
            {
                for (var prev = i * min; prev <= e - min; prev++)
                {
                    if (double.IsPositiveInfinity(f[i - 1, prev])) continue;
                    var t = f[i - 1, prev] + tables[i][prev + 1, e - prev];
                    if (t < f[i, e])
                    {
                        f[i, e] = t;
                        parent[i, e] = prev;
                    }
                }
            }
        }

        total = f[n - 1, laps];
        var ends = new int[n];
        ends[n - 1] = laps;
        for (var i = n - 1; i > 0; i--)
            ends[i - 1] = parent[i, ends[i]];
        return ends;
    }

    private static IReadOnlyList<PitWindow> PitWindows(double[][,] tables, int[] ends, int min, double best, double tolerance)
    {
        var windows = new List<PitWindow>();
        for (var stop = 0; stop < ends.Length - 1; stop++)
        {
            var lower = (stop == 0 ? 0 : ends[stop - 1]) + min;
            var upper = ends[stop + 1] - min;
            int earliest = ends[stop], latest = ends[stop];
            for (var lap = lower; lap <= upper; lap++)
            {
                var trial = (int[])ends.Clone();
                trial[stop] = lap;
                if (StintTime(tables, trial) <= best + tolerance)
                {
                    earliest = Math.Min(earliest, lap);
                    latest = Math.Max(latest, lap);
                }
            }
            windows.Add(new PitWindow(stop + 1, ends[stop], earliest, latest));
        }
        return windows;
    }

    private static double StintTime(double[][,] tables, int[] ends)
    {
        var total = 0.0;
        var prev = 0;
        for (var i = 0; i < ends.Length; i++)
        {
            total += tables[i][prev + 1, ends[i] - prev];
            prev = ends[i];
        }
        return total;
    }

    private static IEnumerable<string[]> Sequences(string[] compounds, int length)
    {
        var indices = new int[length];
        while (true)
        {
            yield return indices.Select(i => compounds[i]).ToArray();
            var pos = length - 1;
            while (pos >= 0 && ++indices[pos] == compounds.Length)
                indices[pos--] = 0;
            if (pos < 0) yield break;
        }
    }
}
