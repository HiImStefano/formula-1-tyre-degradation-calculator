using TyreDeg.Core.Data;
using TyreDeg.Core.Model;
using TyreDeg.Core.Simulation;

namespace TyreDeg.Web.Services;

/// <summary>Track selection and weather shared by all pages.</summary>
public sealed class AppState
{
    public AppState()
    {
        Db = TyreDatabase.LoadDefault();
        Track = Db.Tracks[0];
        ResetWeather();
    }

    public TyreDatabase Db { get; }
    public Track Track { get; private set; }

    public double TrackTempStart { get; set; }
    public double TrackTempEnd { get; set; }
    public double AirTempStart { get; set; }
    public double AirTempEnd { get; set; }
    public double FuelKg { get; set; } = 70;

    public event Action? Changed;

    public string TrackId
    {
        get => Track.Id;
        set
        {
            Track = Db.Track(value);
            ResetWeather();
        }
    }

    public RaceConditions Conditions => new()
    {
        TrackTemp = TemperatureProfile.Linear(TrackTempStart, TrackTempEnd),
        AirTemp = TemperatureProfile.Linear(AirTempStart, AirTempEnd),
        StartFuelKg = FuelKg,
    };

    public void ResetWeather()
    {
        TrackTempStart = Track.TrackTempStart;
        TrackTempEnd = Track.TrackTempEnd;
        AirTempStart = Track.AirTempStart;
        AirTempEnd = Track.AirTempEnd;
        Notify();
    }

    public void Notify() => Changed?.Invoke();

    public static string RoleColor(TyreRole? role) => role switch
    {
        TyreRole.Soft => "#d62828",
        TyreRole.Medium => "#e0a800",
        TyreRole.Hard => "#5c6670",
        _ => "#7b2cbf",
    };

    public string CompoundColor(string compoundId) => RoleColor(Track.RoleOf(compoundId));

    public static string Thermal(ThermalState state) => state switch
    {
        ThermalState.InWindow => "In window",
        ThermalState.Graining => "Too cold (graining)",
        ThermalState.Overheating => "Overheating",
        _ => state.ToString(),
    };

    public static string Lap(double seconds) => TimeSpan.FromSeconds(seconds).ToString(@"m\:ss\.fff");
    public static string Race(double seconds) => TimeSpan.FromSeconds(seconds).ToString(@"h\:mm\:ss\.f");
}
