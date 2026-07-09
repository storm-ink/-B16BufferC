namespace B16BufferC.Core.Models;

/// <summary>告警领域模型 — SVID 3 AlarmSet + S5F1</summary>
public sealed class AlarmInfo
{
    public int AlarmCode { get; set; }
    public string AlarmText { get; set; } = string.Empty;
    public int UnitId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? ClearedAt { get; set; }
}
