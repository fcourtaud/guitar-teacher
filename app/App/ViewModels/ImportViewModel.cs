using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Editing;
using GuitarTeacher.Core.Import;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 10: import of the teacher's PDF. The sheet is converted to alphaTex by a vision model,
/// then corrected by hand side by side with the original before it is played.
/// </summary>
public partial class ImportViewModel : ViewModelBase
{
    private readonly Func<ITabTranscriber?> transcriberFactory;
    private readonly Func<string, Task<IReadOnlyList<Bitmap>>> pageLoader;
    private readonly Func<string, Task<IReadOnlyList<byte[]>>> pageImageLoader;
    private readonly TimeSpan checkDelay;
    private CancellationTokenSource? pendingCheck;
    private double renderedWidth;
    private readonly EditHistory history = new();

    /// <param name="transcriberFactory">The vision model, or null when it cannot be used (no API key).</param>
    /// <param name="pageLoader">Renders the sheet's pages (default: Windows' PDF renderer).</param>
    /// <param name="pageImageLoader">The pages as PNG for models that take pictures only (default: wide rendering by Windows).</param>
    public ImportViewModel(Func<ITabTranscriber?> transcriberFactory, Func<string, Task<IReadOnlyList<Bitmap>>>? pageLoader = null,
                           TimeSpan? checkDelay = null, Func<string, Task<IReadOnlyList<byte[]>>>? pageImageLoader = null,
                           string? newTabDirectory = null)
    {
        NewTabDirectory = newTabDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GuitarTeacher", "partitions");
        this.transcriberFactory = transcriberFactory;
        this.pageLoader = pageLoader ?? PdfPages.RenderAsync;
        // Wide enough for small fret numbers (Windows scales the width with the display setting).
        this.pageImageLoader = pageImageLoader ?? (path => PdfPages.RenderPngAsync(path, 2400));
        this.checkDelay = checkDelay ?? TimeSpan.FromMilliseconds(600);
    }

    /// <summary>Parameterless constructor for the XAML previewer.</summary>
    /// <summary>The « Modèle d'IA » screen: the service, key and model of the conversion.</summary>
    public event Action? AiSettingsRequested;

    [RelayCommand]
    private void OpenAiSettings() => AiSettingsRequested?.Invoke();

    public ImportViewModel() : this(() => null) { }

    /// <summary>Where tablatures created from scratch (new_tab) are written.</summary>
    public string NewTabDirectory { get; }

    /// <summary>Lot 12: how Claude can reach this editor (the MCP server's address), or why it cannot.</summary>
    [ObservableProperty] private string? remoteControl;

