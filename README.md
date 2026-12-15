# Formula 1 Tyre Degradation Calculator

A C# simulator for Formula 1 tyre degradation and race strategy on the current calendar.
It models how each Pirelli compound (C1–C6) wears lap by lap at each circuit, with track
temperature that changes during the race, and finds the fastest 1-, 2- and 3-stop strategies.

> **All tyre and track values are estimates for simulation, not official Pirelli, FIA or team data.**
> They live in two editable JSON files, so you can tune them or update the calendar.

## What's in the repository

| Project | What it is |
| --- | --- |
| `src/TyreDeg.Core` | The simulation engine: degradation model, stint and race simulation, strategy optimiser, temperature sensitivity, CSV export. Track and compound data are embedded from `src/TyreDeg.Core/Data/*.json`. |
| `src/TyreDeg.Web` | Blazor WebAssembly app: stint simulator, compound comparison, strategy planner and a track data editor. Runs entirely in the browser. |
| `src/TyreDeg.Cli` | Console tool for quick runs and CSV export. |
| `tests/TyreDeg.Core.Tests` | xUnit tests for the model, the rules and the optimiser. |

## Running it

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```bash
# Web app (then open the URL it prints)
dotnet run --project src/TyreDeg.Web

# Tests
dotnet test

# Console tool
dotnet run --project src/TyreDeg.Cli -- tracks
dotnet run --project src/TyreDeg.Cli -- stint --track bahrain --compound soft --laps 25
dotnet run --project src/TyreDeg.Cli -- compare --track silverstone
dotnet run --project src/TyreDeg.Cli -- strategy --track monza --top 5 --csv monza.csv
dotnet run --project src/TyreDeg.Cli -- simulate --track hungary --plan "C3:24,C3:26,C4:20"
dotnet run --project src/TyreDeg.Cli -- sensitivity --track miami
```

Weather options for every console command:

- `--temp-offset 5` runs the whole race 5 °C hotter.
- `--track-temp 45:38` sets the track temperature at the start and the finish. Give more values for a custom curve, e.g. `40:46:35`.
- `--air-temp 22:20` sets the air temperature the same way.
- `--fuel 70` sets the starting fuel load in kg.

## How the model works

Each lap is simulated on its own:

```
lap time = base lap time
         + compound pace offset            (softer = faster when new)
         + wear penalty                    (grows with wear; much faster past the cliff)
         + thermal penalty                 (track outside the compound's operating window)
         + out-lap warm-up                 (first lap after a stop; worse in cold air)
         + fuel weight                     (car gets lighter as fuel burns)
```

- **Wear per lap** depends on the circuit's severity (abrasiveness, lateral load, traction demand),
  the compound's life, temperature and fuel load. Wear of 100% is the cliff. After it, lap time drops off quickly.
- **Temperature** moves lap by lap from the race-start value to the finish value. This captures, for example,
  night races cooling down. Above a compound's window the tyre overheats and wears faster. Below it the tyre grains
  and loses grip.
- **Strategy optimiser:** for every compound sequence of 1–3 stops using the nominated compounds,
  it finds the best stint lengths with dynamic programming. It enforces the rule that at least two
  different dry compounds must be used, adds the pit-lane loss for each stop, ranks the results and
  gives a pit window for each stop. It assumes every stint starts on a new set.
- **Sensitivity** re-optimises the race 10 °C and 5 °C colder and hotter, and shows how much the chosen
  plan would lose if the weather turns out different.

The tuning constants are in `ModelSettings` (`src/TyreDeg.Core/Simulation/DegradationModel.cs`).

## Data

- `src/TyreDeg.Core/Data/tracks.json`: the 24-round calendar, with laps, reference lap time, pit loss,
  severity ratings (1–5, where 3 is average), start and finish temperatures, and the nominated hard, medium
  and soft compounds.
- `src/TyreDeg.Core/Data/compounds.json`: C1–C6 pace, life, degradation, operating window and warm-up.

The console tool can load your own copies with `--tracks-file` and `--compounds-file`. In the web app,
the **Track data** page edits values in the browser.

## Deployment

`.github/workflows/ci.yml` builds and tests every push and pull request. On `main` it also publishes the
web app to GitHub Pages. To turn that on, open the repository's **Settings → Pages** and set
**Source** to **GitHub Actions**.

## Roadmap (phase 2)

- Shared Monte Carlo engine.
- Safety cars, which make pit stops cheaper.
- Rain: intermediate and wet tyres, track wetness that changes lap by lap, crossover points, and forecasts
  with probabilities. Strategies would be ranked by how well they hold up across outcomes.
