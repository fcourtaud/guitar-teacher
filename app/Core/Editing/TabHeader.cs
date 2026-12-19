namespace GuitarTeacher.Core.Editing;

/// <summary>
/// A chord diagram of the tablature: frets from string 1 (high E) to the lowest, "x" for a string not
/// played; <see cref="FirstFret"/> is the top fret of the diagram. <see cref="Used"/>: shown on a beat.
/// </summary>
public sealed record ChordView(string Name, string Frets, int FirstFret, bool Used);

/// <summary>
/// The edits of the tablature's header: chord diagrams, title, artist, tempo, capo, tuning. Like
/// <see cref="TabEditor"/>, each one rewrites the canonical text and checks alphaTab reads what was asked;
/// otherwise nothing is applied.
/// </summary>
public static class TabHeader
{
    public const int MaxCapo = 12;
    private const int DiagramFrets = 5;

    /// <summary>The chord diagrams defined in the header, in their order.</summary>
    public static IReadOnlyList<ChordView> Chords(CanonicalTab tab)
    {
        var chords = new List<ChordView>();
        foreach (string line in tab.Header)
            if (ReadChord(line) is { } chord)
            {
                string mark = "ch " + TabEditor.Quote(chord.Name);
                chords.Add(chord with { Used = tab.Bars.Any(b => b.Contains(mark, StringComparison.Ordinal)) });
            }
        return chords;
    }

    /// <summary>
    /// Defines a chord diagram, or changes it if the name exists. <paramref name="frets"/>: one value per
    /// string, from string 1 (high E) to the lowest ("0 0 0 2 2 0"), "x" for a string not played.
    /// Without <paramref name="firstFret"/>, an open-position diagram, or one starting at the lowest fret.
    /// </summary>
    public static TabEditResult SetChord(string text, string name, string frets, int? firstFret)
    {
        var before = TabDocument.Load(text);
        name = (name ?? "").Trim();
        if (name.Length == 0)
            throw new TabEditException("Il faut le nom de l'accord, tel qu'il est écrit sur les temps ({ch \"Em\"}).");

        int count = before.StringCount;
        var values = (frets ?? "").Split([' ', ',', ';', '-'], StringSplitOptions.RemoveEmptyEntries);
        string example = string.Join(' ', Enumerable.Repeat("0", count));
        if (values.Length != count)
            throw new TabEditException($"{values.Length} valeur(s) pour l'accord « {name} » : il en faut {count}, de la corde 1 (mi aigu) à la corde {count} (la plus grave), « x » pour une corde non jouée. Exemple : « {example} ».");
        var written = new List<string>();
        var fretted = new List<int>();
        foreach (string value in values)
        {
            if (value is "x" or "X")
            {
                written.Add("x");
                continue;
            }
            if (!int.TryParse(value, out int fret) || fret < 0 || fret > TabDocument.MaxFret)
                throw new TabEditException($"« {value} » dans l'accord « {name} » : une case de 0 à {TabDocument.MaxFret}, ou « x » pour une corde non jouée.");
            written.Add(fret.ToString());
            if (fret > 0)
                fretted.Add(fret);
        }

        int first = firstFret ?? (fretted.Count == 0 || fretted.Max() <= DiagramFrets - 1 ? 1 : fretted.Min());
        if (first < 1 || first > TabDocument.MaxFret)
            throw new TabEditException($"Première case du schéma {first} : entre 1 et {TabDocument.MaxFret}.");
        if (fretted.Any(f => f < first || f > first + DiagramFrets - 1))
            throw new TabEditException($"Les cases de l'accord « {name} » ({string.Join(' ', written)}) ne tiennent pas dans le schéma, qui montre les cases {first} à {first + DiagramFrets - 1} : changer first_fret.");

        var header = before.Canonical.Header.ToList();
        int index = header.FindIndex(l => ReadChord(l)?.Name == name);
        var old = index >= 0 ? ReadChord(header[index]) : null;

        // Other settings of the diagram (hidden name, no fingering…) are kept.
        var settings = new List<string>();
        if (index >= 0 && AlphaTexTokens.Split(header[index]) is { Count: > 2 } tokens && tokens[2].StartsWith('{'))
        {
            var inner = AlphaTexTokens.Inner(tokens[2]);
            for (int i = 0; i < inner.Count; i++)
            {
                if (inner[i].Equals("firstfret", StringComparison.OrdinalIgnoreCase))
                {
                    i++;
                    continue;
                }
                settings.Add(inner[i]);
            }
        }
        if (first != 1)
            settings.InsertRange(0, ["firstfret", first.ToString()]);
        string line = $"\\chord ({TabEditor.Quote(name)} {string.Join(' ', written)})"
                      + (settings.Count > 0 ? " {" + string.Join(' ', settings) + "}" : "");

        if (index >= 0)
            header[index] = line;
        else
        {
            int last = header.FindLastIndex(l => ReadChord(l) is not null);
            header.Insert(last >= 0 ? last + 1 : header.Count, line);
        }

        var after = TabEditor.Build(header, before.Canonical.Bars);
        var check = Chords(after.Canonical).FirstOrDefault(c => c.Name == name);
        if (check is null || check.Frets != string.Join(' ', written) || check.FirstFret != first)
            throw new TabEditException($"L'accord « {name} » n'a pas pu être écrit (rien n'a été appliqué).");

        string summary = old is null
            ? $"Accord « {name} » ajouté : {check.Frets}{FromFret(first)}."
            : $"Accord « {name} » : {old.Frets}{FromFret(old.FirstFret)} → {check.Frets}{FromFret(first)}.";
        if (!check.Used)
            summary += $" Il n'est sur aucun temps pour l'instant : l'ajouter avec {{ch {TabEditor.Quote(name)}}} après un temps (replace_measures).";
        return TabEditor.Result(before, after, summary, TabValidator.Check(after));
    }

