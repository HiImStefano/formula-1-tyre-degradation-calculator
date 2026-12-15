using TyreDeg.Core.Data;
using TyreDeg.Core.Model;
using TyreDeg.Core.Simulation;

namespace TyreDeg.Core.Tests;

public class DegradationModelTests
{
    private readonly TyreDatabase _db = TyreDatabase.LoadDefault();
    private readonly StintSimulator _sim = new();

    private Track Track(string id) => _db.Track(id);

    [Fact]
    public void Default_data_has_full_calendar_and_six_compounds()
    {
        Assert.Equal(24, _db.Tracks.Count);
        Assert.Equal(6, _db.Compounds.Count);
        Assert.Equal(Enumerable.Range(1, 24), _db.Tracks.Select(t => t.Round));
    }

    [Fact]
    public void Wear_never_decreases_during_a_stint()
    {
        var track = Track("bahrain");
        var stint = _sim.Simulate(track, _db.Compound("C3"), RaceConditions.ForTrack(track), 1, 40);
        for (var i = 1; i < stint.Count; i++)
            Assert.True(stint[i].Wear > stint[i - 1].Wear);
    }

    [Fact]
    public void Softer_compounds_wear_faster()
    {
        var track = Track("hungary");
        var conditions = new RaceConditions { TrackTemp = TemperatureProfile.Constant(35), AirTemp = TemperatureProfile.Constant(25) };
        var wear = new[] { "C1", "C2", "C3", "C4", "C5", "C6" }
            .Select(c => _sim.Simulate(track, _db.Compound(c), conditions, 1, 10)[^1].Wear)
            .ToList();
        for (var i = 1; i < wear.Count; i++)
            Assert.True(wear[i] > wear[i - 1], $"C{i + 1} should wear faster than C{i}");
    }

    [Fact]
    public void Softer_compounds_are_faster_when_fresh()
    {
        var track = Track("hungary");
        var conditions = new RaceConditions { TrackTemp = TemperatureProfile.Constant(35), AirTemp = TemperatureProfile.Constant(25) };
        var times = new[] { "C3", "C4", "C5" }
            .Select(c => _sim.Simulate(track, _db.Compound(c), conditions, 1, 1)[0].LapTime)
            .ToList();
        Assert.True(times[0] > times[1] && times[1] > times[2]);
    }

    [Fact]
    public void Lap_time_drops_off_sharply_past_the_cliff()
    {
        var track = Track("bahrain");
        var conditions = new RaceConditions
        {
            TrackTemp = TemperatureProfile.Constant(38),
            AirTemp = TemperatureProfile.Constant(25),
            StartFuelKg = 0,
        };
        var stint = _sim.Simulate(track, _db.Compound("C3"), conditions, 1, 40);
        var cliff = StintSimulator.CliffLap(stint);
        Assert.NotNull(cliff);

        var i = cliff.Value - 1;
        var lossBeforeCliff = stint[i - 1].LapTime - stint[i - 6].LapTime;
        var lossAfterCliff = stint[i + 5].LapTime - stint[i].LapTime;
        Assert.True(lossAfterCliff > 2 * lossBeforeCliff, $"before {lossBeforeCliff:0.00}s, after {lossAfterCliff:0.00}s");
    }

    [Fact]
    public void Overheating_increases_wear_and_lap_time()
    {
        var track = Track("hungary");
        var c5 = _db.Compound("C5");
        var inWindow = new RaceConditions { TrackTemp = TemperatureProfile.Constant(35), AirTemp = TemperatureProfile.Constant(25) };
        var hot = inWindow with { TrackTemp = TemperatureProfile.Constant(c5.WindowMax + 10) };

        var a = _sim.Simulate(track, c5, inWindow, 1, 10)[^1];
        var b = _sim.Simulate(track, c5, hot, 1, 10)[^1];

        Assert.Equal(ThermalState.InWindow, a.Thermal);
        Assert.Equal(ThermalState.Overheating, b.Thermal);
        Assert.True(b.Wear > a.Wear);
        Assert.True(b.LapTime > a.LapTime);
    }

    [Fact]
    public void Cold_track_causes_graining()
    {
        var track = Track("las-vegas");
        var c1 = _db.Compound("C1");
        var cold = new RaceConditions { TrackTemp = TemperatureProfile.Constant(c1.WindowMin - 10), AirTemp = TemperatureProfile.Constant(10) };
        var lap = _sim.Simulate(track, c1, cold, 1, 1)[0];
        Assert.Equal(ThermalState.Graining, lap.Thermal);
        Assert.True(lap.ThermalPenalty > 0);
    }

    [Fact]
    public void Temperature_changes_lap_by_lap()
    {
        var track = Track("bahrain");
        var conditions = RaceConditions.ForTrack(track);
        var stint = _sim.Simulate(track, _db.Compound("C2"), conditions, 1, track.Laps);
        Assert.True(stint[0].TrackTemp > stint[^1].TrackTemp, "Bahrain cools down as the night race goes on");
        Assert.InRange(stint[0].TrackTemp, track.TrackTempEnd, track.TrackTempStart);
    }

    [Fact]
    public void Temperature_profile_interpolates_between_points()
    {
        var p = new TemperatureProfile([new(0, 40), new(0.5, 30), new(1, 35)]);
        Assert.Equal(40, p.At(0), 6);
        Assert.Equal(35, p.At(0.25), 6);
        Assert.Equal(30, p.At(0.5), 6);
        Assert.Equal(35, p.At(1), 6);
        Assert.Equal(35, p.At(2), 6);
        Assert.Equal(45, p.Shift(10).At(0.25), 6);
    }

    [Fact]
    public void Fuel_burn_makes_the_car_faster()
    {
        var track = Track("monza");
        var conditions = new RaceConditions { TrackTemp = TemperatureProfile.Constant(35), AirTemp = TemperatureProfile.Constant(25) };
        var model = new DegradationModel();
        var compound = _db.Compound("C3");
        var early = model.SimulateLap(track, compound, conditions, raceLap: 2, stintLap: 2, wearBefore: 0.1);
        var late = model.SimulateLap(track, compound, conditions, raceLap: 50, stintLap: 2, wearBefore: 0.1);
        Assert.True(late.FuelPenalty < early.FuelPenalty);
        Assert.True(late.LapTime < early.LapTime);
    }

    [Fact]
    public void Out_lap_after_a_stop_pays_a_warmup_penalty_but_race_start_does_not()
    {
        var track = Track("monza");
        var conditions = RaceConditions.ForTrack(track);
        var model = new DegradationModel();
        var c = _db.Compound("C4");
        Assert.Equal(0, model.SimulateLap(track, c, conditions, 1, 1, 0).WarmupPenalty);
        Assert.True(model.SimulateLap(track, c, conditions, 20, 1, 0).WarmupPenalty > 0);
    }

    [Fact]
    public void Crossover_is_found_when_soft_falls_behind_hard()
    {
        var track = Track("bahrain");
        var conditions = new RaceConditions { TrackTemp = TemperatureProfile.Constant(40), AirTemp = TemperatureProfile.Constant(25) };
        var soft = _sim.Simulate(track, _db.Compound(track.Soft), conditions, 1, 40);
        var hard = _sim.Simulate(track, _db.Compound(track.Hard), conditions, 1, 40);
        var lap = StintSimulator.CrossoverLap(soft, hard);
        Assert.NotNull(lap);
        Assert.True(soft[lap.Value - 1].LapTime > hard[lap.Value - 1].LapTime);
    }
}
