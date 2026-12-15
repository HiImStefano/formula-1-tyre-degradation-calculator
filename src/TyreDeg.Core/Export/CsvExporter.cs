using System.Globalization;
using System.Text;
using TyreDeg.Core.Simulation;

namespace TyreDeg.Core.Export;

public static class CsvExporter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Laps(IEnumerable<LapResult> laps)
    {
        var sb = new StringBuilder();
        sb.AppendLine("race_lap,stint_lap,compound,lap_time,pit_loss,wear,track_temp,air_temp,fuel_kg,thermal,wear_penalty,thermal_penalty,warmup_penalty,fuel_penalty");
        foreach (var l in laps)
        {
            sb.AppendLine(string.Join(",",
                l.RaceLap.ToString(Inv), l.StintLap.ToString(Inv), l.Compound,
                F(l.LapTime), F(l.PitLoss), F(l.Wear), F(l.TrackTemp), F(l.AirTemp), F(l.FuelKg),
                l.Thermal.ToString(), F(l.WearPenalty), F(l.ThermalPenalty), F(l.WarmupPenalty), F(l.FuelPenalty)));
        }
        return sb.ToString();
    }

    public static string Strategies(IEnumerable<RankedStrategy> strategies)
    {
        var sb = new StringBuilder();
        sb.AppendLine("rank,stops,strategy,total_time,gap_to_best,pit_laps");
        var rank = 1;
        foreach (var r in strategies)
        {
            sb.AppendLine(string.Join(",",
                (rank++).ToString(Inv), r.Strategy.Stops.ToString(Inv), $"\"{r.Strategy}\"",
                F(r.TotalTime), F(r.GapToBest), $"\"{string.Join(" ", r.Strategy.PitLaps)}\""));
        }
        return sb.ToString();
    }

    private static string F(double v) => v.ToString("0.###", Inv);
}
