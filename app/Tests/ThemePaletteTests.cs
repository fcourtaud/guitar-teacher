using GuitarTeacher.Core.Settings;

namespace GuitarTeacher.Tests;

/// <summary>Lot 18: the whole theme derived from one base colour.</summary>
public class ThemePaletteTests
{
    public static IEnumerable<object[]> Bases()
    {
        var hexes = ThemePalette.Presets.Select(p => p.Hex)
            .Concat(["#000000", "#FFFFFF", "#808080", "#767676", "#FF0000", "#00FF00", "#0000FF", "#FFFF00", "#00FFFF", "#FF00FF", "#3CC28A", "#FF6A5A"])
            .Concat(Enumerable.Range(0, 24).SelectMany(i => new[] { (0.9, 0.5), (0.6, 0.7), (1.0, 0.25), (0.3, 0.85) }
                .Select(sl => Rgb.FromHsl(i * 15, sl.Item1, sl.Item2).Hex)));
        foreach (var hex in hexes)
            foreach (bool light in new[] { false, true })
                yield return [hex, light];
    }

    [Theory]
    [MemberData(nameof(Bases))]
    public void Text_ReadsOnEveryGround_WhateverTheBase_InBothModes(string hex, bool light)
    {
        var p = ThemePalette.From(hex, light);
        string mode = light ? "clair" : "sombre";
        foreach (var ground in new[] { p.Page, p.Card, p.Raised })
            foreach (var (name, ink) in new[] { ("texte", p.Text), ("titre", p.Title), ("libellé", p.Label), ("secondaire", p.Muted), ("accent en texte", p.AccentInk) })
                Assert.True(Rgb.Contrast(ink, ground) >= 4.5, $"{hex} {mode} : {name} {ink} sur {ground} = {Rgb.Contrast(ink, ground):0.00}");
        Assert.True(Rgb.Contrast(p.OnAccent, p.Accent) >= 4.5, $"{hex} {mode} : encre {p.OnAccent} sur l'accent = {Rgb.Contrast(p.OnAccent, p.Accent):0.00}");
        // Verdicts are also written ("+70 ms", the counts): readable in light, clearly visible in dark.
        double needed = light ? 4.5 : 3.0;
        foreach (var ground in new[] { p.Page, p.Card, p.Raised })
            foreach (var (name, verdict) in new[] { ("juste", p.RightNote), ("faux", p.WrongNote), ("décalé", p.TimingNote) })
                Assert.True(Rgb.Contrast(verdict, ground) >= needed, $"{hex} {mode} : {name} {verdict} sur {ground} = {Rgb.Contrast(verdict, ground):0.00}");
    }

    [Fact]
    public void TheLightMode_FollowsTheDesign()
    {
        var p = ThemePalette.From(ThemePalette.DefaultBase, light: true);
        Assert.True(p.IsLight);
        Assert.True(p.Page.ToHsl().L > 0.94 && p.Card.ToHsl().L > 0.97 && p.Raised.ToHsl().L > 0.9);
        Assert.True(p.Text.ToHsl().L < 0.2 && p.Title.ToHsl().L < 0.12);
        Assert.Equal("#F2A541", p.Accent.Hex); // the fills keep the base
        Assert.True(p.AccentInk.ToHsl().L < 0.4); // text in the accent goes deep
        Close(ThemePalette.RightOnLight, p.RightNote, 24);
        Close(ThemePalette.WrongOnLight, p.WrongNote, 24);
        Assert.True(p.StaffLine.ToHsl().L > 0.6); // the score's lines light on a light card
    }

    [Fact]
    public void BothModes_ShareTheBaseHue()
    {
        var dark = ThemePalette.From("#5EA8F2");
        var light = ThemePalette.From("#5EA8F2", light: true);
        Assert.True(ThemePalette.HueDistance(dark.Page.ToHsl().H, light.Page.ToHsl().H) < 12);
        Assert.Equal(dark.Accent, light.Accent);
    }

    [Fact]
    public void TheAccent_IsTheBaseItself()
    {
        var p = ThemePalette.From("#5EA8F2");
        Assert.Equal("#5EA8F2", p.Accent.Hex);
        Assert.Equal("#5EA8F2", p.Base.Hex);
    }

