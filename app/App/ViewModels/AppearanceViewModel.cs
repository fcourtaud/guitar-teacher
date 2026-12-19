using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Services;
using GuitarTeacher.Core.Settings;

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
            Swatches.Add(new Swatch(name, hex, Choose));
        var saved = store?.Load().Appearance ?? new AppearanceSettings();
        customHex = saved.BaseColor;
        mode = saved.Mode;
        Show(ThemePalette.From(saved.BaseColor, ThemeService.Current.IsLight));
    }

    public ObservableCollection<Swatch> Swatches { get; } = [];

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
            Error = "Couleur attendue en #RRVVBB, par exemple #F2A541.";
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
                     ("Fond", p.Page), ("Surface", p.Card), ("Relief", p.Raised), ("Bordure", p.StrongBorder),
                     ("Texte", p.Text), ("Titres", p.Title), ("Secondaire", p.Muted), ("Accent", p.Accent),
                     ("Accent doux", p.AccentSoft), ("Accent trait", p.AccentLine), ("Juste", p.RightNote), ("Faux", p.WrongNote),
                 })
            Derived.Add(new PaletteChip(label, new SolidColorBrush(ThemeService.ToColor(color))));
    }
}
