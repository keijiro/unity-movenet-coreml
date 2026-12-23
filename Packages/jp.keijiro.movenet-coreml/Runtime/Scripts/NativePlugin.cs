using System;
using System.Runtime.InteropServices;

namespace MoveNet.CoreML {

internal static class NativePlugin
{
#if UNITY_IOS && !UNITY_EDITOR
    // iOS links the static library into the app itself.
    const string Library = "__Internal";
#else
    const string Library = "MoveNetPlugin";
#endif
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