    [Fact]
    public void TheDefaultAmber_GivesTheStageDesign()
    {
        var p = ThemePalette.Default;
        Close(Rgb.Parse("#14110E"), p.Page);
        Close(Rgb.Parse("#191510"), p.Card);
        Close(Rgb.Parse("#211C17"), p.Raised);
        Assert.Equal(ThemePalette.Right, p.RightNote);
        Assert.Equal(ThemePalette.Wrong, p.WrongNote);
    }

    [Fact]
    public void Grounds_AreDarkTintsOfTheBaseHue()
    {
        var p = ThemePalette.From("#5EA8F2");
        var (h, _, l) = p.Page.ToHsl();
        Assert.True(l < 0.1);
        Assert.True(ThemePalette.HueDistance(h, Rgb.Parse("#5EA8F2").ToHsl().H) < 12);
    }

    [Fact]
    public void Verdicts_StayFixed_UnlessTheBaseIsCloseToThem()
    {
        var blue = ThemePalette.From("#5EA8F2");
        Assert.Equal(ThemePalette.Right, blue.RightNote);
        Assert.Equal(ThemePalette.Wrong, blue.WrongNote);

        // A green base: "right" moves lighter, so the accent and the right notes stay apart.
        var green = ThemePalette.From("#3CC28A");
        Assert.NotEqual(ThemePalette.Right, green.RightNote);
        Assert.True(green.RightNote.ToHsl().L - green.Accent.ToHsl().L > 0.2);
        Assert.Equal(ThemePalette.Wrong, green.WrongNote);

        // A coral base: "wrong" moves lighter.
        var coral = ThemePalette.From("#FF6A5A");
        Assert.NotEqual(ThemePalette.Wrong, coral.WrongNote);
        Assert.True(coral.WrongNote.ToHsl().L - coral.Accent.ToHsl().L > 0.1);
    }

    [Theory]
    [InlineData("#B0F0D0")] // a light mint, lighter than "right"
    [InlineData("#FFB0A8")] // a light coral, lighter than "wrong"
    [InlineData("#3CC28A")]
    [InlineData("#FF6A5A")]
    public void AVerdictCloseToTheBase_MovesAwayFromItsLightness(string hex)
    {
        foreach (bool light in new[] { false, true })
            Apart(ThemePalette.From(hex, light), hex);
    }

    private static void Apart(ThemePalette p, string hex)
    {
        double baseLight = p.Accent.ToHsl().L;
        foreach (var verdict in new[] { p.RightNote, p.WrongNote })
            if (ThemePalette.HueDistance(verdict.ToHsl().H, p.Accent.ToHsl().H) < ThemePalette.HueGuard)
                Assert.True(Math.Abs(verdict.ToHsl().L - baseLight) >= 0.2, $"{hex} : {verdict} trop proche de l'accent");
    }

    [Fact]
    public void AGreyBase_GivesGreyGrounds()
    {
        var p = ThemePalette.From("#808080");
        Assert.True(p.Page.ToHsl().S < 0.02);
    }

    [Fact]
    public void AnUnreadableColour_GivesTheDefault()
    {
        Assert.Equal(ThemePalette.Default, ThemePalette.From("ambre"));
        Assert.False(Rgb.TryParse("#12345", out _));
    }

    [Fact]
    public void TheBaseColour_IsKeptInTheSettings()
    {
        string folder = Path.Combine(Path.GetTempPath(), "gt-theme-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var store = new SettingsStore(Path.Combine(folder, "settings.json"));
            Assert.Equal(ThemePalette.DefaultBase, store.Load().Appearance.BaseColor);
            store.Save(store.Load() with { Appearance = new AppearanceSettings { BaseColor = "#A98BF0" } });
            Assert.Equal("#A98BF0", new SettingsStore(Path.Combine(folder, "settings.json")).Load().Appearance.BaseColor);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static void Close(Rgb expected, Rgb actual, int tolerance = 4)
    {
        Assert.True(Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance && Math.Abs(expected.B - actual.B) <= tolerance,
                    $"attendu ≈ {expected}, obtenu {actual}");
    }
}
