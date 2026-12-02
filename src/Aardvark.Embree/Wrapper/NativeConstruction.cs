using System;
using System.Runtime.CompilerServices;
using System.Threading;

[assembly: InternalsVisibleTo("Aardvark.Embree.Tests")]

namespace Aardvark.Embree;

// Test observations follow the current execution context; parallel queries and other
// tests never share a fault injector. All checkpoints run in managed wrapper code.
internal static class NativeConstruction
{
    internal readonly struct Event(string kind, IntPtr handle, string checkpoint = null)
    {
        internal readonly string Kind = kind;
        internal readonly IntPtr Handle = handle;
        internal readonly string Checkpoint = checkpoint;
    }

    private static readonly AsyncLocal<Action<Event>> s_observer = new();

    internal static IDisposable Observe(Action<Event> observer)
    {
        var previous = s_observer.Value;
        s_observer.Value = observer;
        return new Observation(previous);
    }

    private sealed class Observation(Action<Event> previous) : IDisposable
    {
        public void Dispose() => s_observer.Value = previous;
    }

    internal static void Acquired(string kind, IntPtr handle)
    {
        if (handle != IntPtr.Zero) s_observer.Value?.Invoke(new Event(kind, handle));
    }

    internal static void Released(string kind, IntPtr handle)
    {
        if (handle != IntPtr.Zero) s_observer.Value?.Invoke(new Event(kind, handle, "released"));
    }

    internal static void Checkpoint(string name)
        => s_observer.Value?.Invoke(new Event(null, IntPtr.Zero, name));
}
