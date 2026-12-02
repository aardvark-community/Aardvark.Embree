using Aardvark.Base;
using System;

namespace Aardvark.Embree;

/// <summary>
/// Disc geometry - points rendered as view-oriented flat circular discs.
/// Discs are always oriented perpendicular to the viewing direction.
/// </summary>
public class DiscGeometry : EmbreeGeometry
{
    private readonly EmbreeBuffer<Point> m_points;
    private readonly bool m_callerOwnsBuffers;
    private readonly int m_pointCount;
    private readonly int m_offset;

    /// <summary>
    /// Creates disc geometry.
    /// </summary>
    /// <param name="device">Embree device</param>
    /// <param name="points">Points with position and radius</param>
    /// <param name="quality">Build quality</param>
    public DiscGeometry(Device device, ReadOnlyMemory<Point> points, RTCBuildQuality quality)
        : base(device, RTCGeometryType.DiscPoint, quality)
    {
        try
        {
            m_pointCount = points.Length;
            m_points = EmbreeBuffer.Create(device, points);

            // Point vertex buffer (FLOAT4 = x, y, z, radius)
            EmbreeAPI.rtcSetGeometryBuffer(Handle, RTCBufferType.Vertex, 0, RTCFormat.FLOAT4,
                m_points.Handle, 0, (nuint)(sizeof(float) * 4), (nuint)points.Length);
            device.CheckError("DiscGeometry.rtcSetGeometryBuffer(Vertex)");

            // Enable geometry before commit
            EmbreeAPI.rtcEnableGeometry(Handle);
            device.CheckError("DiscGeometry.rtcEnableGeometry");

            Commit();
        }
        catch
        {
            ReleaseResources(true);
            throw;
        }
    }

    /// <summary>
    /// Creates disc geometry from an existing buffer, which stays owned by the caller.
    /// </summary>
    /// <param name="device">Embree device</param>
    /// <param name="pointBuffer">Point buffer</param>
    /// <param name="offset">Index of the first point used</param>
    /// <param name="count">Number of points</param>
    /// <param name="quality">Build quality</param>
    /// <exception cref="ArgumentOutOfRangeException">A range lies outside its buffer.</exception>
    public DiscGeometry(Device device, EmbreeBuffer<Point> pointBuffer, int offset, int count, RTCBuildQuality quality)
        : base(device, RTCGeometryType.DiscPoint, quality, () =>
        {
            pointBuffer.ValidateRange(offset, count, nameof(offset));
        })
    {
        try
        {
            m_callerOwnsBuffers = true;

            m_points = pointBuffer;
            m_pointCount = count;
            m_offset = offset;

            // Note: rtcSetGeometryPrimitiveCount does not exist in Embree 4.
            // The primitive count is determined by the buffer count parameter.

            // Point vertex buffer (FLOAT4 = x, y, z, radius)
            EmbreeAPI.rtcSetGeometryBuffer(Handle, RTCBufferType.Vertex, 0, RTCFormat.FLOAT4,
                m_points.Handle, (nuint)offset * (nuint)(sizeof(float) * 4), (nuint)(sizeof(float) * 4), (nuint)count);
            device.CheckError("DiscGeometry.rtcSetGeometryBuffer(Vertex)");

            // Enable geometry before commit
            EmbreeAPI.rtcEnableGeometry(Handle);
            device.CheckError("DiscGeometry.rtcEnableGeometry");

            Commit();
        }
        catch
        {
            ReleaseResources(true);
            throw;
        }
    }

    /// <summary>
    /// Sets the ray mask for this geometry.
    /// The mask is used to filter rays based on their mask value.
    /// Only rays with (ray.mask &amp; geometry.mask) != 0 will be tested.
    /// </summary>
    public void SetMask(uint mask)
    {
        ThrowIfDisposed();
        EmbreeAPI.rtcSetGeometryMask(Handle, mask);
        m_device.CheckError("DiscGeometry.SetMask");
    }

    /// <summary>
    /// Updates the point buffer with new data.
    /// After calling this, you must call UpdateBuffer(RTCBufferType.Vertex) and Commit().
    /// </summary>
    public unsafe void UpdatePoints(ReadOnlyMemory<Point> points)
    {
        ThrowIfDisposed();
        if (points.Length != m_pointCount)
            throw new ArgumentException($"Point count ({points.Length}) does not match original count ({m_pointCount})", nameof(points));
        var span = points.Span;
        var ptr = (m_points.GetDataPointer() + m_offset);
        for (int i = 0; i < span.Length; i++)
        {
            ptr[i] = span[i];
        }
    }

    /// <summary>
    /// Updates the point buffer with new data from a span (zero-copy).
    /// After calling this, you must call UpdateBuffer(RTCBufferType.Vertex) and Commit().
    /// </summary>
    public unsafe void UpdatePoints(ReadOnlySpan<Point> points)
    {
        ThrowIfDisposed();
        if (points.Length != m_pointCount)
            throw new ArgumentException($"Point count ({points.Length}) does not match original count ({m_pointCount})", nameof(points));
        var ptr = (m_points.GetDataPointer() + m_offset);
        for (int i = 0; i < points.Length; i++)
        {
            ptr[i] = points[i];
        }
    }

    /// <summary>
    /// Gets a pointer to the point buffer data for direct in-place manipulation.
    /// After modifying the data, you must call UpdateBuffer(RTCBufferType.Vertex) and Commit().
    /// </summary>
    public unsafe Point* GetPointDataPointer()
    {
        ThrowIfDisposed();
        return (m_points.GetDataPointer() + m_offset);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        ReleaseResources(disposing);
    }

    // Also used during construction: never dispatch to an override on a partial object.
    private void ReleaseResources(bool disposing)
    {
        // Release the native parent while callback state and buffers are still alive.
        base.Dispose(disposing);
        if (disposing && !m_callerOwnsBuffers)
        {
            m_points?.Dispose();
        }
    }
}
