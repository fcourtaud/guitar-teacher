using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using GuitarTeacher.App.ViewModels;

namespace GuitarTeacher.App.Views;

public partial class AudioSetupView : UserControl
{
    public AudioSetupView()
    {
        InitializeComponent();
    }

    private async void OnSimulateInputClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not AudioSetupViewModel vm || TopLevel.GetTopLevel(this) is not { } top)
            return;

        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Fichier WAV à rejouer comme entrée guitare",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Fichiers WAV") { Patterns = ["*.wav"] }],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            vm.SimulateInput(path);
    }
}
