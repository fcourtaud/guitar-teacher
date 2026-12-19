using Avalonia.Controls;

namespace GuitarTeacher.App.Views;

public partial class TunerView : UserControl
{
    public TunerView()
    {
        InitializeComponent();
        // Below this height the screen is compact (lot 19): smaller string tiles.
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Height < 720);
    }
}
