namespace GuitarTeacher.Interop;

/// <summary>Lot 13: the VST3 instrument (Kontakt...) that plays the song instead of the guide's own voice.</summary>
public interface IInstrumentHost
{
    Task LoadAsync(string vst3Path);
    Task UnloadAsync();
    Task<byte[]> GetStateAsync();
    Task SetStateAsync(byte[] state);
    Task ShowEditorAsync(bool show);
    Task<bool> IsEditorVisibleAsync();
}

/// <summary>
/// <see cref="IInstrumentHost"/> backed by gt_engine.dll. Same rule as <see cref="NativePluginHost"/>:
/// every call on a background thread, one at a time, so the UI thread keeps pumping its messages.
/// </summary>
public sealed class NativeInstrumentHost : IInstrumentHost
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public Task LoadAsync(string vst3Path) => Run(() => Check(NativeMethods.GtInstrumentLoad(vst3Path)));

    public Task UnloadAsync() => Run(NativeMethods.GtInstrumentUnload);

    public Task<byte[]> GetStateAsync() => Run(() =>
    {
        unsafe
        {
            int size = Check(NativeMethods.GtInstrumentGetState(null, 0));
            var state = new byte[size];
            fixed (byte* p = state)
                Check(NativeMethods.GtInstrumentGetState(p, size));
            return state;
        }
    });

    public Task SetStateAsync(byte[] state) => Run(() =>
    {
        unsafe
        {
            fixed (byte* p = state)
                Check(NativeMethods.GtInstrumentSetState(p, state.Length));
        }
    });

    public Task ShowEditorAsync(bool show) => Run(() => Check(NativeMethods.GtInstrumentShowEditor(show ? 1 : 0)));

    public Task<bool> IsEditorVisibleAsync() => Run(() => NativeMethods.GtInstrumentEditorVisible() == 1);

    private async Task Run(Action action) => await Run(() => { action(); return 0; });

    private async Task<T> Run<T>(Func<T> action)
    {
        await gate.WaitAsync();
        try
        {
            return await Task.Run(action);
        }
        finally
        {
            gate.Release();
        }
    }

    private static int Check(int result) => result >= 0 ? result : throw new EngineException(Engine.LastErrorMessage());
}
