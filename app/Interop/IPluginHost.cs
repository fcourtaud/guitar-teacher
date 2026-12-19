namespace GuitarTeacher.Interop;

/// <summary>The effect plugin of the engine (Guitar Rig), fakeable in tests.</summary>
public interface IPluginHost
{
    Task LoadAsync(string vst3Path);
    Task UnloadAsync();
    Task<byte[]> GetStateAsync();
    Task SetStateAsync(byte[] state);
    Task ShowEditorAsync(bool show);
    void SetBypass(bool bypass);
}

/// <summary>
/// <see cref="IPluginHost"/> backed by gt_engine.dll. Every call runs on a background thread, one at
/// a time: the UI thread (a COM single-threaded apartment) must keep pumping its messages while a
/// plugin loads, or a plugin such as Guitar Rig can wait on it forever (seen from a blocked STA thread).
/// </summary>
public sealed class NativePluginHost : IPluginHost
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public Task LoadAsync(string vst3Path) => Run(() => Check(NativeMethods.GtPluginLoad(vst3Path)));

    public Task UnloadAsync() => Run(NativeMethods.GtPluginUnload);

    public Task<byte[]> GetStateAsync() => Run(() =>
    {
        unsafe
        {
            int size = Check(NativeMethods.GtPluginGetState(null, 0));
            var state = new byte[size];
            fixed (byte* p = state)
                Check(NativeMethods.GtPluginGetState(p, size));
            return state;
        }
    });

    public Task SetStateAsync(byte[] state) => Run(() =>
    {
        unsafe
        {
            fixed (byte* p = state)
                Check(NativeMethods.GtPluginSetState(p, state.Length));
        }
    });

    public Task ShowEditorAsync(bool show) => Run(() => Check(NativeMethods.GtPluginShowEditor(show ? 1 : 0)));

    public void SetBypass(bool bypass) => NativeMethods.GtPluginSetBypass(bypass ? 1 : 0);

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
