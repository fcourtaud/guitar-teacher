namespace GuitarTeacher.App.ViewModels;

/// <summary>A value shown in a ComboBox with its label.</summary>
public sealed record Choice<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
