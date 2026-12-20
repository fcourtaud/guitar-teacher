using CommunityToolkit.Mvvm.Input;

namespace GuitarTeacher.App.ViewModels;

/// <summary>Lot 28: the way to the rhythm screen, for a song with strumming written in it.</summary>
public partial class SongViewModel
{
    /// <summary>Raised by « Travailler le rythme »: the main window opens the rhythm screen on the passage.</summary>
    public event Action? RhythmRequested;

    /// <summary>The song has strokes written (strum arrows, pick strokes or muted strums).</summary>
    public bool HasStrumming => Song?.Events.Any(e => e.IsStrum) == true;

    [RelayCommand]
    private void WorkRhythm()
    {
        if (!HasStrumming)
            return;
        if (IsPlaying)
            transport?.Pause();
        IsFullScreen = false;
        RhythmRequested?.Invoke();
    }
}