    /// <summary>Changes the title, artist, starting tempo, capo or tuning (null: unchanged).</summary>
    public static TabEditResult SetMetadata(string text, string? title, string? artist, double? tempo, int? capo, string? tuning)
    {
        if (title is null && artist is null && tempo is null && capo is null && tuning is null)
            throw new TabEditException("Rien à changer : indiquer le titre, l'artiste, le tempo, le capo ou l'accordage.");
        var before = TabDocument.Load(text);
        var header = before.Canonical.Header.ToList();
        var bars = before.Canonical.Bars.ToList();
        var info = before.Info();
        var changes = new List<string>();

        if (title is not null)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new TabEditException("Le titre ne peut pas être vide.");
            SetLine(header, "title", $"\\title {TabEditor.Quote(title)}", atStart: true);
            changes.Add($"titre « {info.Title} » → « {title.Trim()} »");
        }
        if (artist is not null)
        {
            SetLine(header, "artist", string.IsNullOrWhiteSpace(artist) ? null : $"\\artist {TabEditor.Quote(artist)}", atStart: true);
            changes.Add($"artiste « {info.Artist} » → « {artist.Trim()} »");
        }
        if (capo is { } c)
        {
            if (c < 0 || c > MaxCapo)
                throw new TabEditException($"Capo {c} : entre 0 (pas de capo) et {MaxCapo}.");
            SetLine(header, "capo", c == 0 ? null : $"\\capo {c}", atStart: false);
            changes.Add($"capo {info.Capo} → {c}");
        }
        IReadOnlyList<int>? strings = null;
        if (tuning is not null)
        {
            strings = Tunings.Parse(tuning)
                ?? throw new TabEditException($"Accordage « {tuning} » non compris : {string.Join(", ", Tunings.Names)}, ou les notes de la corde 1 à la plus grave (« E4 B3 G3 D3 A2 D2 »).");
            if (strings.Count != before.StringCount)
                throw new TabEditException($"L'accordage « {tuning} » a {strings.Count} cordes, la tablature {before.StringCount} : changer le nombre de cordes n'est pas géré.");
            SetLine(header, "tuning", $"\\tuning {Tunings.AlphaTex(strings)}", atStart: false);
            changes.Add($"accordage {info.Tuning} → {Tunings.AlphaTex(strings)} (les cases ne changent pas : les notes jouées, si)");
        }
        if (tempo is { } t)
        {
            if (t < TabEditor.MinTempo || t > TabEditor.MaxTempo)
                throw new TabEditException($"Tempo {TabEditor.Format(t)} : entre {TabEditor.MinTempo} et {TabEditor.MaxTempo} noires par minute.");
            bars[0] = WithTempo(bars[0], t);
            changes.Add($"tempo {TabEditor.Format(info.Tempo)} → {TabEditor.Format(t)}");
        }

