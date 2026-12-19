namespace GuitarTeacher.Core.Audio;

/// <summary>Converts linear peaks into a meter position, with a fall-back so short peaks stay visible.</summary>
public sealed class LevelDisplay
{
    public const double FloorDb = -60.0;

    /// <summary>Displayed level in dBFS, between <see cref="FloorDb"/> and 0.</summary>
    public double Db { get; private set; } = FloorDb;

    /// <summary>Meter position between 0 (floor) and 1 (0 dBFS).</summary>
    public double Fraction => (Db - FloorDb) / -FloorDb;

    /// <summary>Feeds a new linear peak (0..1). The display falls at most <paramref name="fallDbPerUpdate"/> per call.</summary>
    public void Update(float linearPeak, double fallDbPerUpdate = 1.5)
    {
        double db = ToDb(linearPeak);
        Db = Math.Max(db, Math.Max(FloorDb, Db - fallDbPerUpdate));
    }

    public void Reset() => Db = FloorDb;

    public static double ToDb(float linear) =>
        linear <= 0 ? FloorDb : Math.Clamp(20.0 * Math.Log10(linear), FloorDb, 0.0);
}
