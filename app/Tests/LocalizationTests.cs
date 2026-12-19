using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using GuitarTeacher.App.Resources;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Localization;
using GuitarTeacher.Core.Resources;
using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.Tests;

/// <summary>Lot 22: the texts of the interface in French, English, German and Spanish.</summary>
public sealed partial class LocalizationTests
{
    public static TheoryData<string, string> Translations()
    {
        var data = new TheoryData<string, string>();
        foreach (var set in new[] { "Ui", "CoreText" })
            foreach (var language in new[] { "en", "de", "es" })
                data.Add(set, language);
        return data;
    }

    private static ResourceManager Manager(string set) => set == "Ui" ? Ui.ResourceManager : CoreText.ResourceManager;

    private static Dictionary<string, string> Texts(string set, CultureInfo culture) =>
        Manager(set).GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    [Theory]
    [MemberData(nameof(Translations))]
    public void EveryText_IsTranslated_NeverEmpty(string set, string language)
    {
        var french = Texts(set, CultureInfo.InvariantCulture);
        var translated = Texts(set, CultureInfo.GetCultureInfo(language));
        Assert.NotEmpty(french);
        Assert.Empty(french.Keys.Except(translated.Keys));
        Assert.Empty(translated.Keys.Except(french.Keys));
        Assert.Empty(french.Keys.Where(k => string.IsNullOrWhiteSpace(french[k])));
        Assert.Empty(translated.Keys.Where(k => string.IsNullOrWhiteSpace(translated[k])));
    }