        var after = TabEditor.Build(header, bars);
        var now = after.Info();
        bool written = (title is null || now.Title == title.Trim())
                       && (artist is null || now.Artist == artist.Trim())
                       && (capo is null || now.Capo == capo)
                       && (tempo is null || Math.Abs(now.Tempo - tempo.Value) < 0.01)
                       && (strings is null || after.Staff.Tuning.Select(m => (int)m).SequenceEqual(strings));
        if (!written)
            throw new TabEditException("Le réglage n'a pas pu être écrit (rien n'a été appliqué).");
        string summary = char.ToUpperInvariant(changes[0][0]) + string.Join(" ; ", changes)[1..] + ".";
        return TabEditor.Result(before, after, summary, TabValidator.Check(after));
    }

    private static ChordView? ReadChord(string line)
    {
        var tokens = AlphaTexTokens.Split(line);
        if (tokens.Count < 2 || !tokens[0].Equals("\\chord", StringComparison.OrdinalIgnoreCase))
            return null;
        var values = tokens[1].StartsWith('(') && tokens[1].EndsWith(')')
            ? AlphaTexTokens.Split(tokens[1][1..^1])
            : tokens.Skip(1).TakeWhile(t => !t.StartsWith('{')).ToList();
        if (values.Count < 2)
            return null;
        string name = values[0].Length >= 2 && values[0][0] == '"' && values[0][^1] == '"'
            ? values[0][1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\")
            : values[0];
        int first = 1;
        if (tokens[^1].StartsWith('{'))
        {
            var inner = AlphaTexTokens.Inner(tokens[^1]);
            int i = inner.FindIndex(t => t.Equals("firstfret", StringComparison.OrdinalIgnoreCase));
            if (i >= 0 && i + 1 < inner.Count && int.TryParse(inner[i + 1], out int f))
                first = f;
        }
        return new ChordView(name, string.Join(' ', values.Skip(1)), first, false);
    }

    /// <summary>Replaces the header line of a tag, adds it (null: removes it).</summary>
    private static void SetLine(List<string> header, string tag, string? line, bool atStart)
    {
        int index = header.FindIndex(l => AlphaTexTokens.Split(l) is [var first, ..] && first.Equals("\\" + tag, StringComparison.OrdinalIgnoreCase));
        if (line is null)
        {
            if (index >= 0)
                header.RemoveAt(index);
            return;
        }
        if (index >= 0)
        {
            header[index] = line;
            return;
        }
        // Score settings come first; staff settings before the chords.
        int chords = header.FindIndex(l => ReadChord(l) is not null);
        header.Insert(atStart ? 0 : chords >= 0 ? chords : header.Count, line);
    }

    private static string WithTempo(string bar, double tempo)
    {
        var tokens = AlphaTexTokens.Split(bar);
        int i = tokens.FindIndex(t => t.Equals("\\tempo", StringComparison.OrdinalIgnoreCase));
        string value = TabEditor.Format(tempo);
        if (i < 0)
            return $"\\tempo {value} {bar}";
        if (i + 1 < tokens.Count)
            tokens[i + 1] = value;
        else
            tokens.Add(value);
        return string.Join(' ', tokens);
    }

    private static string FromFret(int first) => first == 1 ? "" : $" (schéma à partir de la case {first})";
}
