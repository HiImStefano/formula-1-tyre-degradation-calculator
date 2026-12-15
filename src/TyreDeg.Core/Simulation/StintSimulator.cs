using TyreDeg.Core.Model;

namespace TyreDeg.Core.Simulation;

/// <summary>Simulates a single stint on one set of tyres.</summary>
public sealed class StintSimulator(DegradationModel model)
{
    public StintSimulator() : this(new DegradationModel()) { }

    /// <param name="startLap">Race lap the stint starts on (1 = race start).</param>
    /// <param name="laps">Number of laps in the stint.</param>
    /// <param name="startWear">Wear of the set at the start (0 = new).</param>
    public IReadOnlyList<LapResult> Simulate(Track track, Compound compound, RaceConditions conditions,
        int startLap, int laps, double startWear = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(startLap, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(laps, 1);

        var results = new List<LapResult>(laps);
        var wear = startWear;
        for (var i = 0; i < laps; i++)
        {
            var lap = model.SimulateLap(track, compound, conditions, startLap + i, i + 1, wear);
            wear = lap.Wear;
            results.Add(lap);
        }
        return results;
    }

    /// <summary>First stint lap on which the tyre is past the cliff, or null if it never gets there.</summary>
    public static int? CliffLap(IEnumerable<LapResult> stint) =>
        stint.FirstOrDefault(l => l.Wear > 1.0)?.StintLap;

    /// <summary>
    /// First stint lap from which <paramref name="b"/> is faster than <paramref name="a"/>
    /// (both stints starting on the same lap), or null if it never crosses.
    /// </summary>
    public static int? CrossoverLap(IReadOnlyList<LapResult> a, IReadOnlyList<LapResult> b)
    {
        var n = Math.Min(a.Count, b.Count);
        var aFaster = a[0].LapTime <= b[0].LapTime;
        for (var i = 1; i < n; i++)
        {
            var nowAFaster = a[i].LapTime <= b[i].LapTime;
            if (nowAFaster != aFaster) return i + 1;
        }
        return null;
    }
}
