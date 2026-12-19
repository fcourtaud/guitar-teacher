namespace GuitarTeacher.Core.Editing;

/// <summary>
/// Undo and redo for a text edited both by hand and by commands: each state is a full copy of the
/// text (tablatures are small). Typing is recorded when the text is checked, commands record the
/// text before and after them.
/// </summary>
public sealed class EditHistory(int limit = 200)
{
    private readonly List<string> states = [];
    private int index = -1;

    /// <summary>Forgets everything: a new document starts from <paramref name="text"/>.</summary>
    public void Reset(string text)
    {
        states.Clear();
        states.Add(text);
        index = 0;
    }

    /// <summary>Records a state (nothing when it is the current one). What could be redone is dropped.</summary>
    public void Record(string text)
    {
        if (index >= 0 && states[index] == text)
            return;
        states.RemoveRange(index + 1, states.Count - index - 1);
        states.Add(text);
        index = states.Count - 1;
        if (states.Count > limit)
        {
            states.RemoveAt(0);
            index--;
        }
    }

    public bool CanUndo(string current) => index > 0 || (index == 0 && states[0] != current);

    public bool CanRedo => index >= 0 && index < states.Count - 1;

    /// <summary>The text before <paramref name="current"/> (typing not yet recorded counts as a state); null when none.</summary>
    public string? Undo(string current)
    {
        Record(current);
        if (index <= 0)
            return null;
        index--;
        return states[index];
    }

    public string? Redo()
    {
        if (!CanRedo)
            return null;
        index++;
        return states[index];
    }
}
