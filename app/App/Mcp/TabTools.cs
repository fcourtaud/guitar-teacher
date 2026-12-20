using System.ComponentModel;
using System.Text;
using Avalonia.Threading;
using GuitarTeacher.App.Services;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Import;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace GuitarTeacher.App.Mcp;

/// <summary>Runs work on the UI thread (the editor's view model lives there).</summary>
public interface IUiInvoker
{
    Task<T> InvokeAsync<T>(Func<Task<T>> action);
}

public sealed class AvaloniaUiInvoker : IUiInvoker
{
    public Task<T> InvokeAsync<T>(Func<Task<T>> action) => Dispatcher.UIThread.InvokeAsync(action);
}

/// <summary>
/// Lot 12: the MCP tools. No editing logic here: each tool calls the editor's own operations
/// (<see cref="ImportViewModel"/>, <see cref="TabEditor"/>) on the UI thread, so an edit goes through
/// the undo history and shows at once, exactly as typed by hand.
/// </summary>
[McpServerToolType]
public sealed class TabTools(ImportViewModel editor, IUiInvoker ui, Action? showEditor = null)
{
    [McpServerTool(Name = "get_tab_info", ReadOnly = true, Title = "Infos de la tablature")]
    [Description("La tablature ouverte dans l'éditeur de Guitar Teacher : titre, tempo, signature, accordage, capo, nombre de mesures, sections, fichier, problèmes détectés. À appeler en premier.")]
    public Task<TabInfoResult> GetTabInfo() => Run(() =>
    {
        string text = editor.CurrentText();
        var document = TabDocument.Load(text);
        var issues = TabValidator.Check(document);
        return Task.FromResult(new TabInfoResult(document.Info(), editor.TexPath ?? "", issues.Select(i => i.ToString()).ToList()));
    });

    [McpServerTool(Name = "get_measures", ReadOnly = true, Title = "Lire des mesures")]
    [Description("Les mesures from à to (numérotées à partir de 1, comme à l'écran) : pour chacune, son alphaTex (une ligne) et sa structure (temps > notes avec corde, case, durée, effets). Lire les mesures avant de les modifier.")]
    public Task<MeasuresResult> GetMeasures(
        [Description("Première mesure (à partir de 1)")] int from,
        [Description("Dernière mesure (incluse)")] int to) => Run(() =>
    {
        var document = TabDocument.Load(editor.CurrentText());
        return Task.FromResult(new MeasuresResult(document.Measures(from, to)));
    });

    [McpServerTool(Name = "render_measures", ReadOnly = true, Title = "Voir des mesures")]
    [Description("Image PNG des mesures from à to, telles que l'appli les dessine (portée et tablature) : pour vérifier visuellement une correction, ou comparer à la partition du professeur.")]
    public Task<IEnumerable<ContentBlock>> RenderMeasures(
        [Description("Première mesure (à partir de 1)")] int from,
        [Description("Dernière mesure (incluse)")] int to,
        [Description("Largeur de l'image en pixels (400 à 2000)")] int width = 1100) => Run(async () =>
    {
        string text = editor.CurrentText();
        var png = await Task.Run(() =>
        {
            var document = TabDocument.Load(text);
            document.RequireMeasure(from);
            document.RequireMeasure(to);
            if (to < from)
                throw new TabEditException($"Intervalle vide : de la mesure {from} à la mesure {to}.");
            return TabImage.RenderPng(document.Score, 0, from, to - from + 1, Math.Clamp(width, 400, 2000));
        });
        return (IEnumerable<ContentBlock>)
        [
            new TextContentBlock { Text = $"Mesures {from} à {to}." },
            ImageContentBlock.FromBytes(png, "image/png"),
        ];
    });

    [McpServerTool(Name = "set_note", Destructive = false, Title = "Placer une note")]
    [Description("Met une note sur une corde à un temps existant d'une mesure : si la corde sonne déjà à ce temps, sa case change ; sinon la note s'ajoute (un silence devient une note). Le temps se désigne par sa position (beat_position : 1, 2, 2.5 pour « et du 2 »…) ou par son numéro (beat_index). Pour changer le rythme, utiliser replace_measures. Rend le diff avant/après.")]
    public Task<string> SetNote(
        [Description("Numéro de mesure (à partir de 1)")] int measure,
        [Description("Corde : 1 = mi aigu … 6 = mi grave")] int @string,
        [Description("Case : 0 (à vide) à 24")] int fret,
        [Description("Position du temps dans la mesure, dans l'unité de la signature : 1 = premier temps, 2.5 = « et du 2 »")] double? beat_position = null,
        [Description("Ou : numéro du temps noté dans la mesure (à partir de 1), comme dans get_measures")] int? beat_index = null) =>
        Edit(text => TabEditor.SetNote(text, measure, beat_position, beat_index, @string, fret));

