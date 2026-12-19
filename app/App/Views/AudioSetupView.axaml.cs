using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.Views;

public partial class AudioSetupView : UserControl
{
    public AudioSetupView()
    {
        InitializeComponent();
        // Below this height the screen is compact (lot 19): secondary lines fold into tooltips.
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Height < 720);
    }

    private async void OnSimulateInputClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not AudioSetupViewModel vm || TopLevel.GetTopLevel(this) is not { } top)
            return;

        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Ui.AudioSetupViewCs_FichierWavRejouerCommeEntree,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(Ui.AudioSetupViewCs_FichiersWav) { Patterns = ["*.wav"] }],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            vm.SimulateInput(path);
    }
}
