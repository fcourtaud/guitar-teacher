using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.History;
using GuitarTeacher.Core.Localization;
using GuitarTeacher.Core.Resources;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 23: the sentences of delete, export and import, put together from the translated texts (Ui.resx,
/// LibraryVm_…): which plural, which half sentence. No text of its own.
/// </summary>
public static class LibraryMessages
{
    public static string Selected(int n) => n switch
    {
        0 => Ui.LibraryVm_Coches0,
        1 => Ui.LibraryVm_Coches1,
        _ => Lang.F(Ui.LibraryVm_CochesN, n),
    };

    public static string ExportCount(int n) => Lang.F(Ui.LibraryVm_ExporterN, n);
    public static string DeleteCount(int n) => Lang.F(Ui.LibraryVm_SupprimerN, n);
    public static string ImportCount(int n) => Lang.F(Ui.LibraryVm_ImporterN, n);

    // --- Delete -----------------------------------------------------------------------------------

    public static string ConfirmOne(string title, int sessions) => Lang.F(Ui.LibraryVm_ConfirmerUn, title, History(sessions, one: true));

    public static string ConfirmMany(int songs, int sessions) => Lang.F(Ui.LibraryVm_ConfirmerPlusieurs, songs, History(sessions, one: false));

    private static string History(int sessions, bool one) => sessions switch
    {
        0 => one ? Ui.LibraryVm_HistoJamaisUn : Ui.LibraryVm_HistoJamaisPlusieurs,
        1 => one ? Ui.LibraryVm_HistoUneSeanceUn : Ui.LibraryVm_HistoUneSeancePlusieurs,
        _ => Lang.F(one ? Ui.LibraryVm_HistoNSeancesUn : Ui.LibraryVm_HistoNSeancesPlusieurs, sessions),
    };

    public static string Deleted(string title) => Lang.F(Ui.LibraryVm_Supprime, title);
    public static string DeletedMany(int n) => Lang.F(Ui.LibraryVm_SupprimesN, n);
    public static string DeleteFailed(string reason) => Lang.F(Ui.LibraryVm_SuppressionImpossible, reason);
    public static string NoFile(string title) => Lang.F(Ui.LibraryVm_PlusDeFichierAAfficher, title);

    // --- Export -----------------------------------------------------------------------------------

    public static string ExportFileName(DateTime now) => Lang.F(Ui.LibraryVm_NomFichierExport, now);

    public static string Exported(int n, string file) => n == 1 ? Lang.F(Ui.LibraryVm_Exporte1, file) : Lang.F(Ui.LibraryVm_ExporteN, n, file);

    public static string ExportedMissing(IReadOnlyList<string> titles) =>
        Lang.F(titles.Count > 1 ? Ui.LibraryVm_SansFichierN : Ui.LibraryVm_SansFichierUn, string.Join(", ", titles.Select(Quote)));

    public static string ExportFailed(string reason) => Lang.F(Ui.LibraryVm_ExportImpossible, reason);

    // --- Import -----------------------------------------------------------------------------------

    public static string ImportTitle(string zip) => Lang.F(Ui.LibraryVm_ImportTitre, zip);

    /// <summary>Why a file of the zip cannot be imported (the loader's reason may already say « Fichier illisible »).</summary>
    public static string UnreadableNote(string reason)
    {
        string prefix = CoreText.SongLoader_FichierIllisible.Split("{0}")[0];
        return prefix.Length > 0 && reason.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? reason
            : Lang.F(CoreText.SongLoader_FichierIllisible, reason);
    }

    public static string ImportSummary(int songs, int ignored) =>
        (songs == 1 ? Ui.LibraryVm_DansCeZip1 : Lang.F(Ui.LibraryVm_DansCeZipN, songs))
        + ignored switch { 0 => "", 1 => Ui.LibraryVm_Ignore1, _ => Lang.F(Ui.LibraryVm_IgnoreN, ignored) };

    public static string Imported(int n) => n switch
    {
        0 => Ui.LibraryVm_Importe0,
        1 => Ui.LibraryVm_Importe1,
        _ => Lang.F(Ui.LibraryVm_ImporteN, n),
    };

    public static string ImportRefused(IReadOnlyList<(string Title, string Reason)> refused) =>
        refused.Count == 0 ? ""
        : Lang.F(refused.Count > 1 ? Ui.LibraryVm_RefuseN : Ui.LibraryVm_Refuse1,
                 string.Join(Ui.LibraryVm_RefuseSeparateur, refused.Select(r => Lang.F(Ui.LibraryVm_RefuseElement, r.Title, r.Reason))));

    public static string ImportFailed(string reason) => Lang.F(Ui.LibraryVm_ImportImpossible, reason);

    /// <summary>A whole zip refused, in words.</summary>
    public static string Problem(LibraryArchiveException ex) => ex.Problem switch
    {
        ArchiveProblem.NotAZip => Lang.F(Ui.LibraryVm_ZipIllisible, ex.Detail),
        ArchiveProblem.TooManyFiles => Lang.F(Ui.LibraryVm_ZipTropDeFichiers, ex.Detail, LibraryArchive.MaxEntries),
        ArchiveProblem.TooLarge => Lang.F(Ui.LibraryVm_ZipTropGros, ex.Detail),
        ArchiveProblem.UnsafePath => Lang.F(Ui.LibraryVm_ZipCheminDangereux, ex.Detail),
        ArchiveProblem.NoSongs => Lang.F(Ui.LibraryVm_ZipSansTablature, ex.Detail),
        _ => ex.Message,
    };

    private static string Quote(string title) => Lang.F(Ui.LibraryVm_Cite, title);
}
