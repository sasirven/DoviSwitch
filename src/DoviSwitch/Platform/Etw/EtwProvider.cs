namespace DoviSwitch.Platform.Etw;

/// <summary>An ETW provider to enable, with the level and keywords to collect.</summary>
internal sealed record EtwProvider(Guid Id, byte Level, ulong Keywords);
