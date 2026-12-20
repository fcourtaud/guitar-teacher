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
        DataContextChanged += (_, _) =>
        {
            FitCards();
            OnViewModelChanged();
        };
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

    // Lot 23: the card's « … » menu and context menu.
    private void OnDeleteMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: LibraryViewModel.LibraryLine line } && ViewModel is { } vm)
            vm.DeleteCommand.Execute(line);
    }

    private void OnExportMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: LibraryViewModel.LibraryLine line } && ViewModel is { } vm)
            vm.ExportOneCommand.Execute(line);
    }

    private void OnShowFileMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: LibraryViewModel.LibraryLine line } && ViewModel is { } vm)
            vm.ShowFileCommand.Execute(line);
    }

    // Lot 25: tags and collections, from the card's menus.
    private void OnTagsMenuClick(object? sender, RoutedEventArgs e) => OnLine(sender, (vm, line) => vm.EditTagsCommand.Execute(line));

    private void OnCollectionMenuClick(object? sender, RoutedEventArgs e) => OnLine(sender, (vm, line) => vm.AddToCollectionCommand.Execute(line));

    private void OnMoveUpMenuClick(object? sender, RoutedEventArgs e) => OnLine(sender, (vm, line) => vm.MoveUpCommand.Execute(line));

    private void OnMoveDownMenuClick(object? sender, RoutedEventArgs e) => OnLine(sender, (vm, line) => vm.MoveDownCommand.Execute(line));

    private void OnRemoveFromCollectionMenuClick(object? sender, RoutedEventArgs e) =>
        OnLine(sender, (vm, line) => vm.RemoveFromCollectionCommand.Execute(line));

    private void OnLine(object? sender, Action<LibraryViewModel, LibraryViewModel.LibraryLine> action)
    {
        if (sender is MenuItem { DataContext: LibraryViewModel.LibraryLine line } && ViewModel is { } vm)
            action(vm, line);
    }

    // Enter adds the tag typed, or creates the collection named.
    private void OnNewTagKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key != Avalonia.Input.Key.Enter || ViewModel is not { } vm)
            return;
        if (sender is AutoCompleteBox box)
            vm.NewTag = box.Text ?? "";
        vm.AddTagCommand.Execute(null);
        e.Handled = true;
    }

    private void OnNewCollectionKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key != Avalonia.Input.Key.Enter || ViewModel is not { } vm)
            return;
        vm.CreateCollectionCommand.Execute(null);
        e.Handled = true;
    }

    // Lot 23: the file pickers the export and the import ask for.
    private void OnViewModelChanged()
    {
        if (ViewModel is not { } vm)
            return;
        vm.PickExportPath = async suggested =>
        {
            if (TopLevel.GetTopLevel(this) is not { } top)
                return null;
            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Ui.LibraryVm_ExportTitreSelecteur,
                SuggestedFileName = suggested,
                DefaultExtension = "zip",
                FileTypeChoices = [new FilePickerFileType(Ui.LibraryVm_TypeZip) { Patterns = ["*.zip"] }],
            });
            return file?.TryGetLocalPath();
        };
        vm.PickImportZip = async () =>
        {
            if (TopLevel.GetTopLevel(this) is not { } top)
                return null;
            var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = Ui.LibraryVm_ImportTitreSelecteur,
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(Ui.LibraryVm_TypeZip) { Patterns = ["*.zip"] }],
            });
            return files.Count > 0 ? files[0].TryGetLocalPath() : null;
        };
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
