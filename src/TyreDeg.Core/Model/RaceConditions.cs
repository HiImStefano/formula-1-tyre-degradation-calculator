namespace TyreDeg.Core.Model;

/// <summary>Weather and car settings for a simulation run.</summary>
public sealed record RaceConditions
{
    public required TemperatureProfile TrackTemp { get; init; }
    public required TemperatureProfile AirTemp { get; init; }

    /// <summary>Fuel on board at the start of the race, in kg.</summary>
    public double StartFuelKg { get; init; } = 70;

    /// <summary>Lap time cost of each kg of fuel, in seconds.</summary>
    public double FuelTimePerKg { get; init; } = 0.035;

    /// <summary>
    /// Default conditions for a track: temperatures move linearly from the track's start
    /// to end values, optionally shifted by <paramref name="tempOffset"/> °C.
    /// </summary>
    public static RaceConditions ForTrack(Track track, double tempOffset = 0) => new()
    {
        TrackTemp = TemperatureProfile.Linear(track.TrackTempStart + tempOffset, track.TrackTempEnd + tempOffset),
        AirTemp = TemperatureProfile.Linear(track.AirTempStart + tempOffset, track.AirTempEnd + tempOffset),
    };

    /// <summary>The same conditions with all temperatures shifted by <paramref name="offset"/> °C.</summary>
    public RaceConditions WithTemperatureOffset(double offset) => this with
    {
        TrackTemp = TrackTemp.Shift(offset),
        AirTemp = AirTemp.Shift(offset),
    };
}
