using CommunityToolkit.Mvvm.Input;
using GuitarTeacher.App.Resources;

namespace GuitarTeacher.App.ViewModels;

/// <summary>Lot 28: the way to the rhythm screen, for a song with strumming written in it.</summary>
public partial class SongViewModel
{
    /// <summary>Raised by « Travailler le rythme »: the main window opens the rhythm screen on the passage.</summary>
    public event Action? RhythmRequested;

    /// <summary>The song has strokes written (strum arrows, pick strokes or muted strums).</summary>
    public bool HasStrumming => Song?.Events.Any(e => e.IsStrum) == true;

    /// <summary>The button's tip; without strokes written, why it cannot be used (the button stays in sight).</summary>
    public string WorkRhythmTip => HasStrumming ? Ui.Strum_TravaillerRythmeTip : Ui.Strum_AucunGrattage;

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
