using System.Globalization;
using TyreDeg.Core.Data;
using TyreDeg.Core.Export;
using TyreDeg.Core.Model;
using TyreDeg.Core.Simulation;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

try
{
    return Cli.Run(args);
}
catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or FormatException or InvalidDataException or IOException)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}

internal static class Cli
{
    private const string Usage = """
        Formula 1 Tyre Degradation Calculator

        Usage:
          tyredeg tracks
          tyredeg stint       --track <id> --compound <C1-C6|hard|medium|soft> [--laps N] [--start-lap N]
          tyredeg compare     --track <id> [--laps N]
          tyredeg strategy    --track <id> [--max-stops N] [--min-stint N] [--top N]
          tyredeg simulate    --track <id> --plan "C3:18,C2:39"
          tyredeg sensitivity --track <id>

        Common options:
          --temp-offset <C>        Shift track and air temperatures by this many degrees
          --track-temp <start:end> Override the track temperature at race start and finish, e.g. 45:38
          --air-temp <start:end>   Override the air temperature at race start and finish
          --fuel <kg>              Fuel at the start of the race (default 70)
          --csv <path>             Also write the results to a CSV file
          --tracks-file <path>     Use your own tracks.json
          --compounds-file <path>  Use your own compounds.json

        All tyre and track values are estimates for simulation, not official data.
        """;

    public static int Run(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            Console.WriteLine(Usage);
            return 0;
        }

        var command = args[0];
        var opts = ParseOptions(args.Skip(1).ToArray());
        var db = TyreDatabase.LoadFromFiles(opts.GetValueOrDefault("compounds-file"), opts.GetValueOrDefault("tracks-file"));

