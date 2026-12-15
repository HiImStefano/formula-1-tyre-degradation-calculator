using TyreDeg.Core.Data;
using TyreDeg.Core.Model;
using TyreDeg.Core.Simulation;

namespace TyreDeg.Core.Tests;

public class StrategyTests
{
    private readonly TyreDatabase _db = TyreDatabase.LoadDefault();

    [Fact]
    public void One_compound_strategy_is_rejected()
    {
        var track = _db.Track("bahrain");
        var plan = new Strategy([new Stint("C2", 30), new Stint("C2", 27)]);
        Assert.False(StrategyRules.IsValid(plan, track, out var error));
        Assert.Contains("two different", error);
    }

    [Fact]
    public void No_stop_strategy_is_rejected()
    {
        var track = _db.Track("bahrain");
        Assert.False(StrategyRules.IsValid(new Strategy([new Stint("C2", 57)]), track, out _));
    }

    [Fact]
    public void Wrong_race_distance_is_rejected()
    {
        var track = _db.Track("bahrain");
        Assert.False(StrategyRules.IsValid(new Strategy([new Stint("C2", 20), new Stint("C3", 20)]), track, out _));
    }

    [Fact]
    public void Non_nominated_compound_is_rejected()
    {
        var track = _db.Track("bahrain");
        Assert.False(StrategyRules.IsValid(new Strategy([new Stint("C5", 20), new Stint("C3", 37)]), track, out _));
    }

    [Theory]
    [MemberData(nameof(AllTracks))]
    public void Every_optimised_strategy_follows_the_rules(string trackId)
    {
        var track = _db.Track(trackId);
        var ranked = new StrategyOptimizer(_db).Optimize(track, RaceConditions.ForTrack(track), new StrategyOptions { Top = 50 });
        Assert.NotEmpty(ranked);
        foreach (var r in ranked)
        {
            Assert.True(StrategyRules.IsValid(r.Strategy, track, out var error), error);
            Assert.All(r.Strategy.Stints, s => Assert.True(s.Laps >= 5));
            Assert.InRange(r.Strategy.Stops, 1, 3);
        }
        Assert.Equal(0, ranked[0].GapToBest);
        Assert.True(ranked.Zip(ranked.Skip(1)).All(p => p.First.TotalTime <= p.Second.TotalTime));
    }

    public static TheoryData<string> AllTracks()
    {
        var data = new TheoryData<string>();
        foreach (var t in TyreDatabase.LoadDefault().Tracks) data.Add(t.Id);
        return data;
    }

    [Fact]
    public void Optimiser_total_matches_a_full_race_simulation()
    {
        var track = _db.Track("barcelona");
        var conditions = RaceConditions.ForTrack(track);
        var best = new StrategyOptimizer(_db).Optimize(track, conditions)[0];
        var race = new RaceSimulator(_db).Simulate(track, best.Strategy, conditions);
        Assert.Equal(best.TotalTime, race.TotalTime, 6);
        Assert.Equal(best.Strategy.Stops, race.Laps.Count(l => l.PitLoss > 0));
    }

    [Fact]
    public void Optimiser_beats_or_matches_hand_written_plans()
    {
        var track = _db.Track("bahrain");
        var conditions = RaceConditions.ForTrack(track);
        var best = new StrategyOptimizer(_db).Optimize(track, conditions)[0];
        var race = new RaceSimulator(_db);
        Strategy[] plans =
        [
            new([new Stint("C3", 20), new Stint("C2", 37)]),
            new([new Stint("C2", 25), new Stint("C1", 32)]),
            new([new Stint("C3", 15), new Stint("C2", 20), new Stint("C3", 22)]),
        ];
        foreach (var plan in plans)
            Assert.True(best.TotalTime <= race.Simulate(track, plan, conditions).TotalTime + 1e-9, plan.ToString());
    }

    [Fact]
    public void Pit_windows_contain_the_optimal_lap()
    {
        var track = _db.Track("britain");
        var best = new StrategyOptimizer(_db).Optimize(track, RaceConditions.ForTrack(track))[0];
        Assert.Equal(best.Strategy.Stops, best.PitWindows.Count);
        Assert.Equal(best.Strategy.PitLaps, best.PitWindows.Select(w => w.OptimalLap));
        Assert.All(best.PitWindows, w => Assert.InRange(w.OptimalLap, w.EarliestLap, w.LatestLap));
    }

    [Fact]
    public void Higher_pit_loss_means_fewer_or_equal_stops()
    {
        var track = _db.Track("hungary").Clone();
        var conditions = RaceConditions.ForTrack(track);
        var optimizer = new StrategyOptimizer(_db);
        track.PitLoss = 10;
        var cheap = optimizer.Optimize(track, conditions)[0];
        track.PitLoss = 40;
        var expensive = optimizer.Optimize(track, conditions)[0];
        Assert.True(expensive.Strategy.Stops <= cheap.Strategy.Stops);
    }

    [Fact]
    public void Sensitivity_contains_a_zero_offset_row_with_no_loss()
    {
        var track = _db.Track("miami");
        var rows = new SensitivityAnalyzer(_db).Analyze(track, RaceConditions.ForTrack(track));
        Assert.Equal(SensitivityAnalyzer.DefaultOffsets.Length, rows.Count);
        var zero = rows.Single(r => r.TemperatureOffset == 0);
        Assert.Equal(0, zero.BaselineLoss, 6);
        Assert.All(rows, r => Assert.True(r.BaselineLoss >= -1e-9));
    }
}

public class TrackLookupTests
{
    private readonly TyreDatabase _db = TyreDatabase.LoadDefault();

    [Theory]
    [InlineData("britain", "britain")]
    [InlineData("Silverstone", "britain")]
    [InlineData("spa", "belgium")]
    [InlineData("las vegas", "las-vegas")]
    [InlineData("Abu Dhabi", "abu-dhabi")]
    public void Tracks_can_be_found_by_id_or_name(string query, string expectedId)
    {
        Assert.True(_db.TryGetTrack(query, out var t));
        Assert.Equal(expectedId, t.Id);
    }

    [Fact]
    public void Unknown_track_is_not_found() => Assert.False(_db.TryGetTrack("nurburgring", out _));
}
