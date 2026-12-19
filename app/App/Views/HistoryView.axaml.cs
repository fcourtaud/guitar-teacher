using Avalonia.Controls;
using GuitarTeacher.App.ViewModels;

namespace GuitarTeacher.App.Views;

public partial class HistoryView : UserControl
{
    /// <summary>Height of a row of the lists, spacing included (lot 19: the lists go page by page).</summary>
    private const double SessionRow = 46, SongRow = 56;

    public HistoryView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Height < 720);
        RecentList.SizeChanged += (_, _) => FitLists();
        SongList.SizeChanged += (_, _) => FitLists();
        DataContextChanged += (_, _) => FitLists();
    }

    // Each list holds as many rows as fit: no scrolling.
    private void FitLists()
    {
        if (DataContext is not HistoryViewModel vm)
            return;
        if (RecentList.Bounds.Height > 0)
            vm.RecentPages.PageSize = Math.Max(1, (int)((RecentList.Bounds.Height + 6) / SessionRow));
        if (SongList.Bounds.Height > 0)
            vm.SongPages.PageSize = Math.Max(1, (int)((SongList.Bounds.Height + 6) / SongRow));
    }
}