    [McpServerTool(Name = "replace_measures", Destructive = true, Title = "Réécrire des mesures")]
    [Description("Remplace les mesures from à to par les mesures écrites en alphaTex (séparées par |), en nombre quelconque : la tablature s'allonge ou raccourcit. to = from - 1 insère avant la mesure from ; from = nombre de mesures + 1 ajoute à la fin. Chaque mesure doit remplir sa signature, sinon rien n'est appliqué. Pour décrire une partition entière : new_tab puis replace_measures(1, 1, toutes les mesures). Voir la resource « conventions » pour la syntaxe.")]
    public Task<string> ReplaceMeasures(
        [Description("Première mesure remplacée (à partir de 1)")] int from,
        [Description("Dernière mesure remplacée (incluse)")] int to,
        [Description("Les nouvelles mesures en alphaTex, par exemple « :4 0.6 2.6 3.6 0.5 | :2 (0.6 2.5 2.4) r »")] string alphatex) =>
        Edit(text => TabEditor.ReplaceMeasures(text, from, to, alphatex));

    [McpServerTool(Name = "write_measures_from_notes", Destructive = true, Title = "Écrire des mesures depuis des notes")]
    [Description("Pour une partition sans tablature (notation classique) : remplace les mesures from à to par des mesures au format « notes ». C'est l'alphaTex de replace_measures, mais chaque note est donnée par sa hauteur telle qu'écrite en clé de sol (C4, F#4, Bb3 ; armure et altérations appliquées), avec si besoin, entre accolades après la note : s5 (corde cerclée), f3 (doigt de la main gauche, f0 pour un 0), p5 (« Case 5 »), tie (liaison de prolongation). L'appli choisit la corde et la case de chaque note (première position et cordes à vide d'abord, en respectant les indications ; la guitare sonne une octave plus bas que l'écrit), selon l'accordage et le capo de la tablature, puis écrit comme replace_measures. Voir la resource « conventions ». Rend le diff : relire le doigté obtenu.")]
    public Task<string> WriteMeasuresFromNotes(
        [Description("Première mesure remplacée (à partir de 1)")] int from,
        [Description("Dernière mesure remplacée (incluse)")] int to,
        [Description("Les nouvelles mesures au format « notes », par exemple « :4 (C4{lr s5 f3} G4) A4{f2} B4 | :2 (E3 B3 G4){d} »")] string notes) =>
        Edit(text =>
        {
            var staff = TabDocument.Load(text).Staff;
            string alphaTex;
            try
            {
                alphaTex = NotesText.ToAlphaTex(notes, staff.Tuning.Select(m => (int)m).ToList(), (int)staff.Capo);
            }
            catch (NotesTextException ex)
            {
                throw new TabEditException(ex.Message);
            }
            return TabEditor.ReplaceMeasures(text, from, to, alphaTex);
        });

    [McpServerTool(Name = "set_chord", Destructive = false, Title = "Schéma d'accord")]
    [Description("Change le schéma d'un accord de la grille en haut de la partition (ou l'ajoute si ce nom n'existe pas). get_tab_info liste les accords définis. Le nom est celui écrit sur les temps ({ch \"Em\"}). Rend le diff.")]
    public Task<string> SetChord(
        [Description("Nom de l'accord, par exemple « Em »")] string name,
        [Description("Une case par corde, de la corde 1 (mi aigu) à la 6 (mi grave), « x » pour une corde non jouée : « 0 0 0 2 2 0 » pour Em ouvert")] string frets,
        [Description("Première case montrée par le schéma (facultatif : 1 pour un accord ouvert, sinon la case la plus basse)")] int? first_fret = null) =>
        Edit(text => TabHeader.SetChord(text, name, frets, first_fret));

