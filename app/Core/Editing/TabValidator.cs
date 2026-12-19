using System.Globalization;
using AlphaTab.Model;

namespace GuitarTeacher.Core.Editing;

/// <summary>A problem in a bar (numbered from 1), in plain words.</summary>
public sealed record TabIssue(int Measure, string Message)
{
    public override string ToString() => $"Mesure {Measure} : {Message}";
}

/// <summary>
/// What alphaTab accepts but a tablature should not have: bars whose notes do not fill the time
/// signature (alphaTab reads them anyway), frets beyond 24, strings the tuning does not have.
/// </summary>
public static class TabValidator
{
    public static IReadOnlyList<TabIssue> Check(TabDocument document, int? from = null, int? to = null)
    {
        var issues = new List<TabIssue>();
        int first = Math.Max(1, from ?? 1), last = Math.Min(document.MeasureCount, to ?? document.MeasureCount);
        for (int number = first; number <= last; number++)
        {
            var master = document.Score.MasterBars[number - 1];
            var bar = document.Staff.Bars[number - 1];
            CheckDuration(number, master, bar, issues);
            foreach (var beat in TabDocument.Beats(bar))
                foreach (var note in beat.Notes)
                {
                    int guitarString = document.StringCount - (int)note.String + 1;
                    if (note.Fret < 0 || note.Fret > TabDocument.MaxFret)
                        issues.Add(new TabIssue(number, $"case {note.Fret} sur la corde {guitarString} : les cases vont de 0 à {TabDocument.MaxFret}."));
                    if (guitarString < 1 || guitarString > document.StringCount)
                        issues.Add(new TabIssue(number, $"corde {guitarString} : la guitare a {document.StringCount} cordes (1 = mi aigu … {document.StringCount} = la plus grave)."));
                }
        }
        return issues;
    }

    private static void CheckDuration(int number, MasterBar master, Bar bar, List<TabIssue> issues)
    {
        if (master.IsAnacrusis)
            return; // a pickup bar is short on purpose
        double expected = TabDocument.BarTicks(master);
        double unit = TabDocument.BeatUnitTicks(master);
        var beats = TabDocument.Beats(bar);
        if (beats.Count == 0 || beats.All(b => b.IsEmpty))
        {
            issues.Add(new TabIssue(number, "mesure vide."));
            return;
        }
        double actual = beats.Sum(b => b.PlaybackDuration);
        if (Math.Abs(actual - expected) < 1)
            return;
        string have = Beats(actual / unit), want = Beats(expected / unit);
        string signature = TabDocument.Signature(master);
        issues.Add(actual < expected
            ? new TabIssue(number, $"incomplète : {have} au lieu de {want} ({signature}), il manque {Length(expected - actual)}.")
            : new TabIssue(number, $"trop longue : {have} au lieu de {want} ({signature}), {Length(actual - expected)} de trop."));
    }

    private static string Beats(double count) => count.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR")) + " temps";

    /// <summary>A length in ticks in note values: "une croche", "une noire pointée", "5 doubles croches".</summary>
    public static string Length(double ticks)
    {
        (double Ticks, string Name)[] values =
        [
            (3840, "une ronde"), (2880, "une blanche pointée"), (1920, "une blanche"), (1440, "une noire pointée"),
            (960, "une noire"), (720, "une croche pointée"), (480, "une croche"), (360, "une double croche pointée"),
            (240, "une double croche"), (120, "une triple croche"),
        ];
        foreach (var (t, name) in values)
            if (Math.Abs(ticks - t) < 1)
                return name;
        if (Math.Abs(ticks / 240 - Math.Round(ticks / 240)) < 0.01)
            return $"{Math.Round(ticks / 240)} doubles croches";
        if (Math.Abs(ticks / 320 - Math.Round(ticks / 320)) < 0.01)
            return $"{Math.Round(ticks / 320)} croches de triolet";
        return $"{(ticks / 960).ToString("0.##", CultureInfo.GetCultureInfo("fr-FR"))} noire(s)";
    }
}