    /// <summary>Raised with the saved .tex file when the user wants to play it.</summary>
    public event Action<string>? PlayRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSource), nameof(SourceName), nameof(TexPath))]
    [NotifyCanExecuteChangedFor(nameof(ConvertCommand))]
    private string? sourcePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentPage), nameof(PageText), nameof(HasPages))]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
    private IReadOnlyList<Bitmap> pages = [];

    /// <summary>Lot 19: the original is shown one page at a time, fitted to its card (nothing scrolls).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentPage), nameof(PageText))]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
    private int pageIndex;

    public Bitmap? CurrentPage => PageIndex >= 0 && PageIndex < Pages.Count ? Pages[PageIndex] : null;

    /// <summary>« page 1 / 2 ».</summary>
    public string PageText => Pages.Count == 0 ? "" : $"page {PageIndex + 1} / {Pages.Count}";

    public bool HasPages => Pages.Count > 1;

    partial void OnPagesChanged(IReadOnlyList<Bitmap> value) => PageIndex = 0;

    private bool CanGoToPreviousPage() => PageIndex > 0;

    private bool CanGoToNextPage() => PageIndex < Pages.Count - 1;

    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private void PreviousPage() => PageIndex--;

    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private void NextPage() => PageIndex++;

    /// <summary>The codes of the tablature text, as reminders above it (code, meaning).</summary>
    public static IReadOnlyList<(string Code, string Hint)> Codes { get; } =
    [
        ("3.2", "case 3 sur la corde 2 (cordes : 1 = Mi aigu … 6 = Mi grave)"),
        ("(0.1 2.2)", "un accord : notes grattées ensemble"),
        (":8", "croche (:4 noire, :16 double) : vaut pour les notes qui suivent"),
        ("r", "un silence"),
        ("-.2", "la note de la corde 2 continue (liée), sans être rejouée"),
        ("|", "barre de mesure : chaque mesure doit être complète"),
    ];

    public IReadOnlyList<CodeHint> CodeHints { get; } = Codes.Select(c => new CodeHint(c.Code, c.Hint)).ToList();

    public sealed record CodeHint(string Code, string Hint);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    private string alphaTex = "";

    /// <summary>The text read by alphaTab; null while it has errors.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    private Song? song;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCheckError))]
    private string? checkError;

    /// <summary>The last rendering that worked: kept while the text has errors.</summary>
    [ObservableProperty] private RenderedScore? rendered;

    [ObservableProperty] private string status = "Choisir le PDF (ou la photo) d'une partition avec tablature.";

    [ObservableProperty] private bool hasError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConvertCommand), nameof(SaveCommand), nameof(PlayCommand))]
    private bool isConverting;

    /// <summary>
    /// A tablature opened for correction without a sheet (lot 11: a recording's draft, or a song of
    /// the library): no pages on the left, and never a paid conversion.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSheet))]
    [NotifyCanExecuteChangedFor(nameof(ConvertCommand))]
    private bool isDraft;

    public bool IsSheet => !IsDraft;

    public bool HasSource => SourcePath is not null;
    public bool HasCheckError => CheckError is not null;
    public string SourceName => SourcePath is null ? "" : Path.GetFileName(SourcePath);

    /// <summary>The alphaTex is kept next to the PDF, under the same name.</summary>
    public string? TexPath => SourcePath is null ? null : Path.ChangeExtension(SourcePath, ".tex");

    /// <summary>Where the previous transcription goes when the sheet is converted again.</summary>
    public string? BackupPath => SourcePath is null ? null : Path.ChangeExtension(SourcePath, ".avant-conversion.tex");

    public string Summary => Song is { } s
        ? $"{s.Title} · {s.Score.MasterBars.Count} mesures ({s.Bars.Count} jouées avec les reprises) · {s.Events.Count} notes ou accords à jouer · tempo {s.InitialTempo:0}"
        : "";

    /// <summary>Opens a sheet. A transcription saved earlier is reloaded instead of being paid for again.</summary>
    public async Task OpenAsync(string path)
    {
        if (string.Equals(Path.GetExtension(path), ".tex", StringComparison.OrdinalIgnoreCase))
        {
            await OpenDraftAsync(path);
            return;
        }
        IsDraft = false;
        SourcePath = Path.GetFullPath(path);
        Rendered = null;
        renderedWidth = 0;
        SetStatus($"{SourceName} : rendu des pages…");
        try
        {
            Pages = await pageLoader(SourcePath);
        }
        catch (Exception ex)
        {
            Pages = [];
            SetStatus($"Impossible d'afficher {SourceName} : {ex.Message}", error: true);
            return;
        }

        if (File.Exists(TexPath))
        {
            AlphaTex = await File.ReadAllTextAsync(TexPath);
            history.Reset(AlphaTex);
            await CheckNowAsync();
            SetStatus($"Transcription déjà enregistrée rechargée ({Path.GetFileName(TexPath)}). « Convertir » la refait (nouvel appel payant ; le texte actuel est gardé à part).");
        }
        else
        {
            AlphaTex = "";
            history.Reset(AlphaTex);
            Song = null;
            CheckError = null;
            SetStatus($"{SourceName} : {Pages.Count} page(s). « Convertir » pour la transcrire.");
        }
    }

    /// <summary>Opens an alphaTex file to correct it (a recording's draft, a song of the library).</summary>
    public async Task OpenDraftAsync(string texPath, string? status = null)
    {
        pendingCheck?.Cancel();
        IsDraft = true;
        SourcePath = Path.GetFullPath(texPath);
        Pages = [];
        Rendered = null;
        renderedWidth = 0;
        try
        {
            AlphaTex = await File.ReadAllTextAsync(SourcePath);
            history.Reset(AlphaTex);
            pendingCheck?.Cancel(); // checked right below, not again after a delay
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AlphaTex = "";
            SetStatus($"Impossible de lire {SourceName} : {ex.Message}", error: true);
            return;
        }
        await CheckNowAsync();
        SetStatus(status ?? $"{SourceName} : corriger le texte (le rendu suit), puis « Jouer ce morceau ».");
    }

    private bool CanConvert() => HasSource && !IsConverting && !IsDraft;

    [RelayCommand(CanExecute = nameof(CanConvert), IncludeCancelCommand = true)]
    private async Task ConvertAsync(CancellationToken cancellation)
    {
        if (SourcePath is null || IsDraft) // a tablature without a sheet: nothing to convert, never a paid call
            return;
        if (transcriberFactory() is not { } transcriber)
        {
            SetStatus("Aucun modèle d'IA n'est prêt : ouvrir « Modèle d'IA » (en-tête de l'éditeur) pour choisir le service, sa clé et le modèle, puis relancer « Convertir ».", error: true);
            return;
        }

        IsConverting = true;
        try
        {
            var document = ImportDocument.Load(SourcePath);
            if (document.IsPdf && transcriber.WantsPageImages)
            {
                SetStatus("Préparation des pages en images…");
                document = document with { PageImages = await pageImageLoader(SourcePath) };
            }
            var progress = new Progress<string>(message => SetStatus(message));
            var result = await new TabImporter(transcriber).ImportAsync(document, progress, cancellation);
            history.Record(AlphaTex);
            AlphaTex = result.AlphaTex;
            history.Record(AlphaTex);
            ApplyCheck(result.Check);
            // A transcription already there may hold hand corrections: kept aside, never lost.
            string kept = "";
            if (File.Exists(TexPath))
            {
                File.Copy(TexPath!, BackupPath!, overwrite: true);
                kept = $" Le texte précédent est gardé dans {Path.GetFileName(BackupPath)}.";
            }
            // Saved at once: a conversion costs an API call, it must not be lost.
            await File.WriteAllTextAsync(TexPath!, AlphaTex, CancellationToken.None);
            SetStatus((result.Check.IsValid
                ? $"Converti et enregistré ({Path.GetFileName(TexPath)}). Comparer avec l'original et corriger le texte si besoin."
                : $"Converti avec des erreurs restantes après {result.Attempts} essais : les corriger dans le texte.") + kept,
                error: !result.Check.IsValid);
        }
        catch (OperationCanceledException)
        {
            SetStatus("Conversion annulée.");
        }
        catch (Exception ex) when (ex is TranscriptionException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            SetStatus(ex.Message, error: true);
        }
        finally
        {
            IsConverting = false;
        }
    }

    // Each edit is checked once typing pauses.
    partial void OnAlphaTexChanged(string value)
    {
        pendingCheck?.Cancel();
        var cts = pendingCheck = new CancellationTokenSource();
        _ = CheckLaterAsync(cts.Token);
    }

    private async Task CheckLaterAsync(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(checkDelay, cancellation);
            await CheckNowAsync(cancellation);
        }
        catch (OperationCanceledException)
        {
            // A newer edit replaced this one.
        }
    }

    public async Task CheckNowAsync(CancellationToken cancellation = default)
    {
        string text = AlphaTex;
        string path = TexPath ?? "import.tex";
        var check = await Task.Run(() => AlphaTexCheck.Check(text, path), cancellation);
        cancellation.ThrowIfCancellationRequested();
        ApplyCheck(check);
        if (HasSource && text == AlphaTex)
        {
            history.Record(text); // typing becomes a state to come back to
            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();
        }
    }

    private void ApplyCheck(AlphaTexCheckResult check)
    {
        CheckError = check.Error is { } e ? ReadableError(e) : null;
        if (check.Song is { } s)
        {
            Song = s;
            renderedWidth = 0; // new content: render again
        }
        else
            Song = null;
    }

    // alphaTab's hints (style advice) are not errors: keep the lines that matter.
    private static string ReadableError(string error)
    {
        var lines = error.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("Hint", StringComparison.Ordinal));
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>Renders the checked text for the available width (no-op when already done at that width).</summary>
    public async Task RenderAsync(double width, double renderScaling)
    {
        if (Song is not { } s || width < 200 || (Rendered is not null && Math.Abs(width - renderedWidth) < 40))
            return;
        renderedWidth = width;
        try
        {
            var result = await Task.Run(() => TabRenderer.Render(s.Score, s.TrackIndex, width, renderScaling));
            if (ReferenceEquals(s, Song))
                Rendered = result;
        }
        catch (InvalidOperationException ex)
        {
            CheckError = ex.Message;
        }
    }

    private bool CanSave() => HasSource && !IsConverting;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (TexPath is null)
            return;
        try
        {
            await File.WriteAllTextAsync(TexPath, AlphaTex);
            SetStatus($"Enregistré : {TexPath}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus($"Enregistrement impossible : {ex.Message}", error: true);
        }
    }

    // ---- Lot 12: edits by command (the MCP server), undo and redo ----

    /// <summary>
    /// Applies an edit to the text shown: <paramref name="edit"/> gets the current text and returns the
    /// new one, or throws <see cref="TabEditException"/> and nothing changes. The edit can be undone.
    /// </summary>
    public async Task<TabEditResult> ApplyEditAsync(Func<string, TabEditResult> edit)
    {
        RequireDocument();
        string before = AlphaTex;
        var result = await Task.Run(() => edit(before));
        if (AlphaTex != before)
            throw new TabEditException("Le texte a changé pendant la modification (saisie dans l'éditeur) : rien n'a été appliqué, relire les mesures et recommencer.");
        history.Record(before);
        await ShowTextAsync(result.Text);
        history.Record(result.Text);
        RefreshHistoryCommands();
        SetStatus($"Modifié par commande : {result.Summary} Non enregistré : « Enregistrer » pour garder, « Défaire » pour revenir en arrière.");
        return result;
    }

    /// <summary>The text, for reading by command; throws when nothing is open.</summary>
    public string CurrentText()
    {
        RequireDocument();
        return AlphaTex;
    }

    private void RequireDocument()
    {
        if (!HasSource)
            throw new TabEditException("Aucune tablature ouverte dans l'éditeur : en créer une (new_tab), ou en ouvrir une dans l'appli (écran Éditeur, ou « Corriger » depuis un morceau).");
        if (IsConverting)
            throw new TabEditException("Une conversion du PDF est en cours dans l'éditeur : attendre qu'elle se termine.");
    }

    private bool CanUndo() => HasSource && history.CanUndo(AlphaTex);

    private bool CanRedo() => HasSource && history.CanRedo;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private Task Undo() => UndoEditAsync();

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private Task Redo() => RedoEditAsync();

    /// <summary>Goes back one state (typing and commands alike); null when there is nothing to undo.</summary>
    public async Task<TabEditResult?> UndoEditAsync()
    {
        RequireDocument();
        string current = AlphaTex;
        if (history.Undo(current) is not { } previous)
            return null;
        await ShowTextAsync(previous);
        RefreshHistoryCommands();
        SetStatus("Modification défaite. « Refaire » pour la remettre.");
        return await Task.Run(() => TabEditor.Compare(current, previous, "Modification annulée."));
    }

    public async Task<TabEditResult?> RedoEditAsync()
    {
        RequireDocument();
        string current = AlphaTex;
        if (history.Redo() is not { } next)
            return null;
        await ShowTextAsync(next);
        RefreshHistoryCommands();
        SetStatus("Modification refaite.");
        return await Task.Run(() => TabEditor.Compare(current, next, "Modification rétablie."));
    }

    private async Task ShowTextAsync(string text)
    {
        AlphaTex = text;
        pendingCheck?.Cancel(); // checked now, not after the typing delay
        await CheckNowAsync();
    }

    private void RefreshHistoryCommands()
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Writes a new tablature (alphaTex from <see cref="TabEditor.NewTab"/>) under <see cref="NewTabDirectory"/>
    /// and opens it here. Returns its path.
    /// </summary>
    public async Task<string> CreateTabAsync(string title, string alphaTex)
    {
        if (IsConverting)
            throw new TabEditException("Une conversion du PDF est en cours dans l'éditeur : attendre qu'elle se termine.");
        if (HasUnsavedChanges())
            throw new TabEditException($"La tablature ouverte ({SourceName}) a des modifications non enregistrées : les enregistrer (save) ou les défaire (undo) avant d'en créer une autre.");
        Directory.CreateDirectory(NewTabDirectory);
        string name = string.Concat(title.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c));
        if (name.Length == 0)
            name = "tablature";
        string path = Path.Combine(NewTabDirectory, name + ".tex");
        for (int n = 2; File.Exists(path); n++)
            path = Path.Combine(NewTabDirectory, $"{name} ({n}).tex");
        await File.WriteAllTextAsync(path, alphaTex);
        await OpenDraftAsync(path, $"{Path.GetFileName(path)} créé par commande : le compléter, puis « Jouer ce morceau ».");
        return path;
    }

    /// <summary>True when the text shown differs from its file (opening another one would lose it).</summary>
    public bool HasUnsavedChanges()
    {
        if (!HasSource || TexPath is not { } path || AlphaTex.Length == 0)
            return false;
        try
        {
            return !File.Exists(path) || File.ReadAllText(path) != AlphaTex;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>Saves the text; returns the file written, or throws when it could not be.</summary>
    public async Task<string> SaveForCommandAsync()
    {
        RequireDocument();
        await SaveAsync();
        if (HasError)
            throw new TabEditException(Status);
        return TexPath!;
    }

    /// <summary>
    /// "Jouer ce morceau" for the MCP server (lot 16): saves the text, then hands it to the song screen,
    /// which adds it to the library and opens it. Returns the file; throws when the text is not a song.
    /// </summary>
    public async Task<string> PlayForCommandAsync()
    {
        RequireDocument();
        await CheckNowAsync(); // the last edit may still wait for its check
        if (Song is null)
            throw new TabEditException($"La tablature ne se lit pas comme un morceau : {CheckError ?? Status}");
        await SaveAsync();
        if (HasError || TexPath is not { } path)
            throw new TabEditException(Status);
        PlayRequested?.Invoke(path);
        return path;
    }

    private bool CanPlay() => Song is not null && !IsConverting;

    [RelayCommand(CanExecute = nameof(CanPlay))]
    private async Task PlayAsync()
    {
        await SaveAsync();
        if (!HasError && TexPath is { } path)
            PlayRequested?.Invoke(path);
    }

    private void SetStatus(string message, bool error = false)
    {
        Status = message;
        HasError = error;
    }
}
