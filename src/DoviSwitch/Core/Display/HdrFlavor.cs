namespace DoviSwitch.Core.Display;

/// <summary>HDR output mode of a Dolby Vision capable monitor, as stored by the Windows DisplayConfig API.</summary>
internal enum HdrFlavor : uint
{
    Hdr10 = 1,
    DolbyVision = 2,
}
