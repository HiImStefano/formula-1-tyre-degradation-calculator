using System.Text.Json;
using TyreDeg.Core.Model;

namespace TyreDeg.Core.Data;

/// <summary>Compounds and tracks used by the simulator, loaded from JSON.</summary>
public sealed class TyreDatabase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, Compound> _compounds;

    public TyreDatabase(IEnumerable<Compound> compounds, IEnumerable<Track> tracks)
    {
        _compounds = compounds.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
        Tracks = tracks.OrderBy(t => t.Round).ToList();

        foreach (var track in Tracks)
            foreach (var id in track.NominatedCompounds)
                if (!_compounds.ContainsKey(id))
                    throw new InvalidDataException($"Track '{track.Id}' nominates unknown compound '{id}'.");
    }

    public IReadOnlyCollection<Compound> Compounds => _compounds.Values;
    public IReadOnlyList<Track> Tracks { get; }

    public Compound Compound(string id) =>
        _compounds.TryGetValue(id, out var c) ? c : throw new KeyNotFoundException($"Unknown compound '{id}'.");

    public Track Track(string id) =>
        Tracks.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase))
        ?? throw new KeyNotFoundException($"Unknown track '{id}'.");

    /// <summary>Finds a track by id, or else by circuit, Grand Prix or country name (e.g. "silverstone", "Spa").</summary>
    public bool TryGetTrack(string query, out Track track)
    {
        static string Norm(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        var q = Norm(query);
        track = Tracks.FirstOrDefault(t => Norm(t.Id) == q)
            ?? Tracks.FirstOrDefault(t => Norm(t.Circuit).Contains(q) || Norm(t.Name).Contains(q))
            ?? Tracks.FirstOrDefault(t => Norm(t.Country) == q)!;
        return q.Length > 0 && track is not null;
    }

    /// <summary>Loads the data embedded in this assembly. Each call returns independent copies.</summary>
    public static TyreDatabase LoadDefault()
    {
        var asm = typeof(TyreDatabase).Assembly;
        using var c = asm.GetManifestResourceStream("TyreDeg.Core.Data.compounds.json")!;
        using var t = asm.GetManifestResourceStream("TyreDeg.Core.Data.tracks.json")!;
        return Load(c, t);
    }

    /// <summary>Loads data from JSON files; either path may be null to use the embedded default.</summary>
    public static TyreDatabase LoadFromFiles(string? compoundsPath, string? tracksPath)
    {
        var asm = typeof(TyreDatabase).Assembly;
        using var c = compoundsPath is null
            ? asm.GetManifestResourceStream("TyreDeg.Core.Data.compounds.json")!
            : File.OpenRead(compoundsPath);
        using var t = tracksPath is null
            ? asm.GetManifestResourceStream("TyreDeg.Core.Data.tracks.json")!
            : File.OpenRead(tracksPath);
        return Load(c, t);
    }

    public static TyreDatabase Load(Stream compoundsJson, Stream tracksJson)
    {
        var compounds = JsonSerializer.Deserialize<CompoundFile>(compoundsJson, JsonOptions)?.Compounds
            ?? throw new InvalidDataException("compounds.json is empty.");
        var tracks = JsonSerializer.Deserialize<TrackFile>(tracksJson, JsonOptions)?.Tracks
            ?? throw new InvalidDataException("tracks.json is empty.");
        return new TyreDatabase(compounds, tracks);
    }

    private sealed record CompoundFile(List<Compound> Compounds);
    private sealed record TrackFile(List<Track> Tracks);
}
