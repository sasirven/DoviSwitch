namespace DoviSwitch.Core.Tracing;

/// <summary>A meaningful <c>DolbyVisionPlugin.dll</c> trace message.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="MonitorKey">Device path of the monitor now rendering the stream; empty unless <see cref="DoviEventKind.MonitorChanged" />.</param>
internal readonly record struct DoviTraceEvent(DoviEventKind Kind, string MonitorKey = "");
