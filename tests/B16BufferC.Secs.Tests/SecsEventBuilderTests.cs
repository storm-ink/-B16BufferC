using B16BufferC.Core;
using B16BufferC.Secs;
using Xunit;

namespace B16BufferC.Secs.Tests;

public class SecsEventBuilderTests
{
    [Fact]
    public void GetCEID_PositionSensorRisingEdge_ReturnsCarrierInstalled()
    {
        var ceid = SecsEventBuilder.GetCEIDFromFieldChange("PositionSensor", false, true);
        Assert.Equal(CEID.CarrierInstalled, ceid);
    }

    [Fact]
    public void GetCEID_PositionSensorFallingEdge_ReturnsCarrierRemoved()
    {
        var ceid = SecsEventBuilder.GetCEIDFromFieldChange("PositionSensor", true, false);
        Assert.Equal(CEID.CarrierRemoved, ceid);
    }

    [Fact]
    public void GetCEID_AlarmCodeRising_ReturnsAlarmSet()
    {
        var ceid = SecsEventBuilder.GetCEIDFromFieldChange("AlarmCode", 0, 1015);
        Assert.Equal(CEID.AlarmSet, ceid);
    }

    [Fact]
    public void GetCEID_AlarmCodeCleared_ReturnsAlarmCleared()
    {
        var ceid = SecsEventBuilder.GetCEIDFromFieldChange("AlarmCode", 1015, 0);
        Assert.Equal(CEID.AlarmCleared, ceid);
    }

    [Fact]
    public void GetCEID_SCStatePausedToAuto_ReturnsAutoCompleted()
    {
        var ceid = SecsEventBuilder.GetCEIDFromFieldChange("SCState", 2, 3);
        Assert.Equal(CEID.SCAutoCompleted, ceid);
    }
}
