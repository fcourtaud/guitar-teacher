using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.Core.Songs;

namespace GuitarTeacher.App.Views;

public partial class LibraryView : UserControl
{
    public LibraryView()
    {
        InitializeComponent();
    }

    private LibraryViewModel? ViewModel => DataContext as LibraryViewModel;

    private async void OnAddClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } vm || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Ajouter des morceaux à la bibliothèque",
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("Tablatures") { Patterns = SongLoader.Extensions.Select(x => "*" + x).ToList() },
            ],
        });
        foreach (var file in files)
            if (file.TryGetLocalPath() is { } path)
                vm.AddFile(path);
    }

    private void OnSongDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel is { SelectedSong: { } song } vm)
            vm.PlayCommand.Execute(song);
    }
}
