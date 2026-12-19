using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using GuitarTeacher.App.ViewModels;
using GuitarTeacher.App.Resources;
using GuitarTeacher.Core.Localization;

namespace GuitarTeacher.App.Views;

public partial class ImportView : UserControl
{
    private readonly DispatcherTimer resizeDebounce;

    public ImportView()
    {
        InitializeComponent();
        // Below this height the screen is compact (lot 19).
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Height < 720);
        resizeDebounce = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) => RenderNow());
        RenderScroller.SizeChanged += (_, _) => RenderSoon();
        // A tablature opened while another screen shows (a recording's draft) renders once this one is laid out.
        AttachedToVisualTree += (_, _) => RenderSoon();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is ImportViewModel vm)
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ImportViewModel.Song))
                        RenderSoon();
                };
        };
    }

    private void RenderSoon()
    {
        resizeDebounce.Stop();
        resizeDebounce.Start();
    }

    private void RenderNow()
    {
        resizeDebounce.Stop();
        if (DataContext is ImportViewModel vm && TopLevel.GetTopLevel(this) is { } top)
            _ = vm.RenderAsync(RenderScroller.Bounds.Width - 20, top.RenderScaling);
    }

    private async void OnChooseClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ImportViewModel vm || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Ui.ImportViewCs_PartitionProfesseur,
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(Ui.ImportViewCs_PdfOuPhoto) { Patterns = ["*.pdf", "*.png", "*.jpg", "*.jpeg"] },
            ],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            await vm.OpenAsync(path);
    }
}
