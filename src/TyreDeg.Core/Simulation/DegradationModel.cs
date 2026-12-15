using TyreDeg.Core.Model;

namespace TyreDeg.Core.Simulation;

public enum ThermalState
{
    /// <summary>Track is below the compound's window: graining, low grip.</summary>
    Graining,
    InWindow,
    /// <summary>Track is above the compound's window: overheating, faster wear.</summary>
    Overheating,
}

/// <summary>Tuning constants of the degradation model.</summary>
public sealed record ModelSettings
{
    /// <summary>Extra wear rate per °C above the window (0.05 = +5% per °C).</summary>
    public double OverheatWearPerDegree { get; init; } = 0.05;
    /// <summary>Lap time lost per °C above the window, seconds.</summary>
    public double OverheatTimePerDegree { get; init; } = 0.03;
    /// <summary>Extra wear rate per °C below the window (graining).</summary>
    public double GrainingWearPerDegree { get; init; } = 0.03;
    /// <summary>Lap time lost per °C below the window, seconds.</summary>
    public double GrainingTimePerDegree { get; init; } = 0.04;
    /// <summary>Past the cliff: seconds per unit of wear over 1.0 (linear part).</summary>
    public double CliffLinear { get; init; } = 3.0;
    /// <summary>Past the cliff: seconds per unit of wear over 1.0, squared.</summary>
    public double CliffQuadratic { get; init; } = 15.0;
    /// <summary>Air temperature below which the out-lap warm-up gets slower, °C.</summary>
    public double ColdAirThreshold { get; init; } = 20;
    /// <summary>Extra warm-up penalty per °C of air below the threshold (0.05 = +5%).</summary>
    public double ColdAirWarmupPerDegree { get; init; } = 0.05;
    /// <summary>Share of the wear rate that scales with fuel load (a lighter car wears tyres less).</summary>
    public double FuelWearInfluence { get; init; } = 0.15;
}

/// <summary>Result of one simulated lap, with a breakdown of where the time goes.</summary>
public sealed record LapResult
{
    public int RaceLap { get; init; }
    public int StintLap { get; init; }
    public required string Compound { get; init; }
    public double LapTime { get; init; }
    /// <summary>Tyre wear at the end of the lap. 1.0 = cliff.</summary>
    public double Wear { get; init; }
    public double TrackTemp { get; init; }
    public double AirTemp { get; init; }
    public double FuelKg { get; init; }
    public ThermalState Thermal { get; init; }
    public double WearPenalty { get; init; }
    public double ThermalPenalty { get; init; }
    public double WarmupPenalty { get; init; }
    public double FuelPenalty { get; init; }
    /// <summary>Pit stop time added to this lap (in-lap of a stop), else 0.</summary>
    public double PitLoss { get; init; }
    public double TotalTime => LapTime + PitLoss;
}

/// <summary>
/// Computes one lap at a time.
/// Lap time = base + compound pace + wear penalty + thermal penalty + out-lap warm-up + fuel weight.
/// </summary>
public sealed class DegradationModel
{
    public DegradationModel(ModelSettings? settings = null) => Settings = settings ?? new ModelSettings();

    public ModelSettings Settings { get; }

    /// <param name="raceLap">1-based lap of the race (drives fuel load and temperature).</param>
    /// <param name="stintLap">1-based lap of the stint (lap 1 after a stop includes the warm-up penalty).</param>
    /// <param name="wearBefore">Tyre wear at the start of the lap.</param>
    public LapResult SimulateLap(Track track, Compound compound, RaceConditions conditions, int raceLap, int stintLap, double wearBefore)
    {
        var s = Settings;
        var progress = (raceLap - 0.5) / track.Laps;
        var trackTemp = conditions.TrackTemp.At(progress);
        var airTemp = conditions.AirTemp.At(progress);
        var fuel = Math.Max(0, conditions.StartFuelKg * (1 - (raceLap - 1) / (double)track.Laps));
        var fuelShare = conditions.StartFuelKg > 0 ? fuel / conditions.StartFuelKg : 0;

        var over = Math.Max(0, trackTemp - compound.WindowMax);
        var under = Math.Max(0, compound.WindowMin - trackTemp);
        var thermal = over > 0 ? ThermalState.Overheating : under > 0 ? ThermalState.Graining : ThermalState.InWindow;

        var wearRate = track.Severity / compound.BaseLife
            * (1 + over * s.OverheatWearPerDegree + under * s.GrainingWearPerDegree)
            * (1 - s.FuelWearInfluence + s.FuelWearInfluence * fuelShare);
        var wearAfter = wearBefore + wearRate;
        var midWear = wearBefore + wearRate / 2;

        var wearPenalty = compound.DegAtCliff * midWear;
        if (midWear > 1)
        {
            var past = midWear - 1;
            wearPenalty += s.CliffLinear * past + s.CliffQuadratic * past * past;
        }

        var thermalPenalty = over * s.OverheatTimePerDegree + under * s.GrainingTimePerDegree;

        // Tyres are warmed on the formation lap, so only stints that start after a stop pay this.
        var warmup = stintLap == 1 && raceLap > 1
            ? compound.WarmupPenalty * (1 + Math.Max(0, s.ColdAirThreshold - airTemp) * s.ColdAirWarmupPerDegree)
            : 0;

        var fuelPenalty = fuel * conditions.FuelTimePerKg;

        return new LapResult
        {
            RaceLap = raceLap,
            StintLap = stintLap,
            Compound = compound.Id,
            LapTime = track.BaseLapTime + compound.PaceOffset + wearPenalty + thermalPenalty + warmup + fuelPenalty,
            Wear = wearAfter,
            TrackTemp = trackTemp,
            AirTemp = airTemp,
            FuelKg = fuel,
            Thermal = thermal,
            WearPenalty = wearPenalty,
            ThermalPenalty = thermalPenalty,
            WarmupPenalty = warmup,
            FuelPenalty = fuelPenalty,
        };
    }
}
