using System.Globalization;
using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Settings;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.ViewModels;

/// <summary>A base colour offered by the picker; picking it applies it.</summary>
public sealed partial class Swatch(string name, string hex, Action<string> choose) : ObservableObject
{
    public string Name { get; } = name;
    public string Hex { get; } = hex;
    public IBrush Brush { get; } = new SolidColorBrush(Color.Parse(hex));
    [ObservableProperty] private bool isSelected;

    [RelayCommand]
    private void Pick() => choose(Hex);
}

/// <summary>A language offered by the picker: its code (« system » follows Windows) and its name.</summary>
public sealed record LanguageChoice(string Code, string Label)
{
    public override string ToString() => Label;
}

/// <summary>A colour of the derived palette, shown under the picker.</summary>
public sealed record PaletteChip(string Label, IBrush Brush);

/// <summary>
/// Lot 18: the player picks one base colour (a swatch or any #RRGGBB); the whole theme is derived
/// from it (<see cref="ThemePalette"/>), applied at once and kept in the settings.
/// </summary>
public sealed partial class AppearanceViewModel : ViewModelBase
{
    private readonly SettingsStore? store;

    public AppearanceViewModel(SettingsStore? store)
    {
        this.store = store;
        foreach (var (name, hex) in ThemePalette.Presets)
            Swatches.Add(new Swatch(SwatchName(name), hex, Choose));
        var settings = store?.Load();
        var saved = settings?.Appearance ?? new AppearanceSettings();
        Languages =
        [
            new(Lang.System, Lang.F(Ui.Appearance_LangueWindows, Lang.NativeName(Lang.Resolve(Lang.System, CultureInfo.InstalledUICulture)))),
            .. Lang.Codes.Select(code => new LanguageChoice(code, Lang.NativeName(code))),
        ];
        startLanguage = settings?.Language ?? Lang.System;
        selectedLanguage = Languages.FirstOrDefault(l => l.Code == startLanguage) ?? Languages[0];
        customHex = saved.BaseColor;
        mode = saved.Mode;
        Show(ThemePalette.From(saved.BaseColor, ThemeService.Current.IsLight));
    }

    public ObservableCollection<Swatch> Swatches { get; } = [];

    // ---- Lot 22: the language of the interface ----

    private readonly string startLanguage;

    /// <summary>« As Windows », then Français, English, Deutsch, Español.</summary>
    public IReadOnlyList<LanguageChoice> Languages { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LanguageChanged))]
    private LanguageChoice selectedLanguage;

    /// <summary>The texts are read once: a new language shows at the next start.</summary>
    public bool LanguageChanged => SelectedLanguage.Code != startLanguage;

    /// <summary>Asks the app to close and start again (the language then applies).</summary>
    public event Action? RestartRequested;

    partial void OnSelectedLanguageChanged(LanguageChoice value)
    {
        if (store is null)
            return;
        var settings = store.Load();
        store.Save(settings with { Language = value.Code });
    }

    [RelayCommand]
    private void Restart() => RestartRequested?.Invoke();

    /// <summary>The preset colours' names in the language of the interface.</summary>
    private static string SwatchName(string name) => name switch
    {
        "Ambre" => Ui.Swatch_Ambre,
        "Cuivre" => Ui.Swatch_Cuivre,
        "Framboise" => Ui.Swatch_Framboise,
        "Violet" => Ui.Swatch_Violet,
        "Bleu" => Ui.Swatch_Bleu,
        "Sarcelle" => Ui.Swatch_Sarcelle,
        "Sauge" => Ui.Swatch_Sauge,
        "Ivoire" => Ui.Swatch_Ivoire,
        _ => name,
    };

    public ObservableCollection<PaletteChip> Derived { get; } = [];

    [ObservableProperty] private string customHex;
    [ObservableProperty] private string? error;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDark), nameof(IsLight), nameof(IsSystem))]
    private ThemeMode mode;

    public bool IsDark => Mode == ThemeMode.Dark;
    public bool IsLight => Mode == ThemeMode.Light;
    public bool IsSystem => Mode == ThemeMode.System;

    /// <summary>Sombre, Clair or Comme Windows.</summary>
    [RelayCommand]
    private void SetMode(string name)
    {
        if (!Enum.TryParse<ThemeMode>(name, out var chosen))
            return;
        Mode = chosen;
        Choose(CustomHex);
    }

    /// <summary>Applies the theme kept in the settings (at start-up, before the window shows).</summary>
    public static void ApplySaved(SettingsStore store)
    {
        var saved = store.Load().Appearance;
        ThemeService.Choose(saved.BaseColor, saved.Mode);
    }

    [RelayCommand]
    public void Choose(string hex)
    {
        if (!Rgb.TryParse(hex, out var color))
        {
            Error = Ui.AppearanceVm_CouleurAttendueRrvvbbExempleF2a541;
            return;
        }
        Error = null;
        CustomHex = color.Hex;
        ThemeService.Choose(color.Hex, Mode);
        Show(ThemeService.Current);
        if (store is not null)
        {
            var settings = store.Load();
            store.Save(settings with { Appearance = new AppearanceSettings { BaseColor = color.Hex, Mode = Mode } });
        }
    }

    [RelayCommand]
    private void ApplyCustom() => Choose(CustomHex);

    private void Show(ThemePalette p)
    {
        foreach (var swatch in Swatches)
            swatch.IsSelected = string.Equals(swatch.Hex, p.Base.Hex, StringComparison.OrdinalIgnoreCase);
        Derived.Clear();
        foreach (var (label, color) in new[]
                 {
                     (Ui.AppearanceVm_Fond, p.Page), (Ui.AppearanceVm_Surface, p.Card), (Ui.AppearanceVm_Relief, p.Raised), (Ui.AppearanceVm_Bordure, p.StrongBorder),
                     (Ui.AppearanceVm_Texte, p.Text), (Ui.AppearanceVm_Titres, p.Title), (Ui.AppearanceVm_Secondaire, p.Muted), (Ui.AppearanceVm_Accent, p.Accent),
                     (Ui.AppearanceVm_AccentDoux, p.AccentSoft), (Ui.AppearanceVm_AccentTrait, p.AccentLine), (Ui.AppearanceVm_Juste, p.RightNote), (Ui.AppearanceVm_Faux, p.WrongNote),
                 })
            Derived.Add(new PaletteChip(label, new SolidColorBrush(ThemeService.ToColor(color))));
    }
}