    [McpServerTool(Name = "set_metadata", Destructive = false, Title = "Réglages de la tablature")]
    [Description("Change le titre, l'artiste, le tempo de départ, le capo ou l'accordage de la tablature. Seuls les paramètres donnés changent. Changer l'accordage garde les cases : les notes jouées changent. Rend le diff.")]
    public Task<string> SetMetadata(
        [Description("Titre")] string? title = null,
        [Description("Artiste (vide pour l'enlever)")] string? artist = null,
        [Description("Tempo de départ, en noires par minute")] double? tempo = null,
        [Description("Case du capo (0 : pas de capo)")] int? capo = null,
        [Description("Accordage : standard, drop D, un demi-ton plus bas, open G…, ou les notes de la corde 1 à la 6 (« E4 B3 G3 D3 A2 D2 »)")] string? tuning = null) =>
        Edit(text => TabHeader.SetMetadata(text, title, artist, tempo, capo, tuning));

    [McpServerTool(Name = "undo", Destructive = false, Title = "Annuler")]
    [Description("Annule la dernière modification de la tablature (faite par commande ou à la main dans l'éditeur). Rend le diff.")]
    public Task<string> Undo() => Run(async () =>
    {
        var result = await editor.UndoEditAsync();
        showEditor?.Invoke();
        return result is null ? "Rien à annuler." : Describe(result);
    });

    [McpServerTool(Name = "redo", Destructive = false, Title = "Rétablir")]
    [Description("Refait la dernière modification annulée. Rend le diff.")]
    public Task<string> Redo() => Run(async () =>
    {
        var result = await editor.RedoEditAsync();
        showEditor?.Invoke();
        return result is null ? "Rien à rétablir." : Describe(result);
    });

    [McpServerTool(Name = "validate", ReadOnly = true, Title = "Vérifier")]
    [Description("Vérifie toute la tablature sans rien modifier : texte lisible par alphaTab, chaque mesure remplit sa signature, cases 0 à 24, cordes existantes.")]
    public Task<string> Validate() => Run(() =>
    {
        TabDocument document;
        try
        {
            document = TabDocument.Load(editor.CurrentText());
        }
        catch (TabEditException ex)
        {
            return Task.FromResult("Illisible : " + ex.Message);
        }
        var issues = TabValidator.Check(document);
        return Task.FromResult(issues.Count == 0
            ? $"Aucun problème : {document.MeasureCount} mesures."
            : $"{issues.Count} problème(s) :\n" + string.Join('\n', issues));
    });

    [McpServerTool(Name = "new_tab", Destructive = false, Title = "Nouvelle tablature")]
    [Description("Crée une nouvelle tablature (fichier .tex dans le dossier « partitions » de l'appli) et l'ouvre dans l'éditeur, à la place de la tablature ouverte (refusé si celle-ci a des modifications non enregistrées). Sans « measures », une mesure de silences, à remplacer par replace_measures.")]
    public Task<string> NewTab(
        [Description("Titre")] string title,
        [Description("Tempo en noires par minute")] double tempo = 90,
        [Description("Signature : 4/4, 3/4, 6/8…")] string time_signature = "4/4",
        [Description("Accordage : standard, drop D, un demi-ton plus bas, open G, open D, DADGAD…, ou les notes de la corde 1 à la 6 (« E4 B3 G3 D3 A2 D2 »)")] string tuning = "standard",
        [Description("Artiste (facultatif)")] string? artist = null,
        [Description("Les mesures en alphaTex (facultatif)")] string? measures = null) => Run(async () =>
    {
        string text = await Task.Run(() => TabEditor.NewTab(title, artist, tempo, time_signature, tuning, measures));
        string path = await editor.CreateTabAsync(title, text);
        showEditor?.Invoke();
        int count = TabDocument.Load(text).MeasureCount;
        return $"Tablature créée et ouverte dans l'éditeur : {path} ({count} mesure(s), enregistrée).\n{text}";
    });

    [McpServerTool(Name = "save", Destructive = false, Title = "Enregistrer")]
    [Description("Enregistre la tablature de l'éditeur dans son fichier .tex. Les modifications ne sont pas enregistrées sans cet appel.")]
    public Task<string> Save() => Run(async () => $"Enregistré : {await editor.SaveForCommandAsync()}");

    // Lot 16: a teacher's PDF becomes a library song without any API key in the app: the Claude
    // connected to this server reads the pages itself, then writes the tablature with the tools above.

