using Avalonia.Threading;
using GuitarTeacher.Interop;

namespace GuitarTeacher.App.Services;

/// <summary>Reads the engine event queue on the UI thread about every 15 ms and dispatches the events.</summary>
public sealed class EngineEventPump : IDisposable
{
    private readonly GtEvent[] buffer = new GtEvent[512];
    private readonly DispatcherTimer timer;
    private readonly List<EngineEventHandler> handlers = [];

    public delegate void EngineEventHandler(in GtEvent e);

    public EngineEventPump()
    {
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(15), DispatcherPriority.Background, (_, _) => Pump());
    }

    public void Subscribe(EngineEventHandler handler) => handlers.Add(handler);

    public void Start() => timer.Start();

    public void Dispose() => timer.Stop();

    private void Pump()
    {
        int count;
        do
        {
            count = Engine.PollEvents(buffer);
            for (int i = 0; i < count; i++)
                foreach (var handler in handlers)
                    handler(in buffer[i]);
        } while (count == buffer.Length);
    }
}
