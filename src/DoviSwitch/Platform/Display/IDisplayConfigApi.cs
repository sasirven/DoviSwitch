namespace DoviSwitch.Platform.Display;

/// <summary>The user32 DisplayConfig functions, so packet building and parsing can be tested without hardware.</summary>
internal interface IDisplayConfigApi
{
    /// <summary>Lists the targets of the active display paths (<c>QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS)</c>).</summary>
    /// <returns>The active targets, or an empty list when Windows cannot report them.</returns>
    IReadOnlyList<DisplayTarget> GetActiveTargets();

    /// <summary>Sends a <c>DisplayConfigGetDeviceInfo</c> request packet, filled in place.</summary>
    /// <param name="packet">Request packet starting with its header.</param>
    /// <returns>Win32 error code, 0 on success.</returns>
    int GetDeviceInfo(Span<byte> packet);

    /// <summary>Sends a <c>DisplayConfigSetDeviceInfo</c> request packet.</summary>
    /// <param name="packet">Request packet starting with its header.</param>
    /// <returns>Win32 error code, 0 on success.</returns>
    int SetDeviceInfo(Span<byte> packet);
}
