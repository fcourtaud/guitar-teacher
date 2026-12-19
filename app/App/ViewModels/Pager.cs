using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GuitarTeacher.App.ViewModels;

/// <summary>
/// Lot 19: a long list shown one page at a time, as no screen ever scrolls. The view sets the page
/// size from the room it has; a new list (filter, search) goes back to the first page.
/// </summary>
public sealed partial class Pager<T> : ObservableObject
{
    private IReadOnlyList<T> all = [];

    /// <summary>The items of the current page.</summary>
    public ObservableCollection<T> Items { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText), nameof(HasPages))]
    [NotifyCanExecuteChangedFor(nameof(PreviousCommand), nameof(NextCommand))]
    private int page;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText), nameof(HasPages))]
    [NotifyCanExecuteChangedFor(nameof(PreviousCommand), nameof(NextCommand))]
    private int pageSize = 8;

    public int Count => all.Count;

    public int PageCount => Math.Max(1, (all.Count + PageSize - 1) / Math.Max(1, PageSize));

    /// <summary>« 1 / 3 ».</summary>
    public string PageText => $"{Page + 1} / {PageCount}";

    /// <summary>More than one page: the arrows are worth showing.</summary>
    public bool HasPages => PageCount > 1;

    /// <summary>Replaces the list and goes back to the first page.</summary>
    public void SetItems(IReadOnlyList<T> items, bool keepPage = false)
    {
        all = items;
        OnPropertyChanged(nameof(Count));
        int wanted = keepPage ? Math.Min(Page, PageCount - 1) : 0;
        if (Page != wanted)
            Page = wanted; // fills the page
        else
            Fill();
        OnPropertyChanged(nameof(PageText));
        OnPropertyChanged(nameof(HasPages));
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
    }

    partial void OnPageChanged(int value) => Fill();

    partial void OnPageSizeChanged(int value)
    {
        if (value < 1)
        {
            PageSize = 1;
            return;
        }
        if (Page > PageCount - 1)
            Page = PageCount - 1;
        else
            Fill();
    }

    /// <summary>Shows the page holding <paramref name="item"/> (when it is in the list).</summary>
    public void ShowPageOf(T item)
    {
        int index = all.ToList().IndexOf(item);
        if (index >= 0)
            Page = index / PageSize;
    }

    private bool CanGoBack() => Page > 0;

    private bool CanGoOn() => Page < PageCount - 1;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Previous() => Page--;

    [RelayCommand(CanExecute = nameof(CanGoOn))]
    private void Next() => Page++;

    private void Fill()
    {
        Items.Clear();
        foreach (var item in all.Skip(Page * PageSize).Take(PageSize))
            Items.Add(item);
    }
}
