using B16BufferC.Core.Models;
using Xunit;

namespace B16BufferC.Core.Tests;

public class PlcUnitDataTests
{
    private const string ValidJson = @"[{
        ""devicename"": ""buffer01"",
        ""unit_id"": 1,
        ""port_exists"": true,
        ""device_status"": ""ONLINE"",
        ""unit_service_status"": ""IN_SERVICE"",
        ""control_state"": 5,
        ""sc_state"": 3,
        ""sub_state"": ""NO_ALARM"",
        ""carrier_present"": true,
        ""carrier_id"": ""CARR-12345"",
        ""carrier_id_read_status"": 0,
        ""carrier_state"": ""STORED"",
        ""carrier_location"": ""BUFFER01"",
        ""install_in_progress"": false,
        ""remove_in_progress"": false,
        ""position_sensor"": true,
        ""light_curtain"": false,
        ""door_status"": ""CLOSED"",
        ""bcr_status"": ""IDLE"",
        ""bcr_read_result"": """",
        ""barcode_data"": """",
        ""bcr_error_code"": 0,
        ""alarm_code"": 0,
        ""alarm_text"": """",
        ""unit_alarm"": false
    }]";

    [Fact]
    public void Parse_ValidJson_ReturnsPlcUnitData()
    {
        var result = PlcUnitData.Parse(ValidJson);
        Assert.Single(result);
        Assert.Equal("buffer01", result[0].DeviceName);
        Assert.Equal(1, result[0].UnitId);
        Assert.True(result[0].PortExists);
        Assert.Equal(3, result[0].SCState);
        Assert.Equal(5, result[0].ControlState);
    }

    [Fact]
    public void IsValid_CompleteEntry_ReturnsTrue()
    {
        var data = PlcUnitData.Parse(ValidJson)[0];
        Assert.True(data.IsValid);
    }

    [Fact]
    public void IsValid_NullDeviceName_ReturnsFalse()
    {
        var data = PlcUnitData.Parse(ValidJson)[0] with { DeviceName = "" };
        Assert.False(data.IsValid);
    }

    [Fact]
    public void IsValid_UnitIdOutOfRange_ReturnsFalse()
    {
        var data = PlcUnitData.Parse(ValidJson)[0] with { UnitId = 99 };
        Assert.False(data.IsValid);
    }
}
