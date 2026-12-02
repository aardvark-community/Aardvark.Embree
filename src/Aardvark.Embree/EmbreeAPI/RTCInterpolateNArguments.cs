using System;
using System.Runtime.InteropServices;

namespace Aardvark.Embree;

/// <summary>
/// Arguments for rtcInterpolateN (Embree 4).
/// Outputs are written in SOA layout: value k of element i is stored at index k * N + i.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct RTCInterpolateNArguments
{
    /// <summary>Geometry handle to interpolate on</summary>
    public IntPtr geometry;

    /// <summary>Pointer to N ints: -1 marks a valid element, 0 an invalid one. IntPtr.Zero treats all elements as valid.</summary>
    public IntPtr valid;

    /// <summary>Pointer to N primitive IDs</summary>
    public IntPtr primIDs;

    /// <summary>Pointer to N barycentric u coordinates</summary>
    public IntPtr u;

    /// <summary>Pointer to N barycentric v coordinates</summary>
    public IntPtr v;

    /// <summary>Number of elements; must be divisible by 4</summary>
    public uint N;

    /// <summary>Type of buffer to interpolate (Vertex or VertexAttribute)</summary>
    public RTCBufferType bufferType;

    /// <summary>Buffer slot index</summary>
    public uint bufferSlot;

    /// <summary>Output for N * valueCount interpolated values (IntPtr.Zero if not needed)</summary>
    public IntPtr P;

    /// <summary>Output for first order derivatives in u (IntPtr.Zero if not needed)</summary>
    public IntPtr dPdu;

    /// <summary>Output for first order derivatives in v (IntPtr.Zero if not needed)</summary>
    public IntPtr dPdv;

    /// <summary>Output for second order derivatives d²P/du² (IntPtr.Zero if not needed)</summary>
    public IntPtr ddPdudu;

    /// <summary>Output for second order derivatives d²P/dv² (IntPtr.Zero if not needed)</summary>
    public IntPtr ddPdvdv;

    /// <summary>Output for second order derivatives d²P/dudv (IntPtr.Zero if not needed)</summary>
    public IntPtr ddPdudv;

    /// <summary>Number of float values to interpolate per element</summary>
    public uint valueCount;
}
