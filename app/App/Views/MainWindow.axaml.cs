using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using GuitarTeacher.App.ViewModels;

namespace GuitarTeacher.App.Views;

public partial class MainWindow : Window
{
    private MainWindowViewModel? viewModel;
    private WindowState stateBeforeFullScreen = WindowState.Normal;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Attach(DataContext as MainWindowViewModel);
        // Tunnel: the keys of the full-screen mode reach the window before any focused control.
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    private void Attach(MainWindowViewModel? vm)
    {
        if (viewModel is not null)
            viewModel.PropertyChanged -= OnViewModelChanged;
        viewModel = vm;
        if (vm is not null)
            vm.PropertyChanged += OnViewModelChanged;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.IsFullScreen) || viewModel is null)
            return;
        if (viewModel.IsFullScreen)
        {
            stateBeforeFullScreen = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState;
            Screens.Margin = new Thickness(0);
            WindowState = WindowState.FullScreen;
        }
        else
        {
            Screens.Margin = new Thickness(24, 20, 24, 16);
            WindowState = stateBeforeFullScreen;
        }
    }

    // Space and Home act on the song screen while a song runs or waits to go on (lot 26), M and Escape in
    // full screen; never while typing in a text box (Home and Space belong to it then).
    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1 && viewModel is not null)
        {
            viewModel.OpenHelpCommand.Execute(null);
            e.Handled = true;
            return;
        }
        if (viewModel?.Song is not { } song)
            return;
        if (e.Key == Key.F11 && viewModel.IsSongScreen && song.HasSong)
        {
            song.IsFullScreen = !song.IsFullScreen;
            e.Handled = true;
            return;
        }
        if (!viewModel.IsSongScreen || IsTyping())
            return;
        switch (e.Key)
        {
            case Key.Space when e.KeyModifiers == KeyModifiers.None:
                // Handled here, in the tunnel: a focused button does not get it as a click as well.
                e.Handled = song.HandleSpace();
                return;
            case Key.Home when e.KeyModifiers == KeyModifiers.None && song.HasSong:
                song.RequestRestart();
                e.Handled = true;
                return;
            case Key.Escape when song.IsAskingRestart:
                song.CancelRestartCommand.Execute(null);
                e.Handled = true;
                return;
        }
        if (!song.IsFullScreen)
            return;
        switch (e.Key)
        {
            case Key.Escape:
                song.IsFullScreen = false;
                e.Handled = true;
                break;
            case Key.M:
                song.ShowFretboard = !song.ShowFretboard;
                e.Handled = true;
                break;
        }
    }

    /// <summary>The keyboard focus is in a field that takes text (a text box, a number box).</summary>
    private bool IsTyping() => FocusManager?.GetFocusedElement() is TextBox;
}