    [GeneratedRegex(@"(?<!\{)\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex Placeholder();

    private static string Indexes(string text) =>
        string.Join(',', Placeholder().Matches(text).Select(m => m.Groups[1].Value).Distinct().Order());

    [Theory]
    [MemberData(nameof(Translations))]
    public void EveryText_KeepsTheSamePlaceholders_AndFormats(string set, string language)
    {
        var french = Texts(set, CultureInfo.InvariantCulture);
        var translated = Texts(set, CultureInfo.GetCultureInfo(language));
        var culture = CultureInfo.GetCultureInfo(language);
        var args = Enumerable.Range(0, 6).Select(i => (object)$"v{i}").ToArray();
        foreach (var (key, text) in translated)
        {
            Assert.True(Indexes(french[key]) == Indexes(text), $"{key}: « {french[key]} » / « {text} »");
            if (!key.StartsWith("Format_", StringComparison.Ordinal) && Placeholder().IsMatch(text))
                _ = string.Format(culture, text, args); // a brace out of place throws here
        }
    }

    [Fact]
    public void ChangingTheLanguage_ChangesTheTexts_AndTheFormats()
    {
        var ui = CultureInfo.CurrentUICulture;
        var format = CultureInfo.CurrentCulture;
        try
        {
            Lang.Apply("en", processWide: false);
            Assert.Equal("en", Lang.Current);
            Assert.Equal("Help", Ui.Main_Aide);
            Assert.Equal("Clean", CoreText.GuitarSounds_Clair);
            Assert.Equal("1.5 %", Lang.F("{0:0.0} %", 1.5));

            Lang.Apply("de", processWide: false);
            Assert.Equal("Hilfe", Ui.Main_Aide);
            Assert.Equal("1,5", Lang.F("{0:0.0}", 1.5));
            Assert.Equal("", GuitarTeacher.Core.Music.NoteNames.Solfege(40));

            Lang.Apply("es", processWide: false);
            Assert.Equal("Ayuda", Ui.Main_Aide);
            Assert.Equal("Mi", GuitarTeacher.Core.Music.NoteNames.Solfege(40));
            Assert.Equal("Re", GuitarTeacher.Core.Music.NoteNames.Solfege(62));

            Lang.Apply("fr", processWide: false);
            Assert.Equal("Aide", Ui.Main_Aide);
            Assert.Equal("Ré", GuitarTeacher.Core.Music.NoteNames.Solfege(62));
        }
        finally
        {
            CultureInfo.CurrentUICulture = ui;
            CultureInfo.CurrentCulture = format;
            Lang.Apply("fr", processWide: false);
            CultureInfo.CurrentUICulture = ui;
            CultureInfo.CurrentCulture = format;
        }
    }

    [Theory]
    [InlineData("fr", "de-DE", "fr")]
    [InlineData("system", "de-DE", "de")]
    [InlineData("system", "es-MX", "es")]
    [InlineData("system", "ja-JP", "en")]
    [InlineData(null, "fr-CA", "fr")]
    [InlineData("xx", "it-IT", "en")]
    public void TheLanguage_FollowsTheChoice_ElseWindows_ElseEnglish(string? choice, string windows, string expected) =>
        Assert.Equal(expected, Lang.Resolve(choice, CultureInfo.GetCultureInfo(windows)));

    [Theory]
    [InlineData("fr", "fr-BE", "fr-BE")]
    [InlineData("fr", "en-US", "fr-FR")]
    [InlineData("en", "en-GB", "en-GB")]
    [InlineData("de", "fr-FR", "de-DE")]
    [InlineData("es", "es-MX", "es-MX")]
    public void NumbersAndDates_FollowTheLanguage_InWindowsOwnRegionWhenItMatches(string language, string windows, string expected) =>
        Assert.Equal(expected, Lang.FormatCulture(language, CultureInfo.GetCultureInfo(windows)).Name);

    [Theory]
    [InlineData("song", "fr", "https://guitar-teacher.cheapbutsmart.com/aide/jouer.html")]
    [InlineData("library", "en", "https://guitar-teacher.cheapbutsmart.com/en/aide/index.html")]
    [InlineData("tuner", "de", "https://guitar-teacher.cheapbutsmart.com/de/aide/accorder.html")]
    [InlineData("history", "es", "https://guitar-teacher.cheapbutsmart.com/es/aide/progression.html")]
    [InlineData("audio", "en", "https://guitar-teacher.cheapbutsmart.com/en/aide/audio.html")]
    [InlineData("record", "fr", "https://guitar-teacher.cheapbutsmart.com/aide/enregistrer.html")]
    [InlineData("import", "de", "https://guitar-teacher.cheapbutsmart.com/de/aide/pdf.html")]
    [InlineData("ai", "es", "https://guitar-teacher.cheapbutsmart.com/es/aide/pdf.html")]
    public void TheHelp_OfEachScreen_IsItsPageInTheLanguage(string tab, string language, string url) =>
        Assert.Equal(url, HelpLinks.Url(tab, language));

    [Fact]
    public void TheLanguageChoice_IsKeptInTheSettings()
    {
        string folder = Path.Combine(Path.GetTempPath(), "gt-lang-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var store = new SettingsStore(Path.Combine(folder, "settings.json"));
            Assert.Equal(Lang.System, store.Load().Language);
            var vm = new AppearanceViewModel(store);
            Assert.Equal(5, vm.Languages.Count);
            Assert.False(vm.LanguageChanged);
            vm.SelectedLanguage = vm.Languages.Single(l => l.Code == "de");
            Assert.Equal("de", store.Load().Language);
            Assert.True(vm.LanguageChanged);
            Assert.Equal("Deutsch", vm.SelectedLanguage.Label);
            Assert.Equal("de", new AppearanceViewModel(store).SelectedLanguage.Code);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void EveryScreen_HasAHelpPage_ThatTheSiteHasInEveryLanguage()
    {
        string site = Path.Combine(RepoRoot(), "site");
        foreach (var tab in MainWindowViewModel.TabNames)
            foreach (var prefix in new[] { "", "en", "de", "es" })
                Assert.True(File.Exists(Path.Combine(site, prefix, "aide", HelpLinks.Page(tab))), $"{prefix}/aide/{HelpLinks.Page(tab)}");
    }

    [Fact]
    public void EveryPageOfTheSite_ExistsInEveryLanguage_WithTheSamePublishingPlaceholders()
    {
        string site = Path.Combine(RepoRoot(), "site");
        var french = Directory.GetFiles(site, "*.html", SearchOption.TopDirectoryOnly)
            .Concat(Directory.GetFiles(Path.Combine(site, "aide"), "*.html"))
            .Select(f => Path.GetRelativePath(site, f)).ToList();
        Assert.NotEmpty(french);
        foreach (var page in french)
        {
            string source = File.ReadAllText(Path.Combine(site, page));
            foreach (var language in new[] { "en", "de", "es" })
            {
                string path = Path.Combine(site, language, page);
                Assert.True(File.Exists(path), path);
                string text = File.ReadAllText(path);
                Assert.Equal(Placeholders(source), Placeholders(text));
                Assert.Contains($"<html lang=\"{language}\">", text);
                Assert.Contains("hreflang=\"x-default\"", text);
            }
        }
    }

    private static string Placeholders(string html) =>
        string.Join(',', Regex.Matches(html, @"\{\{[A-Z_]+\}\}").Select(m => m.Value).Distinct().Order());

    [Fact]
    public void TheSetupLink_IsTheSameInEveryLanguage()
    {
        string site = Path.Combine(RepoRoot(), "site");
        foreach (var language in new[] { "", "en", "de", "es" })
            Assert.Contains("href=\"/maj/win/GuitarTeacher-win-Setup.exe\"", File.ReadAllText(Path.Combine(site, language, "index.html")));
    }

    /// <summary>No visible text written in the AXAML itself: it would stay French in every language (lot 23 had two).</summary>
    [Fact]
    public void TheViews_HaveNoLiteralText()
    {
        var literal = new Regex(@"\b(Text|Content|ToolTip\.Tip|Header|Watermark|AutomationProperties\.Name|Title)=""(?!\{)[^""]*\p{L}{2,}[^""]*""");
        var found = Directory.EnumerateFiles(Path.Combine(RepoRoot(), "app", "App"), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, i, line)))
            .Where(x => literal.IsMatch(x.line))
            .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}: {literal.Match(x.line).Value}")
            .ToList();
        Assert.Empty(found);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "build.ps1")))
            dir = dir.Parent;
        return dir!.FullName;
    }

    /// <summary>Lot 23: the delete confirmation says how many sessions go and that the file stays, in each language.</summary>
    [Theory]
    [InlineData("fr", "Ses 5 séances", "Le fichier reste sur ton disque.", "Leur séance")]
    [InlineData("en", "Its 5 sessions", "The file stays on your disk.", "Their session")]
    [InlineData("de", "Seine 5 Sessions", "Die Datei bleibt auf deiner Festplatte.", "Ihre Session")]
    [InlineData("es", "Sus 5 sesiones", "El archivo se queda en tu disco.", "Su sesión")]
    public void TheDeleteConfirmation_CountsTheSessions_AndKeepsTheFile(string language, string fiveSessions, string fileStays, string oneOfMany)
    {
        var ui = CultureInfo.CurrentUICulture;
        var format = CultureInfo.CurrentCulture;
        try
        {
            Lang.Apply(language, processWide: false);
            string one = LibraryMessages.ConfirmOne("Wonderwall", 5);
            Assert.Contains("Wonderwall", one);
            Assert.Contains(fiveSessions, one);
            Assert.Contains(fileStays, one);
            Assert.DoesNotContain("{", one);
            string many = LibraryMessages.ConfirmMany(3, 1);
            Assert.Contains("3", many);
            Assert.Contains(oneOfMany, many);
            Assert.DoesNotContain("{", LibraryMessages.ImportRefused([("A", "x"), ("B", "y")]));
            Assert.DoesNotContain("{", LibraryMessages.ExportFileName(new DateTime(2026, 12, 19, 18, 5, 0)));
        }
        finally
        {
            Lang.Apply("fr", processWide: false);
            CultureInfo.CurrentUICulture = ui;
            CultureInfo.CurrentCulture = format;
        }
    }
}
