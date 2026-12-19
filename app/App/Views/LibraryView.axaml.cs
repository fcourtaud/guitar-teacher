using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Songs;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.Views;

public partial class LibraryView : UserControl
{
    /// <summary>Smallest card, in pixels: the grid holds as many as fit, one page at a time.</summary>
    private const double CardWidth = 250, CardHeight = 140, Gap = 14;

    /// <summary>Below this height the screen is compact (lot 19): the resume card loses its chart.</summary>
    private const double CompactHeight = 720;

    public LibraryView()
    {
        InitializeComponent();
        CardsArea.SizeChanged += (_, _) => FitCards();
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Height < CompactHeight);
        DataContextChanged += (_, _) => FitCards();
    }

    // The page holds as many cards as fit: no scrolling (lot 19).
    private void FitCards()
    {
        var size = CardsArea.Bounds.Size;
        if (ViewModel is not { } vm || size.Width <= 0 || size.Height <= 0)
            return;
        int columns = Math.Clamp((int)((size.Width + Gap) / (CardWidth + Gap)), 1, 5);
        int rows = Math.Clamp((int)((size.Height + Gap) / (CardHeight + Gap)), 1, 4);
        if (Cards.ItemsPanelRoot is UniformGrid grid)
        {
            grid.Columns = columns;
            grid.Rows = rows;
        }
        vm.Pages.PageSize = columns * rows;
    }

    private LibraryViewModel? ViewModel => DataContext as LibraryViewModel;

    // The card's context menu lives in a popup: the line comes from its DataContext, the commands from this view's.
    private void OnPlayMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: LibraryViewModel.LibraryLine line } && ViewModel is { } vm)
            vm.PlayCommand.Execute(line);
    }

    private void OnRemoveMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: LibraryViewModel.LibraryLine line } && ViewModel is { } vm)
            vm.RemoveCommand.Execute(line);
    }

    private async void OnAddClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Ui.LibraryViewCs_AjouterMorceauxBibliotheque,
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType(Ui.LibraryViewCs_Tablatures) { Patterns = SongLoader.Extensions.Select(x => "*" + x).ToList() },
            ],
        });
        foreach (var file in files)
            if (file.TryGetLocalPath() is { } path)
                vm.AddFile(path);
    }
}
