using System.ComponentModel;
using System.Reflection;
using ModelContextProtocol.Server;

namespace GuitarTeacher.App.Mcp;

/// <summary>The dictation conventions (resource) and the correction method (prompt), for Claude.</summary>
[McpServerResourceType]
[McpServerPromptType]
public sealed class TabGuide
{
    public const string ConventionsUri = "guitar-teacher://conventions";

    /// <summary>Conventions.md, embedded in the app.</summary>
    public static string ConventionsText { get; } = ReadConventions();

    [McpServerResource(UriTemplate = ConventionsUri, Name = "conventions", Title = "Conventions de dictée", MimeType = "text/markdown")]
    [Description("Cordes, temps, durées en français et syntaxe alphaTex : comment traduire une correction dictée en appels de tools.")]
    public static string Conventions() => ConventionsText;

    [McpServerPrompt(Name = "corriger_tablature", Title = "Corriger la tablature")]
    [Description("Corriger la tablature ouverte dans Guitar Teacher d'après une correction dictée.")]
    public static string CorrectTablature(
        [Description("La correction, en langage naturel (« mesure 12, 2e temps, corde de sol case 7 au lieu de 5 »)")] string? correction = null) =>
        $"""
        Tu corriges la tablature ouverte dans l'éditeur de Guitar Teacher (serveur MCP guitar-teacher).
        Règles :
        1. Lis d'abord la resource « {ConventionsUri} » si tu ne la connais pas (cordes, temps, durées, syntaxe alphaTex).
        2. Appelle get_tab_info, puis get_measures sur les mesures concernées, AVANT toute modification.
        3. Fais de petites modifications, une intention à la fois (set_note pour une note, replace_measures pour un rythme ou un passage).
        4. Montre le diff rendu par chaque modification (avant / après en alphaTex).
        5. En cas d'ambiguïté (quelle note, quelle corde, quel temps, quel rythme), demande confirmation avant de modifier.
        6. Si une modification est refusée, lis la raison : rien n'a été appliqué ; corrige et recommence.
        7. Vérifie au besoin avec render_measures ; enregistre avec save quand l'utilisateur est d'accord. undo annule.
        {(string.IsNullOrWhiteSpace(correction) ? "" : $"\nCorrection demandée : {correction}")}
        """;

    [McpServerPrompt(Name = "importer_pdf", Title = "Importer une partition PDF")]
    [Description("Transcrire une partition PDF (ou une photo) en tablature et l'ajouter à la bibliothèque de Guitar Teacher.")]
    public static string ImportPdf(
        [Description("Chemin complet du PDF ou de la photo sur le PC")] string? path = null) =>
        $"""
        Tu transcris une partition du professeur en tablature jouable dans Guitar Teacher (serveur MCP guitar-teacher).
        Méthode :
        1. Lis la resource « {ConventionsUri} » (cordes, temps, durées, syntaxe alphaTex).
        2. read_pdf page 1 : le nombre de pages est indiqué. Relève titre, artiste, tempo, signature, accordage, capo.
           Avec une tablature : les numéros sur ses lignes sont les cases ; la portée au-dessus donne le rythme.
           Sans tablature (notation classique seule) : lis les hauteurs, et laisse l'appli choisir cordes et cases
           (write_measures_from_notes, format « notes » décrit dans la resource, section « Partition sans tablature »).
        3. new_tab avec ces réglages (set_metadata ensuite pour le capo), puis par paquets de 4 à 8 mesures, page après page
           (read_pdf page 2, 3…) : replace_measures avec une tablature, write_measures_from_notes sans tablature.
           Une mesure doit remplir sa signature, sinon le paquet est refusé : corrige et renvoie.
        4. Après chaque paquet, render_measures sur ces mesures et compare à la page : notes, cordes, rythme, liaisons.
           Sans tablature, compare les hauteurs et le rythme ; si le doigté calculé contredit un doigt ou une corde
           imprimés, ajoute l'indication manquante (s5, f3, p5) et réécris le paquet.
        5. Reprises et fins alternatives : écris-les comme dans la partition, sans les déplier.
        6. validate, puis save. Dis à l'utilisateur ce qui reste incertain (mesure par mesure).
        7. Avec son accord, add_to_library : le morceau entre dans la bibliothèque et s'ouvre, prêt à jouer.
        {(string.IsNullOrWhiteSpace(path) ? "Demande le chemin du fichier si l'utilisateur ne l'a pas donné." : $"\nFichier : {path}")}
        """;

    private static string ReadConventions()
    {
        var assembly = Assembly.GetExecutingAssembly();
        string name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("Conventions.md", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
