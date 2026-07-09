namespace B16BufferC.Web.Models;

public record UnitState
{
    public string DeviceName { get; init; } = "";
    public int UnitId { get; init; }
    public bool PortExists { get; init; }
    public bool CarrierPresent { get; init; }
    public string? CarrierId { get; init; }
    public bool UnitAlarm { get; init; }
}