        switch (command)
        {
            case "tracks":
                Tracks(db);
                return 0;
            case "stint":
                Stint(db, opts);
                return 0;
            case "compare":
                Compare(db, opts);
                return 0;
            case "strategy":
                StrategyCmd(db, opts);
                return 0;
            case "simulate":
                Simulate(db, opts);
                return 0;
            case "sensitivity":
                Sensitivity(db, opts);
                return 0;
            default:
                Console.Error.WriteLine($"Unknown command '{command}'.\n");
                Console.WriteLine(Usage);
                return 1;
        }
    }

    private static void Tracks(TyreDatabase db)
    {
        Console.WriteLine($"{"Rd",-3} {"Id",-13} {"Grand Prix",-31} {"Laps",4} {"Pit",4} {"Sev",5} {"Track °C",9}  Compounds (H/M/S)");
        foreach (var t in db.Tracks)
        {
            Console.WriteLine($"{t.Round,-3} {t.Id,-13} {t.Name,-31} {t.Laps,4} {t.PitLoss,4:0} {t.Severity,5:0.00} {t.TrackTempStart,4:0}→{t.TrackTempEnd,-3:0}  {t.Hard}/{t.Medium}/{t.Soft}{(t.NightRace ? "  night" : "")}");
        }
    }

    private static void Stint(TyreDatabase db, Dictionary<string, string> opts)
    {
        var track = GetTrack(db, opts);
        var compound = db.Compound(ResolveCompound(track, Require(opts, "compound")));
        var startLap = GetInt(opts, "start-lap", 1);
        var laps = GetInt(opts, "laps", track.Laps - startLap + 1);
        var conditions = GetConditions(track, opts);

        var stint = new StintSimulator().Simulate(track, compound, conditions, startLap, laps);
        Console.WriteLine($"{track.Name} – {compound.Id} ({track.RoleOf(compound.Id)?.ToString() ?? "not nominated"}), {laps} laps from lap {startLap}");
        Console.WriteLine($"{"Lap",4} {"Stint",5} {"Lap time",9} {"Wear",6} {"Trk °C",7} {"Fuel",6}  State");
        foreach (var l in stint)
            Console.WriteLine($"{l.RaceLap,4} {l.StintLap,5} {FormatLap(l.LapTime),9} {l.Wear,6:P0} {l.TrackTemp,7:0.0} {l.FuelKg,6:0.0}  {l.Thermal}{(l.Wear > 1 ? "  CLIFF" : "")}");

        var cliff = StintSimulator.CliffLap(stint);
        Console.WriteLine();
        Console.WriteLine($"Total {FormatRace(stint.Sum(l => l.LapTime))}, average {FormatLap(stint.Average(l => l.LapTime))}" +
                          (cliff is null ? ", no cliff reached." : $", cliff on stint lap {cliff}."));
        WriteCsv(opts, () => CsvExporter.Laps(stint));
    }

    private static void Compare(TyreDatabase db, Dictionary<string, string> opts)
    {
        var track = GetTrack(db, opts);
        var laps = GetInt(opts, "laps", track.Laps);
        var conditions = GetConditions(track, opts);
        var sim = new StintSimulator();
        var stints = track.NominatedCompounds
            .Select(id => (Id: id, Laps: sim.Simulate(track, db.Compound(id), conditions, 1, laps)))
            .ToList();

        Console.WriteLine($"{track.Name} – compound comparison from lap 1 ({laps} laps)");
        Console.WriteLine($"{"Lap",4} " + string.Join(" ", stints.Select(s => $"{s.Id + " " + track.RoleOf(s.Id),16}")));
        for (var i = 0; i < laps; i++)
            Console.WriteLine($"{i + 1,4} " + string.Join(" ", stints.Select(s => $"{FormatLap(s.Laps[i].LapTime) + (s.Laps[i].Wear > 1 ? "*" : " "),16}")));

        Console.WriteLine("\n* = past the cliff");
        foreach (var s in stints)
        {
            var cliff = StintSimulator.CliffLap(s.Laps);
            Console.WriteLine($"{s.Id}: cliff {(cliff is null ? "not reached" : $"on lap {cliff}")}, state at start {s.Laps[0].Thermal}");
        }
        for (var a = 0; a < stints.Count; a++)
            for (var b = a + 1; b < stints.Count; b++)
            {
                var x = StintSimulator.CrossoverLap(stints[a].Laps, stints[b].Laps);
                if (x is not null)
                    Console.WriteLine($"{stints[a].Id} and {stints[b].Id} cross over on lap {x}.");
            }
        WriteCsv(opts, () => CsvExporter.Laps(stints.SelectMany(s => s.Laps)));
    }

    private static void StrategyCmd(TyreDatabase db, Dictionary<string, string> opts)
    {
        var track = GetTrack(db, opts);
        var conditions = GetConditions(track, opts);
        var options = new StrategyOptions
        {
            MaxStops = GetInt(opts, "max-stops", 3),
            MinStintLaps = GetInt(opts, "min-stint", 5),
            Top = GetInt(opts, "top", 10),
        };
        var ranked = new StrategyOptimizer(db).Optimize(track, conditions, options);

        Console.WriteLine($"{track.Name} – {track.Laps} laps, pit loss {track.PitLoss:0.0}s, nominated {track.Hard}/{track.Medium}/{track.Soft}");
        Console.WriteLine($"{"#",3} {"Stops",5} {"Race time",12} {"Gap",8}  Strategy / pit windows");
        var rank = 1;
        foreach (var r in ranked)
        {
            Console.WriteLine($"{rank++,3} {r.Strategy.Stops,5} {FormatRace(r.TotalTime),12} {(r.GapToBest == 0 ? "–" : $"+{r.GapToBest:0.0}s"),8}  {r.Strategy.Describe(track)}");
            Console.WriteLine($"{"",32}pit " + string.Join(", ", r.PitWindows.Select(w => $"lap {w.OptimalLap} (window {w.EarliestLap}–{w.LatestLap})")));
        }
        WriteCsv(opts, () => CsvExporter.Strategies(ranked));
    }

    private static void Simulate(TyreDatabase db, Dictionary<string, string> opts)
    {
        var track = GetTrack(db, opts);
        var conditions = GetConditions(track, opts);
        var stints = Require(opts, "plan")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part =>
            {
                var bits = part.Split(':');
                if (bits.Length != 2) throw new FormatException($"Stint '{part}' should look like C3:20.");
                return new Stint(ResolveCompound(track, bits[0]), int.Parse(bits[1], CultureInfo.InvariantCulture));
            }).ToList();
        var result = new RaceSimulator(db).Simulate(track, new Strategy(stints), conditions);

        Console.WriteLine($"{track.Name} – {result.Strategy.Describe(track)}");
        Console.WriteLine($"{"Lap",4} {"Tyre",4} {"Lap time",9} {"Wear",6} {"Trk °C",7}");
        foreach (var l in result.Laps)
            Console.WriteLine($"{l.RaceLap,4} {l.Compound,4} {FormatLap(l.LapTime),9} {l.Wear,6:P0} {l.TrackTemp,7:0.0}{(l.PitLoss > 0 ? $"  PIT +{l.PitLoss:0.0}s" : "")}");
        Console.WriteLine($"\nRace time {FormatRace(result.TotalTime)}");
        WriteCsv(opts, () => CsvExporter.Laps(result.Laps));
    }

    private static void Sensitivity(TyreDatabase db, Dictionary<string, string> opts)
    {
        var track = GetTrack(db, opts);
        var rows = new SensitivityAnalyzer(db).Analyze(track, GetConditions(track, opts));
        Console.WriteLine($"{track.Name} – how the best strategy changes with temperature");
        Console.WriteLine($"{"Temp",6} {"Best race time",14}  {"Baseline plan loses",19}  Best strategy");
        foreach (var r in rows)
            Console.WriteLine($"{(r.TemperatureOffset >= 0 ? "+" : "")}{r.TemperatureOffset,4:0}°C {FormatRace(r.Best.TotalTime),14}  {(r.BaselineLoss < 0.05 ? "–" : $"{r.BaselineLoss:0.0}s"),19}  {r.Best.Strategy.Describe(track)}");
    }

    // ---- helpers ----

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var opts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--")) throw new ArgumentException($"Unexpected argument '{args[i]}'.");
            var key = args[i][2..];
            if (i + 1 >= args.Length || args[i + 1].StartsWith("--") && !double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                throw new ArgumentException($"Option --{key} needs a value.");
            opts[key] = args[++i];
        }
        return opts;
    }

    private static string Require(Dictionary<string, string> opts, string key) =>
        opts.TryGetValue(key, out var v) ? v : throw new ArgumentException($"Missing --{key}.");

    private static int GetInt(Dictionary<string, string> opts, string key, int fallback) =>
        opts.TryGetValue(key, out var v) ? int.Parse(v, CultureInfo.InvariantCulture) : fallback;

    private static double GetDouble(Dictionary<string, string> opts, string key, double fallback) =>
        opts.TryGetValue(key, out var v) ? double.Parse(v, CultureInfo.InvariantCulture) : fallback;

    private static Track GetTrack(TyreDatabase db, Dictionary<string, string> opts)
    {
        var id = Require(opts, "track");
        return db.TryGetTrack(id, out var t)
            ? t
            : throw new KeyNotFoundException($"Unknown track '{id}'. Run 'tyredeg tracks' to list them.");
    }

    private static string ResolveCompound(Track track, string value) => value.ToLowerInvariant() switch
    {
        "hard" or "h" => track.Hard,
        "medium" or "m" => track.Medium,
        "soft" or "s" => track.Soft,
        _ => value.ToUpperInvariant(),
    };

    private static RaceConditions GetConditions(Track track, Dictionary<string, string> opts)
    {
        var c = RaceConditions.ForTrack(track);
        if (opts.TryGetValue("track-temp", out var tt)) c = c with { TrackTemp = ParseProfile(tt) };
        if (opts.TryGetValue("air-temp", out var at)) c = c with { AirTemp = ParseProfile(at) };
        c = c with { StartFuelKg = GetDouble(opts, "fuel", c.StartFuelKg) };
        return c.WithTemperatureOffset(GetDouble(opts, "temp-offset", 0));
    }

    private static TemperatureProfile ParseProfile(string value)
    {
        var parts = value.Split(':').Select(p => double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        return parts.Length switch
        {
            1 => TemperatureProfile.Constant(parts[0]),
            2 => TemperatureProfile.Linear(parts[0], parts[1]),
            _ => new TemperatureProfile(parts.Select((t, i) => new TemperaturePoint(i / (double)(parts.Length - 1), t))),
        };
    }

    private static void WriteCsv(Dictionary<string, string> opts, Func<string> csv)
    {
        if (!opts.TryGetValue("csv", out var path)) return;
        File.WriteAllText(path, csv());
        Console.WriteLine($"\nWrote {path}");
    }

    private static string FormatLap(double seconds) => TimeSpan.FromSeconds(seconds).ToString(@"m\:ss\.fff");

    private static string FormatRace(double seconds) => TimeSpan.FromSeconds(seconds).ToString(@"h\:mm\:ss\.f");
}
