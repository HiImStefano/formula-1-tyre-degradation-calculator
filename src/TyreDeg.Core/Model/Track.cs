namespace TyreDeg.Core.Model;

/// <summary>Role of a compound in a race weekend allocation.</summary>
public enum TyreRole
{
    Hard,
    Medium,
    Soft,
}

/// <summary>
/// A circuit on the calendar plus its tyre-relevant characteristics.
/// Severity ratings are on a 1–5 scale where 3 is an average circuit.
/// All values are estimates and can be edited.
/// </summary>
public sealed class Track
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string Circuit { get; set; }
    public required string Country { get; set; }

    /// <summary>Position in the calendar (1-based).</summary>
    public int Round { get; set; }

    public int Laps { get; set; }

    /// <summary>Reference lap time in seconds for a fresh C1 tyre with zero fuel.</summary>
    public double BaseLapTime { get; set; }

    /// <summary>Total time lost by making a pit stop (pit lane + stationary), in seconds.</summary>
    public double PitLoss { get; set; }

    /// <summary>Surface abrasiveness, 1–5.</summary>
    public double Abrasiveness { get; set; }

    /// <summary>Lateral (cornering) load on the tyres, 1–5.</summary>
    public double LateralLoad { get; set; }

    /// <summary>Traction / braking demand, 1–5.</summary>
    public double TractionDemand { get; set; }

    public double TrackTempStart { get; set; }
    public double TrackTempEnd { get; set; }
    public double AirTempStart { get; set; }
    public double AirTempEnd { get; set; }
    public bool NightRace { get; set; }

    /// <summary>Compound nominated as the hard, e.g. "C1".</summary>
    public required string Hard { get; set; }
    public required string Medium { get; set; }
    public required string Soft { get; set; }

    /// <summary>Combined wear severity. 1.0 = average circuit (all ratings 3).</summary>
    public double Severity => (0.5 * Abrasiveness + 0.3 * LateralLoad + 0.2 * TractionDemand) / 3.0;

    public string CompoundFor(TyreRole role) => role switch
    {
        TyreRole.Hard => Hard,
        TyreRole.Medium => Medium,
        TyreRole.Soft => Soft,
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    /// <summary>The three nominated compounds, hard → soft.</summary>
    public IReadOnlyList<string> NominatedCompounds => [Hard, Medium, Soft];

    public TyreRole? RoleOf(string compoundId) =>
        compoundId == Hard ? TyreRole.Hard
        : compoundId == Medium ? TyreRole.Medium
        : compoundId == Soft ? TyreRole.Soft
        : null;

    public Track Clone() => (Track)MemberwiseClone();
}
