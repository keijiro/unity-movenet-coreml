using System;
using System.Runtime.InteropServices;

namespace MoveNet.CoreML {

internal static class NativePlugin
{
    const string Library = "MoveNetPlugin";
    // MNState returns the native enum as an int. Its ordinals are part of the ABI.
    internal enum State { Loading, Idle, InFlight, Complete, Failed }

    [DllImport(Library)] internal static extern IntPtr MNCreateWithOptions
        (IntPtr texture, MoveNetModel model, MoveNetComputeUnits computeUnits);
    [DllImport(Library)] internal static extern void MNRelease(IntPtr session);
    [DllImport(Library)] internal static extern IntPtr MNGetRenderEvent();
    [DllImport(Library)] internal static extern IntPtr MNBegin(IntPtr session);
    [DllImport(Library)] internal static extern State MNState(IntPtr session);
    [DllImport(Library)] internal static extern IntPtr MNError(IntPtr session);
    [DllImport(Library)] internal static extern void MNRead
        (IntPtr session, [Out] float[] points, out double milliseconds);
}

} // namespace MoveNet.CoreML
