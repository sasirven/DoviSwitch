using Windows.Win32.Foundation;

namespace DoviSwitch.Platform.Display;

/// <summary>A DisplayConfig target: the adapter LUID and the target id on that adapter.</summary>
internal sealed record DisplayTarget(long AdapterId, uint TargetId)
{
    /// <summary>Initializes a new instance of the <see cref="DisplayTarget" /> class from a Win32 adapter LUID.</summary>
    /// <param name="adapterId">Adapter LUID reported by DisplayConfig.</param>
    /// <param name="targetId">Target id on that adapter.</param>
    public DisplayTarget(LUID adapterId, uint targetId)
        : this(((long)adapterId.HighPart << 32) | adapterId.LowPart, targetId)
    {
    }

    /// <summary>Gets the adapter id as the LUID DisplayConfig requests expect.</summary>
    public LUID AdapterLuid => new() { LowPart = (uint)AdapterId, HighPart = (int)(AdapterId >> 32) };
}