    [McpServerTool(Name = "read_pdf", ReadOnly = true, Title = "Lire une page de PDF")]
    [Description("Une page d'une partition PDF (ou une photo PNG/JPEG) du disque, en image, avec le nombre de pages : pour la transcrire en tablature (new_tab, replace_measures), puis comparer avec render_measures. Une page par appel.")]
    public async Task<IEnumerable<ContentBlock>> ReadPdf(
        [Description("Chemin complet du fichier sur le PC (.pdf, .png, .jpg), par exemple « C:\\Users\\…\\Documents\\partition.pdf »")] string path,
        [Description("Numéro de la page (à partir de 1)")] int page = 1,
        [Description("Largeur de l'image en pixels (800 à 2400) : plus large pour une page dense")] int width = 1600)
    {
        string full;
        try
        {
            full = Path.GetFullPath(path.Trim().Trim('"'));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new McpException($"Chemin illisible : {path}");
        }
        string extension = Path.GetExtension(full).ToLowerInvariant();
        if (extension is not (".pdf" or ".png" or ".jpg" or ".jpeg"))
            throw new McpException($"Format non pris en charge ({extension}) : un PDF, ou une photo PNG ou JPEG.");
        if (!File.Exists(full))
            throw new McpException($"Fichier introuvable : {full}");
        try
        {
            var (png, count) = await PdfPages.RenderPagePngAsync(full, page, (uint)Math.Clamp(width, 800, 2400));
            string mime = extension is ".jpg" or ".jpeg" ? "image/jpeg" : "image/png";
            return
            [
                new TextContentBlock { Text = $"{Path.GetFileName(full)} : page {page} sur {count}." },
                ImageContentBlock.FromBytes(png, mime),
            ];
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new McpException($"Page {page} hors du fichier : {ex.Message.Split(" (")[0]}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            throw new McpException($"Lecture impossible : {ex.Message}");
        }
    }

    [McpServerTool(Name = "add_to_library", Destructive = false, Title = "Ajouter à la bibliothèque")]
    [Description("Enregistre la tablature de l'éditeur, l'ajoute à la bibliothèque de l'appli et l'ouvre dans l'écran Morceau, prête à jouer (comme le bouton « Jouer ce morceau »). Appeler validate avant : une tablature illisible est refusée. Facultatif : des étiquettes, et un recueil (créé s'il n'existe pas) avec la place du morceau, par exemple le n° 7 d'une méthode.")]
    public Task<string> AddToLibrary(
        [Description("Étiquettes à donner au morceau (facultatif), par exemple [\"prof\", \"arpèges\"]")] string[]? tags = null,
        [Description("Recueil où ranger le morceau (facultatif), par exemple « Ma méthode »")] string? collection = null,
        [Description("Sa place dans le recueil, à partir de 1 (facultatif ; sans : à la fin)")] int? position = null) => Run(async () =>
    {
        string path = await editor.PlayForCommandAsync();
        string title = TabDocument.Load(editor.CurrentText()).Info().Title;
        string answer = $"« {title} » est enregistré ({path}), ajouté à la bibliothèque et ouvert dans l'écran Morceau.";
        return answer + LibraryTools.Place(Shelves, path, tags, collection, position, LibraryChanged);
    });

    /// <summary>Lot 25: the library's tags and collections, where add_to_library can put the song.</summary>
    public GuitarTeacher.Core.History.ILibraryShelves? Shelves { get; init; }

    /// <summary>Lot 25: raised after add_to_library changed tags or collections (the library screen shows them).</summary>
    public Action? LibraryChanged { get; init; }

    private Task<string> Edit(Func<string, TabEditResult> edit) => Run(async () =>
    {
        var result = await editor.ApplyEditAsync(edit);
        showEditor?.Invoke();
        return Describe(result) + "Non enregistré : appeler save pour écrire le fichier.\n";
    });

    private static string Describe(TabEditResult result)
    {
        var text = new StringBuilder();
        text.Append(result.Summary).Append('\n').Append(result.Diff);
        if (result.OtherIssues.Count > 0)
        {
            text.Append("Problèmes ailleurs dans la tablature (déjà présents, non bloquants) :\n");
            foreach (var issue in result.OtherIssues)
                text.Append("  ").Append(issue).Append('\n');
        }
        return text.ToString();
    }

    // Every tool runs on the UI thread; a refused edit becomes an MCP error with its reason.
    private async Task<T> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return await ui.InvokeAsync(action);
        }
        catch (TabEditException ex)
        {
            throw new McpException(ex.Message);
        }
    }
}

public sealed record TabInfoResult(TabInfo Tab, string File, IReadOnlyList<string> Problems);

public sealed record MeasuresResult(IReadOnlyList<MeasureView> Measures);
