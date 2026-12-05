using FFmpeg.AutoGen;
using FFmpeg.Unsafe;

namespace FFmpeg.HW;

/// <summary>
/// Represents a hardware device context in FFmpeg, encapsulating the buffer reference for hardware acceleration.
/// </summary>
public unsafe class DeviceContext : IDisposable, IEquatable<DeviceContext?>, IAVPointer<_AVHWDeviceContext>
{
    /// <summary>
    /// A pointer to the FFmpeg buffer reference that holds the hardware device context data.
    /// </summary>
    internal AutoGen._AVBufferRef* buffer;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeviceContext"/> class by creating a reference to the provided buffer.
    /// </summary>
    /// <param name="buffer">A pointer to the <see cref="AutoGen._AVBufferRef"/> buffer reference.</param>
    internal DeviceContext(AutoGen._AVBufferRef* buffer) =>
        // Increase the reference count for the buffer
        this.buffer = buffer;

    /// <summary>
    /// Creates and initializes a hardware device context of the given type, for example to share
    /// one device between several decoders or filters
    /// (see <see cref="Codecs.CodecContext.HardwareDeviceContext"/> and <see cref="Filters.FilterContext.HwDeviceContext"/>).
    /// </summary>
    /// <param name="type">The type of hardware device to create.</param>
    /// <param name="device">
    /// A type-specific string identifying the device to open (e.g. an adapter index for D3D11VA or a
    /// DRM node for VAAPI), or <see langword="null"/> for the default device.
    /// </param>
    /// <returns>The created device context. Dispose it to release this reference.</returns>
    /// <exception cref="ArgumentException"><paramref name="type"/> is <see cref="DeviceType.None"/>.</exception>
    /// <exception cref="FFmpegException">The device could not be created, e.g. because it is not available on this system.</exception>
    public static DeviceContext Create(DeviceType type, string? device = null)
    {
        if (type == DeviceType.None)
            throw new ArgumentException("A hardware device type is required.", nameof(type));
        AutoGen._AVBufferRef* buffer = null;
        ((Utils.AVResult32)ffmpeg.av_hwdevice_ctx_create(&buffer, (_AVHWDeviceType)type, device, null, 0)).ThrowIfError();
        return new DeviceContext(buffer);
    }

    /// <summary>
    /// Gets the type of the hardware device, or <see cref="DeviceType.None"/> once disposed.
    /// </summary>
    public DeviceType DeviceType => buffer == null ? DeviceType.None : (DeviceType)((_AVHWDeviceContext*)buffer->data)->type;

    unsafe _AVHWDeviceContext* IAVPointer<_AVHWDeviceContext>.Pointer => (buffer == null) ? null : (_AVHWDeviceContext*)buffer->data;

    /// <summary>
    /// Releases the resources used by this <see cref="DeviceContext"/> instance and un-references the buffer.
    /// </summary>
    public void Dispose()
    {
        Release();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Releases the buffer reference if <see cref="Dispose()"/> was not called.
    /// </summary>
    ~DeviceContext() => Release();

    private void Release()
    {
        // Un-reference the buffer when disposing the object
        AutoGen._AVBufferRef* buf = buffer;
        buffer = null;
        ffmpeg.av_buffer_unref(&buf);
    }

    // The referenced native context, or null once disposed.
    private nint Data => buffer == null ? 0 : (nint)buffer->data;

    /// <summary>
    /// Determines whether the specified object is equal to the current <see cref="DeviceContext"/>.
    /// </summary>
    /// <param name="obj">The object to compare with the current <see cref="DeviceContext"/>.</param>
    /// <returns>true if the specified object is equal to the current <see cref="DeviceContext"/>; otherwise, false.</returns>
    public override bool Equals(object? obj) => Equals(obj as DeviceContext);

    /// <summary>
    /// Determines whether the specified <see cref="DeviceContext"/> is equal to the current one.
    /// </summary>
    /// <param name="other">The <see cref="DeviceContext"/> to compare with.</param>
    /// <returns>true if the specified <see cref="DeviceContext"/> is equal to the current one; otherwise, false.</returns>
    public bool Equals(DeviceContext? other) =>
        // Compare the data pointers of the buffers (null-safe: either side may be disposed).
        other is not null && (ReferenceEquals(this, other) || (Data != 0 && Data == other.Data));

    /// <summary>
    /// Returns a hash code for the current <see cref="DeviceContext"/>.
    /// </summary>
    /// <returns>A hash code for the current <see cref="DeviceContext"/>.</returns>
    public override int GetHashCode() => HashCode.Combine(Data);

    /// <summary>
    /// Determines whether two <see cref="DeviceContext"/> instances are equal.
    /// </summary>
    /// <param name="left">The first <see cref="DeviceContext"/> to compare.</param>
    /// <param name="right">The second <see cref="DeviceContext"/> to compare.</param>
    /// <returns>true if the specified instances are equal; otherwise, false.</returns>
    public static bool operator ==(DeviceContext? left, DeviceContext? right) => EqualityComparer<DeviceContext?>.Default.Equals(left, right);

    /// <summary>
    /// Determines whether two <see cref="DeviceContext"/> instances are not equal.
    /// </summary>
    /// <param name="left">The first <see cref="DeviceContext"/> to compare.</param>
    /// <param name="right">The second <see cref="DeviceContext"/> to compare.</param>
    /// <returns>true if the specified instances are not equal; otherwise, false.</returns>
    public static bool operator !=(DeviceContext? left, DeviceContext? right) => !(left == right);

}

