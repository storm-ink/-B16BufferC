namespace B16BufferC.Core.Models;

/// <summary>Carrier 领域模型 — SVID 15 EnhancedCarriers</summary>
public sealed class CarrierInfo
{
    public string CarrierId { get; set; } = string.Empty;
    public string CarrierLocation { get; set; } = string.Empty;
    public CarrierState State { get; set; } = CarrierState.INSTALLED;
    public int UnitId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public int IdReadStatus { get; set; }
    public DateTimeOffset InstalledAt { get; set; }
    public DateTimeOffset? StoredAt { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }

    public bool IsPresent => State != CarrierState.INSTALLED || !string.IsNullOrEmpty(CarrierId);
}
