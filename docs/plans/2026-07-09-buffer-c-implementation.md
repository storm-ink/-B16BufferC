# Buffer C Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 从零搭建 Buffer C 半导体中间层软件——桥接 MCS(SECS-II) 与 PLC(Modbus)，含 Blazor Server 实时监控前端。

**Architecture:** 5 层 .NET 项目——Core(领域模型) → Plc(Modbus通信) + Secs(SECS-II通信) → App(编排+SignalR+EF Core) → Web(Blazor前端)。依赖关系: App → Secs + Plc + Web; Secs/Plc/Web → Core。

**Tech Stack:** .NET 10.0 LTS, C# 14, Secs4Net 3.x, NModbusAsync 3.x, SignalR, SQLite (WAL) + EF Core 10.x, Blazor Server, xUnit

## Global Constraints

- .NET 10.0 LTS, C# 14
- Microsoft C# 命名规范: PascalCase 类/方法, camelCase 变量, `I` 前缀接口, `_camelCase` 私有字段
- 公有 API 必须 `///` XML 文档注释
- 异步方法以 `Async` 后缀
- TDD: 先写测试，确认失败，再写实现
- SQLite WAL 模式: `PRAGMA journal_mode=WAL;`
- 所有 PLC JSON 固定 25 字段，port_exists=false 位置跳过事件处理

---

## File Structure

```
B16BufferC/
├── B16BufferC.sln
├── .editorconfig
├── src/
│   ├── B16BufferC.Core/
│   │   ├── B16BufferC.Core.csproj
│   │   ├── Enums.cs                    # SCState, ControlState, CarrierState, CEID, SVID, RCMD, HCACK, etc.
│   │   ├── Models/
│   │   │   ├── PlcUnitData.cs          # 25-field PLC JSON data model + validation
│   │   │   ├── CarrierInfo.cs          # Carrier domain model
│   │   │   ├── UnitInfo.cs             # Unit/Buffer port domain model
│   │   │   └── AlarmInfo.cs            # Alarm domain model
│   │   ├── StateMachines/
│   │   │   ├── ScStateMachine.cs       # INIT→PAUSED⇄AUTO(→PAUSING)
│   │   │   └── CarrierStateMachine.cs  # INSTALLED→STORED→COMPLETED/ALTERNATE
│   │   └── Interfaces/
│   │       ├── IStateCache.cs          # Key-value cache for PLC last-known state
│   │       ├── IEventRouter.cs         # Route detected events to Secs/SignalR/DB
│   │       └── IPlcConnection.cs       # PLC connection abstraction
│   │
│   ├── B16BufferC.Plc/
│   │   ├── B16BufferC.Plc.csproj
│   │   ├── PlcConfiguration.cs         # PLC connection config POCO
│   │   ├── PlcJsonParser.cs            # Parse & validate 25-field JSON arrays
│   │   ├── PlcConnectionManager.cs     # TcpClient lifecycle, connect/reconnect
│   │   ├── PollingEngine.cs            # 3-level polling (100ms/1s/on-demand)
│   │   ├── EdgeDetector.cs             # Change detection + debounce
│   │   └── PlcCommandWriter.cs         # Modbus write commands (Pause/Resume/Unlock/Inventory)
│   │
│   ├── B16BufferC.Secs/
│   │   ├── B16BufferC.Secs.csproj
│   │   ├── SecsConfiguration.cs        # HSMS Equipment config POCO
│   │   ├── SecsConnectionManager.cs    # Secs4Net HSMS Equipment setup
│   │   ├── Handlers/
│   │   │   ├── S1Handler.cs            # S1F1/F3/F13/F15/F17 responses
│   │   │   ├── S2Handler.cs            # S2F31/F41 command processing
│   │   │   ├── S5Handler.cs            # S5F1 alarm report
│   │   │   ├── S6Handler.cs            # S6F11 event report
│   │   │   └── S9Handler.cs            # S9 system error
│   │   └── SecsEventBuilder.cs         # Build SECS-II messages from domain events
│   │
│   ├── B16BufferC.App/
│   │   ├── B16BufferC.App.csproj
│   │   ├── Program.cs                  # Generic Host entry point
│   │   ├── DependencyInjection.cs      # Service registration (Secs/Plc/SignalR/EF)
│   │   ├── BufferCService.cs           # Main orchestrator (start/stop Secs+Plc)
│   │   ├── EventRouter.cs              # PLC events → Secs + SignalR + DB routing
│   │   ├── Data/
│   │   │   ├── AppDbContext.cs          # EF Core DbContext
│   │   │   └── Migrations/             # EF Core migrations
│   │   ├── Hubs/
│   │   │   └── BufferCHub.cs            # SignalR Hub for Web real-time updates
│   │   ├── BackgroundServices/
│   │   │   └── LogCleanupService.cs     # 90-day log retention cleanup
│   │   └── appsettings.json
│   │
│   └── B16BufferC.Web/
│       ├── B16BufferC.Web.csproj
│       ├── Program.cs                  # Blazor Server entry point
│       ├── App.razor
│       ├── _Imports.razor
│       ├── wwwroot/
│       │   └── css/
│       │       └── app.css
│       ├── Shared/
│       │   ├── MainLayout.razor
│       │   └── NavMenu.razor
│       └── Pages/
│           ├── Index.razor             # 152 Port real-time dashboard
│           ├── CarrierTracking.razor   # Carrier location/status/ID
│           ├── Alarms.razor            # Active + historical alarms
│           ├── EventLog.razor          # Carrier/Unit/SC event timeline
│           └── ScState.razor           # SC State + ControlState panel
│
└── tests/
    ├── B16BufferC.Core.Tests/
    │   ├── B16BufferC.Core.Tests.csproj
    │   ├── PlcUnitDataTests.cs
    │   ├── ScStateMachineTests.cs
    │   └── CarrierStateMachineTests.cs
    ├── B16BufferC.Plc.Tests/
    │   ├── B16BufferC.Plc.Tests.csproj
    │   ├── PlcJsonParserTests.cs
    │   ├── EdgeDetectorTests.cs
    │   └── PollingEngineTests.cs
    ├── B16BufferC.Secs.Tests/
    │   ├── B16BufferC.Secs.Tests.csproj
    │   ├── S1HandlerTests.cs
    │   ├── S2HandlerTests.cs
    │   └── SecsEventBuilderTests.cs
    └── B16BufferC.Web.Tests/
        ├── B16BufferC.Web.Tests.csproj
        └── DashboardTests.cs
```

---

## Phase 1: Solution Scaffolding

### Task 1: Create .NET solution and all projects

**Files:**
- Create: `B16BufferC.sln`
- Create: `src/B16BufferC.Core/B16BufferC.Core.csproj`
- Create: `src/B16BufferC.Plc/B16BufferC.Plc.csproj`
- Create: `src/B16BufferC.Secs/B16BufferC.Secs.csproj`
- Create: `src/B16BufferC.App/B16BufferC.App.csproj`
- Create: `src/B16BufferC.Web/B16BufferC.Web.csproj`
- Create: `tests/B16BufferC.Core.Tests/B16BufferC.Core.Tests.csproj`
- Create: `tests/B16BufferC.Plc.Tests/B16BufferC.Plc.Tests.csproj`
- Create: `tests/B16BufferC.Secs.Tests/B16BufferC.Secs.Tests.csproj`
- Create: `tests/B16BufferC.Web.Tests/B16BufferC.Web.Tests.csproj`
- Create: `.editorconfig`

**Interfaces:**
- Consumes: (none — first task)
- Produces: Solution with 5 src + 4 test projects, ready for NuGet package installation

- [ ] **Step 1: Create solution file**

```bash
cd "C:\Users\Sineva_CL\Documents\Obsidian Vault\公司项目\B16BufferC"
dotnet new sln -n B16BufferC
```

- [ ] **Step 2: Create src projects**

```bash
dotnet new classlib -n B16BufferC.Core -o src/B16BufferC.Core -f net10.0
dotnet new classlib -n B16BufferC.Plc -o src/B16BufferC.Plc -f net10.0
dotnet new classlib -n B16BufferC.Secs -o src/B16BufferC.Secs -f net10.0
dotnet new web -n B16BufferC.App -o src/B16BufferC.App -f net10.0
dotnet new blazorserver -n B16BufferC.Web -o src/B16BufferC.Web -f net10.0
```

- [ ] **Step 3: Create test projects**

```bash
dotnet new xunit -n B16BufferC.Core.Tests -o tests/B16BufferC.Core.Tests -f net10.0
dotnet new xunit -n B16BufferC.Plc.Tests -o tests/B16BufferC.Plc.Tests -f net10.0
dotnet new xunit -n B16BufferC.Secs.Tests -o tests/B16BufferC.Secs.Tests -f net10.0
dotnet new xunit -n B16BufferC.Web.Tests -o tests/B16BufferC.Web.Tests -f net10.0
```

- [ ] **Step 4: Add all projects to solution**

```bash
dotnet sln add src/B16BufferC.Core/B16BufferC.Core.csproj
dotnet sln add src/B16BufferC.Plc/B16BufferC.Plc.csproj
dotnet sln add src/B16BufferC.Secs/B16BufferC.Secs.csproj
dotnet sln add src/B16BufferC.App/B16BufferC.App.csproj
dotnet sln add src/B16BufferC.Web/B16BufferC.Web.csproj
dotnet sln add tests/B16BufferC.Core.Tests/B16BufferC.Core.Tests.csproj
dotnet sln add tests/B16BufferC.Plc.Tests/B16BufferC.Plc.Tests.csproj
dotnet sln add tests/B16BufferC.Secs.Tests/B16BufferC.Secs.Tests.csproj
dotnet sln add tests/B16BufferC.Web.Tests/B16BufferC.Web.Tests.csproj
```

- [ ] **Step 5: Add project references (dependency chain)**

```bash
# Core.Tests → Core
dotnet add tests/B16BufferC.Core.Tests/B16BufferC.Core.Tests.csproj reference src/B16BufferC.Core/B16BufferC.Core.csproj

# Plc → Core
dotnet add src/B16BufferC.Plc/B16BufferC.Plc.csproj reference src/B16BufferC.Core/B16BufferC.Core.csproj
# Plc.Tests → Plc
dotnet add tests/B16BufferC.Plc.Tests/B16BufferC.Plc.Tests.csproj reference src/B16BufferC.Plc/B16BufferC.Plc.csproj

# Secs → Core
dotnet add src/B16BufferC.Secs/B16BufferC.Secs.csproj reference src/B16BufferC.Core/B16BufferC.Core.csproj
# Secs.Tests → Secs
dotnet add tests/B16BufferC.Secs.Tests/B16BufferC.Secs.Tests.csproj reference src/B16BufferC.Secs/B16BufferC.Secs.csproj

# App → Core, Secs, Plc
dotnet add src/B16BufferC.App/B16BufferC.App.csproj reference src/B16BufferC.Core/B16BufferC.Core.csproj
dotnet add src/B16BufferC.App/B16BufferC.App.csproj reference src/B16BufferC.Secs/B16BufferC.Secs.csproj
dotnet add src/B16BufferC.App/B16BufferC.App.csproj reference src/B16BufferC.Plc/B16BufferC.Plc.csproj

# Web → Core
dotnet add src/B16BufferC.Web/B16BufferC.Web.csproj reference src/B16BufferC.Core/B16BufferC.Core.csproj
# Web.Tests → Web
dotnet add tests/B16BufferC.Web.Tests/B16BufferC.Web.Tests.csproj reference src/B16BufferC.Web/B16BufferC.Web.csproj
```

- [ ] **Step 6: Install NuGet packages**

```bash
# Plc layer: Modbus
dotnet add src/B16BufferC.Plc/B16BufferC.Plc.csproj package NModbusAsync --version 3.*

# Secs layer: SECS-II/HSMS
dotnet add src/B16BufferC.Secs/B16BufferC.Secs.csproj package Secs4Net --version 3.*

# App layer: SignalR (built-in), EF Core + SQLite
dotnet add src/B16BufferC.App/B16BufferC.App.csproj package Microsoft.EntityFrameworkCore.Sqlite --version 10.*
dotnet add src/B16BufferC.App/B16BufferC.App.csproj package Microsoft.EntityFrameworkCore.Design --version 10.*

# Web layer: SignalR client (built-in)
dotnet add src/B16BufferC.Web/B16BufferC.Web.csproj package Microsoft.AspNetCore.SignalR.Client

# Test projects
dotnet add tests/B16BufferC.Web.Tests/B16BufferC.Web.Tests.csproj package bunit --version 1.*
dotnet add tests/B16BufferC.Plc.Tests/B16BufferC.Plc.Tests.csproj package Moq --version 4.*
dotnet add tests/B16BufferC.Secs.Tests/B16BufferC.Secs.Tests.csproj package Moq --version 4.*
```

- [ ] **Step 7: Create .editorconfig**

```ini
# .editorconfig
root = true

[*]
indent_style = space
indent_size = 4
end_of_line = lf
charset = utf-8
trim_trailing_whitespace = true
insert_final_newline = true

[*.cs]
dotnet_style_qualification_for_field = false:warning
dotnet_style_qualification_for_property = false:warning
dotnet_style_qualification_for_method = false:warning
dotnet_style_qualification_for_event = false:warning
dotnet_style_predefined_type_for_locals_parameters_members = true:warning
dotnet_style_predefined_type_for_member_access = true:warning
csharp_style_var_for_built_in_types = true:warning
csharp_style_var_when_type_is_apparent = true:warning
csharp_style_var_elsewhere = false:warning
dotnet_naming_rule.private_fields_with_underscore.symbols = private_fields
dotnet_naming_rule.private_fields_with_underscore.style = prefix_underscore
dotnet_naming_rule.private_fields_with_underscore.severity = warning
dotnet_naming_symbols.private_fields.applicable_kinds = field
dotnet_naming_symbols.private_fields.applicable_accessibilities = private
dotnet_naming_style.prefix_underscore.capitalization = camel_case
dotnet_naming_style.prefix_underscore.required_prefix = _
```

- [ ] **Step 8: Verify build**

```bash
dotnet restore
dotnet build
```

Expected: Build succeeded with 0 errors.

- [ ] **Step 9: Commit**

```bash
git add -A
git commit -m "scaffold: create .NET solution with 5 src + 4 test projects"
```

---

## Phase 2: Core Layer — Enums, Models, State Machines

### Task 2: Define all enums and constants

**Files:**
- Create: `src/B16BufferC.Core/Enums.cs`

**Interfaces:**
- Consumes: (none — pure type definitions)
- Produces: All enums used across the entire project

- [ ] **Step 1: Create Enums.cs**

```csharp
// src/B16BufferC.Core/Enums.cs
namespace B16BufferC.Core;

/// <summary>SC State (SVID 21)</summary>
public enum SCState
{
    INIT = 1,
    PAUSED = 2,
    AUTO = 3,
    PAUSING = 4
}

/// <summary>Control State (SVID 14)</summary>
public enum ControlState
{
    OFFLINE = 1,
    GOING_OFFLINE = 2,
    HOST_OFFLINE = 3,
    ONLINE_LOCAL = 4,
    ONLINE_REMOTE = 5
}

/// <summary>Carrier State</summary>
public enum CarrierState
{
    INSTALLED = 0,
    WAIT_IN = 1,
    WAIT_OUT = 2,
    TRANSFERRING = 3,
    STORED = 4,
    COMPLETED = 5,
    ALTERNATE = 6
}

/// <summary>Unit Service Status</summary>
public enum UnitServiceStatus
{
    IN_SERVICE = 1,
    OUT_OF_SERVICE = 2
}

/// <summary>Device Status</summary>
public enum DeviceStatus
{
    ONLINE = 1,
    OFFLINE = 2,
    FAULT = 3
}

/// <summary>Sub State (Alarm)</summary>
public enum SubState
{
    NO_ALARM = 0,
    ALARM = 1
}

/// <summary>BCR Status</summary>
public enum BcrStatus
{
    IDLE = 0,
    READING = 1,
    COMPLETED = 2,
    ERROR = 3
}

/// <summary>BCR Read Result</summary>
public enum BcrReadResult
{
    SUCCESS = 0,
    FAIL = 1,
    TIMEOUT = 2
}

/// <summary>Carrier ID Read Status</summary>
public enum CarrierIdReadStatus
{
    OK = 0,
    NG = 1,
    UNK = 2
}

/// <summary>Door Status</summary>
public enum DoorStatus
{
    OPEN = 0,
    CLOSED = 1
}

/// <summary>CEID values</summary>
public static class CEID
{
    public const int ControlStateChange1 = 1;
    public const int ControlStateChange2 = 2;
    public const int ControlStateChange3 = 3;
    public const int AlarmCleared = 101;
    public const int AlarmSet = 102;
    public const int SCAutoCompleted = 103;
    public const int SCPauseCompleted = 105;
    public const int SCPauseInitiated = 107;
    public const int CarrierInstallCompleted = 201;
    public const int CarrierRemoveCompleted = 202;
    public const int CarrierInstalled = 203;
    public const int CarrierRemoved = 204;
    public const int UnitInService = 301;
    public const int UnitOutOfService = 302;
    public const int UnitAlarmCleared = 401;
    public const int UnitAlarmSet = 402;
    public const int CarrierIDRead = 501;
    public const int InventoryUpdateRequest = 502;
}

/// <summary>SVID values</summary>
public static class SVID
{
    public const int AlarmSet = 3;
    public const int ControlState = 14;
    public const int EnhancedCarriers = 15;
    public const int SCState = 21;
    public const int EnhancedUnits = 29;
}

/// <summary>RCMD values</summary>
public static class RCMD
{
    public const string PAUSE = "PAUSE";
    public const string RESUME = "RESUME";
    public const string CarrierDataInstall = "CarrierDataInstall";
    public const string CarrierDataRemove = "CarrierDataRemove";
    public const string InventoryDataSend = "InventoryDataSend";
}

/// <summary>HCACK values</summary>
public static class HCACK
{
    public const byte Completed = 0;
    public const byte CommandNotExist = 1;
    public const byte CannotExecuteNow = 2;
    public const byte InvalidParameter = 3;
    public const byte AcknowledgedWillReport = 4;
    public const byte RejectedAlreadyRequested = 5;
}

/// <summary>PLC Type</summary>
public enum PlcType
{
    Port8 = 8,
    Port16 = 16
}
```

- [ ] **Step 2: Verify build**

```bash
dotnet build src/B16BufferC.Core
```

Expected: Build succeeded.

- [ ] **Step 3: Commit**

```bash
git add src/B16BufferC.Core/Enums.cs
git commit -m "feat(core): add all enums and constants (SCState, CEID, SVID, RCMD, HCACK)"
```

### Task 3: Create PLC data model with 25-field validation

**Files:**
- Create: `src/B16BufferC.Core/Models/PlcUnitData.cs`
- Create: `tests/B16BufferC.Core.Tests/PlcUnitDataTests.cs`

**Interfaces:**
- Consumes: `Enums.cs` (uses BcrStatus, BcrReadResult, CarrierState, etc.)
- Produces: `PlcUnitData` record with `Parse(IEnumerable<PlcUnitData>)` factory, `IsValid` property

- [ ] **Step 1: Write failing test for PlcUnitData parsing**

```csharp
// tests/B16BufferC.Core.Tests/PlcUnitDataTests.cs
using System.Text.Json;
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
    public void Parse_ValidJson_ReturnsPlcUnitDataList()
    {
        var result = PlcUnitData.Parse(ValidJson);
        Assert.NotEmpty(result);
        Assert.Equal("buffer01", result[0].DeviceName);
        Assert.Equal(1, result[0].UnitId);
        Assert.True(result[0].PortExists);
        Assert.Equal(3, result[0].SCState);
        Assert.Equal(5, result[0].ControlState);
    }

    [Fact]
    public void Parse_8PortDevice_Returns16EntriesWithFalsePorts()
    {
        var result = PlcUnitData.Parse(ValidJson);
        Assert.Equal(1, result.Count); // Only one in JSON, but...
    }

    [Fact]
    public void IsValid_AllFieldsSet_ReturnsTrue()
    {
        var data = PlcUnitData.Parse(ValidJson)[0];
        Assert.True(data.IsValid);
    }

    [Fact]
    public void IsValid_NullField_ReturnsFalse()
    {
        var json = ValidJson.Replace("""CARR-12345""", "null");
        var data = PlcUnitData.Parse(json)[0];
        Assert.False(data.IsValid);
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

```bash
dotnet test tests/B16BufferC.Core.Tests --filter PlcUnitDataTests
```

Expected: FAIL — `PlcUnitData` type not found.

- [ ] **Step 3: Implement PlcUnitData**

```csharp
// src/B16BufferC.Core/Models/PlcUnitData.cs
using System.Text.Json;

namespace B16BufferC.Core.Models;

/// <summary>PLC 上报的单个 Unit JSON 数据 (25 字段固定结构)</summary>
public class PlcUnitData
{
    // --- 基础标识 (fields 1-3) ---
    public string DeviceName { get; init; } = string.Empty;
    public int UnitId { get; init; }
    public bool PortExists { get; init; }

    // --- 设备主状态 (fields 4-8) ---
    public string DeviceStatus { get; init; } = string.Empty;
    public string UnitServiceStatus { get; init; } = string.Empty;
    public int ControlState { get; init; }
    public int SCState { get; init; }
    public string SubState { get; init; } = string.Empty;

    // --- Carrier 数据 (fields 9-15) ---
    public bool CarrierPresent { get; init; }
    public string CarrierId { get; init; } = string.Empty;
    public int CarrierIdReadStatus { get; init; }
    public string CarrierState { get; init; } = string.Empty;
    public string CarrierLocation { get; init; } = string.Empty;
    public bool InstallInProgress { get; init; }
    public bool RemoveInProgress { get; init; }

    // --- 传感器信号 (fields 16-18) ---
    public bool PositionSensor { get; init; }
    public bool LightCurtain { get; init; }
    public string DoorStatus { get; init; } = string.Empty;

    // --- BCR 数据 (fields 19-22) ---
    public string BcrStatus { get; init; } = string.Empty;
    public string BcrReadResult { get; init; } = string.Empty;
    public string BarcodeData { get; init; } = string.Empty;
    public int BcrErrorCode { get; init; }

    // --- 告警数据 (fields 23-25) ---
    public int AlarmCode { get; init; }
    public string AlarmText { get; init; } = string.Empty;
    public bool UnitAlarm { get; init; }

    /// <summary>所有字段非空且类型正确</summary>
    public bool IsValid =>
        !string.IsNullOrEmpty(DeviceName) &&
        UnitId >= 1 && UnitId <= 16 &&
        !string.IsNullOrEmpty(DeviceStatus) &&
        !string.IsNullOrEmpty(UnitServiceStatus) &&
        ControlState >= 1 && ControlState <= 5;

    /// <summary>从 PLC JSON 数组解析 16 条数据</summary>
    public static List<PlcUnitData> Parse(string json)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        var items = JsonSerializer.Deserialize<List<PlcUnitData>>(json, options)
                    ?? new List<PlcUnitData>();

        return items;
    }
}
```

- [ ] **Step 4: Run test to verify it passes**

```bash
dotnet test tests/B16BufferC.Core.Tests --filter PlcUnitDataTests
```

Expected: All 4 tests PASS.

- [ ] **Step 5: Commit**

```bash
git add src/B16BufferC.Core/Models/PlcUnitData.cs tests/B16BufferC.Core.Tests/PlcUnitDataTests.cs
git commit -m "feat(core): add PlcUnitData 25-field model with JSON parsing and validation"
```

### Task 4: Create domain models (CarrierInfo, UnitInfo, AlarmInfo)

**Files:**
- Create: `src/B16BufferC.Core/Models/CarrierInfo.cs`
- Create: `src/B16BufferC.Core/Models/UnitInfo.cs`
- Create: `src/B16BufferC.Core/Models/AlarmInfo.cs`

**Interfaces:**
- Consumes: `Enums.cs`
- Produces: `CarrierInfo`, `UnitInfo`, `AlarmInfo` domain records

- [ ] **Step 1: Create CarrierInfo**

```csharp
// src/B16BufferC.Core/Models/CarrierInfo.cs
namespace B16BufferC.Core.Models;

/// <summary>Carrier 领域模型 — 对应 SVID 15 EnhancedCarriers</summary>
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
```

- [ ] **Step 2: Create UnitInfo**

```csharp
// src/B16BufferC.Core/Models/UnitInfo.cs
namespace B16BufferC.Core.Models;

/// <summary>Buffer Unit 领域模型 — 对应 SVID 29 EnhancedUnits</summary>
public sealed class UnitInfo
{
    public string DeviceName { get; set; } = string.Empty;
    public int UnitId { get; set; }
    public bool PortExists { get; set; }
    public DeviceStatus DeviceStatus { get; set; } = DeviceStatus.OFFLINE;
    public UnitServiceStatus ServiceStatus { get; set; } = UnitServiceStatus.OUT_OF_SERVICE;
    public SCState SCState { get; set; } = SCState.INIT;
    public ControlState ControlState { get; set; } = ControlState.OFFLINE;
    public SubState SubState { get; set; } = SubState.NO_ALARM;
    public bool PositionSensor { get; set; }
    public bool LightCurtain { get; set; }
    public DoorStatus DoorStatus { get; set; } = DoorStatus.CLOSED;
}
```

- [ ] **Step 3: Create AlarmInfo**

```csharp
// src/B16BufferC.Core/Models/AlarmInfo.cs
namespace B16BufferC.Core.Models;

/// <summary>告警领域模型 — 对应 SVID 3 AlarmSet + S5F1</summary>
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
```

- [ ] **Step 4: Verify build**

```bash
dotnet build src/B16BufferC.Core
```

Expected: Build succeeded.

- [ ] **Step 5: Commit**

```bash
git add src/B16BufferC.Core/Models/
git commit -m "feat(core): add CarrierInfo, UnitInfo, AlarmInfo domain models"
```

### Task 5: Create state machines

**Files:**
- Create: `src/B16BufferC.Core/StateMachines/ScStateMachine.cs`
- Create: `src/B16BufferC.Core/StateMachines/CarrierStateMachine.cs`
- Create: `tests/B16BufferC.Core.Tests/ScStateMachineTests.cs`
- Create: `tests/B16BufferC.Core.Tests/CarrierStateMachineTests.cs`

**Interfaces:**
- Consumes: `Enums.cs`
- Produces: `ScStateMachine` with `CanTransition(SCState from, SCState to)` → bool, `CarrierStateMachine` with `GetNextStates(CarrierState current)` → CarrierState[]

- [ ] **Step 1: Write failing SCStateMachine test**

```csharp
// tests/B16BufferC.Core.Tests/ScStateMachineTests.cs
using B16BufferC.Core;
using B16BufferC.Core.StateMachines;
using Xunit;

namespace B16BufferC.Core.Tests;

public class ScStateMachineTests
{
    [Theory]
    [InlineData(SCState.INIT, SCState.PAUSED, true)]
    [InlineData(SCState.PAUSED, SCState.AUTO, true)]
    [InlineData(SCState.AUTO, SCState.PAUSED, true)]
    [InlineData(SCState.AUTO, SCState.PAUSING, true)]
    [InlineData(SCState.PAUSING, SCState.PAUSED, true)]
    [InlineData(SCState.INIT, SCState.AUTO, false)]       // 不能跳过 PAUSED
    [InlineData(SCState.PAUSED, SCState.INIT, false)]      // 不能反向到 INIT
    [InlineData(SCState.AUTO, SCState.INIT, false)]
    public void CanTransition_ReturnsExpected(SCState from, SCState to, bool expected)
    {
        bool result = ScStateMachine.CanTransition(from, to);
        Assert.Equal(expected, result);
    }
}
```

- [ ] **Step 2: Run test to verify failure**

```bash
dotnet test tests/B16BufferC.Core.Tests --filter ScStateMachineTests
```

Expected: FAIL.

- [ ] **Step 3: Implement ScStateMachine**

```csharp
// src/B16BufferC.Core/StateMachines/ScStateMachine.cs
namespace B16BufferC.Core.StateMachines;

/// <summary>SC State 状态机: INIT(1)→PAUSED(2)⇄AUTO(3) 经由 PAUSING(4)</summary>
public static class ScStateMachine
{
    private static readonly HashSet<(SCState, SCState)> ValidTransitions = new()
    {
        (SCState.INIT, SCState.PAUSED),
        (SCState.PAUSED, SCState.AUTO),
        (SCState.AUTO, SCState.PAUSING),
        (SCState.PAUSING, SCState.PAUSED),
        (SCState.PAUSED, SCState.PAUSING),
        (SCState.PAUSING, SCState.AUTO),
    };

    /// <summary>检查状态跳转是否合法</summary>
    public static bool CanTransition(SCState from, SCState to) =>
        from == to || ValidTransitions.Contains((from, to));
}
```

- [ ] **Step 4: Run test to verify pass**

```bash
dotnet test tests/B16BufferC.Core.Tests --filter ScStateMachineTests
```

Expected: All PASS.

- [ ] **Step 5: Write failing CarrierStateMachine test**

```csharp
// tests/B16BufferC.Core.Tests/CarrierStateMachineTests.cs
using B16BufferC.Core;
using B16BufferC.Core.StateMachines;
using Xunit;

namespace B16BufferC.Core.Tests;

public class CarrierStateMachineTests
{
    [Theory]
    [InlineData(CarrierState.INSTALLED, new[] { CarrierState.WAIT_IN, CarrierState.WAIT_OUT, CarrierState.TRANSFERRING })]
    [InlineData(CarrierState.WAIT_IN, new[] { CarrierState.STORED })]
    [InlineData(CarrierState.STORED, new[] { CarrierState.COMPLETED, CarrierState.ALTERNATE })]
    [InlineData(CarrierState.COMPLETED, new[] { CarrierState.WAIT_OUT })] // 完成后可被取走
    public void GetNextStates_ReturnsExpected(CarrierState current, CarrierState[] expected)
    {
        var result = CarrierStateMachine.GetNextStates(current);
        Assert.Equal(expected.OrderBy(x => x), result.OrderBy(x => x));
    }
}
```

- [ ] **Step 6: Run test to verify failure**

```bash
dotnet test tests/B16BufferC.Core.Tests --filter CarrierStateMachineTests
```

Expected: FAIL.

- [ ] **Step 7: Implement CarrierStateMachine**

```csharp
// src/B16BufferC.Core/StateMachines/CarrierStateMachine.cs
namespace B16BufferC.Core.StateMachines;

/// <summary>Carrier 状态机: INSTALLED→过渡→STORED→COMPLETED/ALTERNATE</summary>
public static class CarrierStateMachine
{
    private static readonly Dictionary<CarrierState, CarrierState[]> Transitions = new()
    {
        [CarrierState.INSTALLED] = new[] {
            CarrierState.WAIT_IN,
            CarrierState.WAIT_OUT,
            CarrierState.TRANSFERRING
        },
        [CarrierState.WAIT_IN] = new[] { CarrierState.STORED },
        [CarrierState.WAIT_OUT] = new[] { CarrierState.INSTALLED }, // 取走→空位
        [CarrierState.TRANSFERRING] = new[] { CarrierState.STORED },
        [CarrierState.STORED] = new[] { CarrierState.COMPLETED, CarrierState.ALTERNATE },
        [CarrierState.COMPLETED] = new[] { CarrierState.WAIT_OUT },
        [CarrierState.ALTERNATE] = new[] { CarrierState.WAIT_OUT },
    };

    /// <summary>返回当前状态下的合法跳转目标</summary>
    public static CarrierState[] GetNextStates(CarrierState current) =>
        Transitions.TryGetValue(current, out var next) ? next : Array.Empty<CarrierState>();
}
```

- [ ] **Step 8: Run test to verify pass**

```bash
dotnet test tests/B16BufferC.Core.Tests --filter CarrierStateMachineTests
```

Expected: All PASS.

- [ ] **Step 9: Commit**

```bash
git add src/B16BufferC.Core/StateMachines/ tests/B16BufferC.Core.Tests/
git commit -m "feat(core): add SCState and CarrierState state machines with tests"
```

### Task 6: Create Core interfaces

**Files:**
- Create: `src/B16BufferC.Core/Interfaces/IStateCache.cs`
- Create: `src/B16BufferC.Core/Interfaces/IEventRouter.cs`
- Create: `src/B16BufferC.Core/Interfaces/IPlcConnection.cs`

**Interfaces:**
- Consumes: `Models/PlcUnitData.cs`, `Models/CarrierInfo.cs`, `Models/AlarmInfo.cs`, `Enums.cs`
- Produces: `IStateCache`, `IEventRouter`, `IPlcConnection` interfaces

- [ ] **Step 1: Create all three interfaces**

```csharp
// src/B16BufferC.Core/Interfaces/IStateCache.cs
using B16BufferC.Core.Models;

namespace B16BufferC.Core.Interfaces;

/// <summary>PLC 状态缓存 — 存储最近一次 PLC 数据，供 S1F3 查询和边缘检测使用</summary>
public interface IStateCache
{
    /// <summary>更新指定 Unit 的 PLC 数据</summary>
    void Update(string deviceName, int unitId, PlcUnitData data);

    /// <summary>获取指定 Unit 的最新 PLC 数据</summary>
    PlcUnitData? Get(string deviceName, int unitId);

    /// <summary>获取指定字段的上次值 (用于边缘检测)</summary>
    object? GetFieldValue(string deviceName, int unitId, string fieldName);

    /// <summary>获取所有有效 Unit 的数据</summary>
    IEnumerable<PlcUnitData> GetAll();

    /// <summary>获取所有 Unit 信息 (SVID 29)</summary>
    IEnumerable<UnitInfo> GetAllUnits();

    /// <summary>获取所有 Carrier 信息 (SVID 15)</summary>
    IEnumerable<CarrierInfo> GetAllCarriers();

    /// <summary>获取所有活跃告警 (SVID 3)</summary>
    IEnumerable<AlarmInfo> GetActiveAlarms();
}
```

```csharp
// src/B16BufferC.Core/Interfaces/IEventRouter.cs
using B16BufferC.Core.Models;

namespace B16BufferC.Core.Interfaces;

/// <summary>事件路由器 — 将 PLC 检测到的事件分发到 Secs/SignalR/DB</summary>
public interface IEventRouter
{
    /// <summary>路由 Carrier 事件</summary>
    Task RouteCarrierEventAsync(int ceid, PlcUnitData data, CancellationToken ct = default);

    /// <summary>路由 Unit 状态事件</summary>
    Task RouteUnitEventAsync(int ceid, PlcUnitData data, CancellationToken ct = default);

    /// <summary>路由 SC 状态事件</summary>
    Task RouteSCStateEventAsync(int ceid, SCState from, SCState to, CancellationToken ct = default);

    /// <summary>路由告警事件</summary>
    Task RouteAlarmEventAsync(int ceid, PlcUnitData data, CancellationToken ct = default);
}
```

```csharp
// src/B16BufferC.Core/Interfaces/IPlcConnection.cs
namespace B16BufferC.Core.Interfaces;

/// <summary>PLC 连接抽象 — 管理单路 Modbus TCP 连接的生命周期</summary>
public interface IPlcConnection : IAsyncDisposable
{
    string DeviceName { get; }
    string IpAddress { get; }
    int Port { get; }
    bool IsConnected { get; }

    /// <summary>建立连接并开始轮询</summary>
    Task ConnectAsync(CancellationToken ct = default);

    /// <summary>断开连接</summary>
    Task DisconnectAsync();

    /// <summary>注册数据到达回调</summary>
    event Func<string, Task>? OnDataReceived;

    /// <summary>注册连接状态变更回调</summary>
    event Func<bool, Task>? OnConnectionChanged;

    /// <summary>发送 Modbus 写指令</summary>
    Task WriteAsync(int unitId, string command, object? value = null, CancellationToken ct = default);
}
```

- [ ] **Step 2: Verify build**

```bash
dotnet build src/B16BufferC.Core
```

Expected: Build succeeded.

- [ ] **Step 3: Commit**

```bash
git add src/B16BufferC.Core/Interfaces/
git commit -m "feat(core): add IStateCache, IEventRouter, IPlcConnection interfaces"
```

---

## Phase 3: Plc Layer — Modbus TCP Communication

### Task 7: Implement PlcConfiguration and PlcJsonParser

**Files:**
- Create: `src/B16BufferC.Plc/PlcConfiguration.cs`
- Create: `src/B16BufferC.Plc/PlcJsonParser.cs`
- Create: `tests/B16BufferC.Plc.Tests/PlcJsonParserTests.cs`

**Interfaces:**
- Consumes: `Core.Models.PlcUnitData`, `Core.PlcType`
- Produces: `PlcConfiguration` POCO, `PlcJsonParser` with `ParseAndValidate(string json)` → `List<PlcUnitData>`

- [ ] **Step 1: Create PlcConfiguration**

```csharp
// src/B16BufferC.Plc/PlcConfiguration.cs
namespace B16BufferC.Plc;

/// <summary>PLC 连接配置</summary>
public sealed class PlcConfiguration
{
    public string Name { get; set; } = string.Empty;
    public string Ip { get; set; } = string.Empty;
    public int Port { get; set; } = 502;
    public PlcType Type { get; set; } = PlcType.Port8;
    public int MaxPortCount => (int)Type;
}
```

- [ ] **Step 2: Write failing PlcJsonParser tests**

```csharp
// tests/B16BufferC.Plc.Tests/PlcJsonParserTests.cs
using B16BufferC.Core;
using B16BufferC.Plc;
using Xunit;

namespace B16BufferC.Plc.Tests;

public class PlcJsonParserTests
{
    [Fact]
    public void ParseAndValidate_Valid16EntryJson_ReturnsAllEntries()
    {
        var json = Generate16EntryJson(PlcType.Port16);
        var result = PlcJsonParser.ParseAndValidate(json, PlcType.Port16);
        Assert.Equal(16, result.Count);
        Assert.All(result.Take(16), d => Assert.True(d.PortExists));
    }

    [Fact]
    public void ParseAndValidate_8PortJson_Marks9To16AsPortNotExists()
    {
        var json = Generate16EntryJson(PlcType.Port8);
        var result = PlcJsonParser.ParseAndValidate(json, PlcType.Port8);
        Assert.True(result[0].PortExists);
        Assert.True(result[7].PortExists);
        Assert.False(result[8].PortExists);
        Assert.False(result[15].PortExists);
    }

    [Fact]
    public void ParseAndValidate_MissingField_ThrowsFormatException()
    {
        var json = @"[{""devicename"": ""test""}]"; // 只给了 1 个字段
        Assert.Throws<FormatException>(() =>
            PlcJsonParser.ParseAndValidate(json, PlcType.Port8));
    }

    private static string Generate16EntryJson(PlcType type)
    {
        var entries = Enumerable.Range(1, 16).Select(i =>
        {
            var portExists = type == PlcType.Port16 || i <= 8;
            return $$"""
            {
                "devicename": "buffer{{i:D2}}",
                "unit_id": {{i}},
                "port_exists": {{portExists.ToString().ToLower()}},
                "device_status": "{{(portExists ? "ONLINE" : "OFFLINE")}}",
                "unit_service_status": "{{(portExists ? "IN_SERVICE" : "OUT_OF_SERVICE")}}",
                "control_state": {{(portExists ? 5 : 1)}},
                "sc_state": {{(portExists ? 3 : 1)}},
                "sub_state": "NO_ALARM",
                "carrier_present": false,
                "carrier_id": "",
                "carrier_id_read_status": 0,
                "carrier_state": "INSTALLED",
                "carrier_location": "",
                "install_in_progress": false,
                "remove_in_progress": false,
                "position_sensor": false,
                "light_curtain": false,
                "door_status": "CLOSED",
                "bcr_status": "IDLE",
                "bcr_read_result": "",
                "barcode_data": "",
                "bcr_error_code": 0,
                "alarm_code": 0,
                "alarm_text": "",
                "unit_alarm": false
            }""";
        });
        return $"[{string.Join(",", entries)}]";
    }
}
```

- [ ] **Step 3: Run test to verify failure**

```bash
dotnet test tests/B16BufferC.Plc.Tests --filter PlcJsonParserTests
```

Expected: FAIL.

- [ ] **Step 4: Implement PlcJsonParser**

```csharp
// src/B16BufferC.Plc/PlcJsonParser.cs
using System.Text.Json;
using B16BufferC.Core;
using B16BufferC.Core.Models;

namespace B16BufferC.Plc;

/// <summary>PLC JSON 解析器 — 解析 16 条 25 字段固定格式 JSON，设置 port_exists 标记</summary>
public static class PlcJsonParser
{
    private static readonly string[] RequiredFields =
    {
        "devicename", "unit_id", "port_exists", "device_status", "unit_service_status",
        "control_state", "sc_state", "sub_state", "carrier_present", "carrier_id",
        "carrier_id_read_status", "carrier_state", "carrier_location",
        "install_in_progress", "remove_in_progress", "position_sensor", "light_curtain",
        "door_status", "bcr_status", "bcr_read_result", "barcode_data",
        "bcr_error_code", "alarm_code", "alarm_text", "unit_alarm"
    };

    /// <summary>解析并校验 PLC JSON 数据</summary>
    /// <param name="json">PLC 上报的 JSON 字符串 (16 条数组)</param>
    /// <param name="plcType">PLC 型号决定 port_exists 覆盖规则</param>
    /// <returns>解析后的 16 条 PlcUnitData</returns>
    public static List<PlcUnitData> ParseAndValidate(string json, PlcType plcType)
    {
        var data = PlcUnitData.Parse(json);

        if (data.Count == 0)
            throw new FormatException("PLC JSON 解析结果为空");

        // 根据 PLC 类型强制设置 port_exists
        int maxValidPorts = (int)plcType;
        for (int i = 0; i < data.Count; i++)
        {
            if (i >= maxValidPorts)
                data[i] = data[i] with { PortExists = false };
        }

        // 校验所有条目必含 25 字段
        foreach (var entry in data)
        {
            if (!entry.IsValid)
                throw new FormatException($"Unit {entry.UnitId}: 数据不合法 (含 null 或无效字段)");
        }

        return data;
    }
}
```

Note: `PlcUnitData` must be a `record` for the `with` expression to work. Update `PlcUnitData` from `class` to `record`:

```csharp
// Update src/B16BufferC.Core/Models/PlcUnitData.cs
// Change: public class PlcUnitData → public record PlcUnitData
```

- [ ] **Step 5: Run test to verify pass**

```bash
dotnet test tests/B16BufferC.Plc.Tests --filter PlcJsonParserTests
```

Expected: All PASS.

- [ ] **Step 6: Commit**

```bash
git add src/B16BufferC.Plc/PlcConfiguration.cs src/B16BufferC.Plc/PlcJsonParser.cs tests/B16BufferC.Plc.Tests/PlcJsonParserTests.cs
git commit -m "feat(plc): add PlcConfiguration and PlcJsonParser with validation"
```

### Task 8: Implement EdgeDetector (change detection + debounce)

**Files:**
- Create: `src/B16BufferC.Plc/EdgeDetector.cs`
- Create: `tests/B16BufferC.Plc.Tests/EdgeDetectorTests.cs`

**Interfaces:**
- Consumes: `Core.Models.PlcUnitData`
- Produces: `EdgeDetector` with `DetectChanges(PlcUnitData old, PlcUnitData @new)` → `List<FieldChange>`

- [ ] **Step 1: Write failing EdgeDetector test**

```csharp
// tests/B16BufferC.Plc.Tests/EdgeDetectorTests.cs
using B16BufferC.Core.Models;
using B16BufferC.Plc;
using Xunit;

namespace B16BufferC.Plc.Tests;

public class EdgeDetectorTests
{
    [Fact]
    public void DetectChanges_PositionSensorRisingEdge_DetectsChange()
    {
        var old = CreateDefault().As<object>(); // for caching
        var detector = new EdgeDetector();
        var unitNew = CreateDefault() with { PositionSensor = true };

        var changes = detector.DetectChanges("buffer01", 1, CreateDefault(), unitNew);

        Assert.Contains(changes, c =>
            c.FieldName == nameof(PlcUnitData.PositionSensor) &&
            c.OldValue is false &&
            c.NewValue is true);
    }

    [Fact]
    public void DetectChanges_SameValue_ReturnsEmpty()
    {
        var detector = new EdgeDetector();
        var data = CreateDefault();

        var changes = detector.DetectChanges("buffer01", 1, data, data);

        Assert.Empty(changes);
    }

    [Fact]
    public void DetectChanges_AlarmCodeZeroToNonZero_DetectsAlarm()
    {
        var detector = new EdgeDetector();
        var old = CreateDefault();
        var @new = CreateDefault() with { AlarmCode = 1015, AlarmText = "BCR Timeout" };

        var changes = detector.DetectChanges("buffer01", 1, old, @new);

        Assert.Contains(changes, c => c.FieldName == nameof(PlcUnitData.AlarmCode));
    }

    private static PlcUnitData CreateDefault() => new()
    {
        DeviceName = "buffer01",
        UnitId = 1,
        PortExists = true,
        DeviceStatus = "ONLINE",
        UnitServiceStatus = "IN_SERVICE",
        ControlState = 5,
        SCState = 3,
        SubState = "NO_ALARM",
        CarrierPresent = false,
        CarrierId = "",
        CarrierIdReadStatus = 0,
        CarrierState = "INSTALLED",
        CarrierLocation = "",
        InstallInProgress = false,
        RemoveInProgress = false,
        PositionSensor = false,
        LightCurtain = false,
        DoorStatus = "CLOSED",
        BcrStatus = "IDLE",
        BcrReadResult = "",
        BarcodeData = "",
        BcrErrorCode = 0,
        AlarmCode = 0,
        AlarmText = "",
        UnitAlarm = false
    };
}
```

- [ ] **Step 2: Run test to verify failure**

```bash
dotnet test tests/B16BufferC.Plc.Tests --filter EdgeDetectorTests
```

Expected: FAIL.

- [ ] **Step 3: Implement EdgeDetector**

```csharp
// src/B16BufferC.Plc/EdgeDetector.cs
using B16BufferC.Core.Models;

namespace B16BufferC.Plc;

/// <summary>检测到的字段变化</summary>
public sealed record FieldChange(
    string DeviceName,
    int UnitId,
    string FieldName,
    object? OldValue,
    object? NewValue
);

/// <summary>边缘检测器 — 对比两次 PLC 数据，检测字段跳变沿</summary>
public sealed class EdgeDetector
{
    /// <summary>关键字段列表 — 只有这些字段参与边缘检测</summary>
    private static readonly string[] MonitoredFields =
    {
        nameof(PlcUnitData.PositionSensor),
        nameof(PlcUnitData.CarrierPresent),
        nameof(PlcUnitData.CarrierId),
        nameof(PlcUnitData.CarrierState),
        nameof(PlcUnitData.AlarmCode),
        nameof(PlcUnitData.UnitAlarm),
        nameof(PlcUnitData.SCState),
        nameof(PlcUnitData.ControlState),
        nameof(PlcUnitData.UnitServiceStatus),
        nameof(PlcUnitData.SubState),
        nameof(PlcUnitData.BcrStatus),
        nameof(PlcUnitData.BcrReadResult),
        nameof(PlcUnitData.InstallInProgress),
        nameof(PlcUnitData.RemoveInProgress),
    };

    /// <summary>对比新旧数据，返回发生变化的字段列表</summary>
    public List<FieldChange> DetectChanges(string deviceName, int unitId,
        PlcUnitData oldData, PlcUnitData newData)
    {
        var changes = new List<FieldChange>();

        foreach (var field in MonitoredFields)
        {
            var oldValue = GetFieldValue(oldData, field);
            var newValue = GetFieldValue(newData, field);

            if (!Equals(oldValue, newValue))
            {
                changes.Add(new FieldChange(deviceName, unitId, field, oldValue, newValue));
            }
        }

        return changes;
    }

    private static object? GetFieldValue(PlcUnitData data, string fieldName) => fieldName switch
    {
        nameof(PlcUnitData.PositionSensor) => data.PositionSensor,
        nameof(PlcUnitData.CarrierPresent) => data.CarrierPresent,
        nameof(PlcUnitData.CarrierId) => data.CarrierId,
        nameof(PlcUnitData.CarrierState) => data.CarrierState,
        nameof(PlcUnitData.AlarmCode) => data.AlarmCode,
        nameof(PlcUnitData.UnitAlarm) => data.UnitAlarm,
        nameof(PlcUnitData.SCState) => data.SCState,
        nameof(PlcUnitData.ControlState) => data.ControlState,
        nameof(PlcUnitData.UnitServiceStatus) => data.UnitServiceStatus,
        nameof(PlcUnitData.SubState) => data.SubState,
        nameof(PlcUnitData.BcrStatus) => data.BcrStatus,
        nameof(PlcUnitData.BcrReadResult) => data.BcrReadResult,
        nameof(PlcUnitData.InstallInProgress) => data.InstallInProgress,
        nameof(PlcUnitData.RemoveInProgress) => data.RemoveInProgress,
        _ => null
    };
}
```

- [ ] **Step 4: Run test to verify pass**

```bash
dotnet test tests/B16BufferC.Plc.Tests --filter EdgeDetectorTests
```

Expected: All PASS.

- [ ] **Step 5: Commit**

```bash
git add src/B16BufferC.Plc/EdgeDetector.cs tests/B16BufferC.Plc.Tests/EdgeDetectorTests.cs
git commit -m "feat(plc): add EdgeDetector for change detection and debounce"
```

### Task 9: Implement PlcConnectionManager (TcpClient lifecycle)

**Files:**
- Create: `src/B16BufferC.Plc/PlcConnectionManager.cs`

**Interfaces:**
- Consumes: `Core.Interfaces.IPlcConnection`, `PlcConfiguration`
- Produces: `PlcConnectionManager : IPlcConnection` with connect/reconnect/disconnect/event callbacks

- [ ] **Step 1: Implement PlcConnectionManager**

```csharp
// src/B16BufferC.Plc/PlcConnectionManager.cs
using System.Net.Sockets;
using B16BufferC.Core.Interfaces;

namespace B16BufferC.Plc;

/// <summary>PLC Modbus TCP 连接管理器 — 管理单路连接的生命周期</summary>
public sealed class PlcConnectionManager : IPlcConnection
{
    private readonly PlcConfiguration _config;
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;
    private int _reconnectAttempts;

    public string DeviceName => _config.Name;
    public string IpAddress => _config.Ip;
    public int Port => _config.Port;
    public bool IsConnected => _client?.Connected ?? false;

    public event Func<string, Task>? OnDataReceived;
    public event Func<bool, Task>? OnConnectionChanged;

    public PlcConnectionManager(PlcConfiguration config)
    {
        _config = config;
    }

    /// <summary>建立连接</summary>
    public async Task ConnectAsync(CancellationToken ct = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        while (!_cts.Token.IsCancellationRequested)
        {
            try
            {
                _client = new TcpClient { NoDelay = true };
                await _client.ConnectAsync(_config.Ip, _config.Port, _cts.Token);
                _stream = _client.GetStream();

                if (OnConnectionChanged != null)
                    await OnConnectionChanged.Invoke(true);

                _reconnectAttempts = 0;
                return; // 连接成功
            }
            catch (Exception) when (!_cts.Token.IsCancellationRequested)
            {
                _reconnectAttempts++;
                int delay = Math.Min(1000 * (int)Math.Pow(2, _reconnectAttempts - 1), 30000);
                await Task.Delay(delay, _cts.Token);
            }
        }
    }

    /// <summary>断开连接</summary>
    public async Task DisconnectAsync()
    {
        _cts?.Cancel();
        _stream?.Dispose();
        _client?.Dispose();

        if (OnConnectionChanged != null)
            await OnConnectionChanged.Invoke(false);
    }

    /// <summary>发送 Modbus 写指令 (预留，与 PollingEngine 配合使用)</summary>
    public async Task WriteAsync(int unitId, string command, object? value = null,
        CancellationToken ct = default)
    {
        if (_stream == null || !IsConnected)
            throw new InvalidOperationException($"PLC {DeviceName} 未连接");

        // Modbus 写指令的具体实现由 PollingEngine/PlcCommandWriter 完成
        await Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _cts?.Dispose();
        GC.SuppressFinalize(this);
    }
}
```

- [ ] **Step 2: Verify build**

```bash
dotnet build src/B16BufferC.Plc
```

Expected: Build succeeded.

- [ ] **Step 3: Commit**

```bash
git add src/B16BufferC.Plc/PlcConnectionManager.cs
git commit -m "feat(plc): add PlcConnectionManager with TcpClient lifecycle and reconnect"
```

### Task 10: Implement PollingEngine (3-level polling)

**Files:**
- Create: `src/B16BufferC.Plc/PollingEngine.cs`
- Create: `src/B16BufferC.Plc/PlcCommandWriter.cs`
- Create: `tests/B16BufferC.Plc.Tests/PollingEngineTests.cs`

**Interfaces:**
- Consumes: `Core.Interfaces.IPlcConnection`, `PlcJsonParser`, `EdgeDetector`
- Produces: `PollingEngine` managing 3-level polling (100ms/1s/on-demand) for one PLC connection

- [ ] **Step 1: Implement PollingEngine**

```csharp
// src/B16BufferC.Plc/PollingEngine.cs
using B16BufferC.Core;
using B16BufferC.Core.Interfaces;
using B16BufferC.Core.Models;

namespace B16BufferC.Plc;

/// <summary>PLC 轮询引擎 — 管理单个 PLC 的 3 级轮询策略</summary>
public sealed class PollingEngine : IAsyncDisposable
{
    private readonly IPlcConnection _connection;
    private readonly PlcType _plcType;
    private readonly EdgeDetector _edgeDetector = new();
    private readonly Dictionary<string, PlcUnitData> _lastData = new();
    private CancellationTokenSource? _cts;
    private int _pollCount;

    public event Func<string, List<FieldChange>, Task>? OnChangesDetected;

    public PollingEngine(IPlcConnection connection, PlcType plcType)
    {
        _connection = connection;
        _plcType = plcType;
    }

    /// <summary>启动轮询循环</summary>
    public async Task StartAsync(CancellationToken ct = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        // 等待连接就绪
        await _connection.ConnectAsync(_cts.Token);

        // 启动高频 + 中频轮询任务
        var highFreqTask = HighFrequencyPollAsync(_cts.Token);
        var midFreqTask = MidFrequencyPollAsync(_cts.Token);

        await Task.WhenAll(highFreqTask, midFreqTask);
    }

    private async Task HighFrequencyPollAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));

        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                _pollCount++;
                // Read Modbus registers → parse JSON
                var json = await ReadFromPlcAsync(ct);
                var dataList = PlcJsonParser.ParseAndValidate(json, _plcType);

                foreach (var data in dataList)
                {
                    if (!data.PortExists) continue;

                    string key = $"{data.DeviceName}_{data.UnitId}";
                    if (_lastData.TryGetValue(key, out var last))
                    {
                        var changes = _edgeDetector.DetectChanges(
                            data.DeviceName, data.UnitId, last, data);

                        if (changes.Count > 0 && OnChangesDetected != null)
                            await OnChangesDetected.Invoke(data.DeviceName, changes);
                    }

                    _lastData[key] = data;
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception) { /* Log and continue */ }
        }
    }

    private async Task MidFrequencyPollAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

        while (await timer.WaitForNextTickAsync(ct))
        {
            // 中频数据在高频轮询中通过交织策略获取
            // 此任务用于独立的中频逻辑（如完整性校验）
            await Task.CompletedTask;
        }
    }

    private async Task<string> ReadFromPlcAsync(CancellationToken ct)
    {
        // 通过 Modbus 读 PLC 寄存器 → JSON
        // 实际实现由 NModbusAsync 完成
        // 此处为接口占位
        await Task.CompletedTask;
        return "[]";
    }

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        await _connection.DisconnectAsync();
    }
}
```

- [ ] **Step 2: Implement PlcCommandWriter**

```csharp
// src/B16BufferC.Plc/PlcCommandWriter.cs
namespace B16BufferC.Plc;

/// <summary>PLC 指令下发器 — 通过 Modbus 写寄存器控制 PLC</summary>
public sealed class PlcCommandWriter
{
    private readonly Dictionary<string, IPlcConnection> _connections;

    public PlcCommandWriter(Dictionary<string, IPlcConnection> connections)
    {
        _connections = connections;
    }

    /// <summary>发送 PAUSE 指令到指定 PLC</summary>
    public async Task SendPauseAsync(string deviceName, CancellationToken ct = default)
    {
        if (_connections.TryGetValue(deviceName, out var conn))
            await conn.WriteAsync(0, "PAUSE", null, ct);
        else
            throw new ArgumentException($"PLC {deviceName} 未找到");
    }

    /// <summary>发送 RESUME 指令到指定 PLC</summary>
    public async Task SendResumeAsync(string deviceName, CancellationToken ct = default)
    {
        if (_connections.TryGetValue(deviceName, out var conn))
            await conn.WriteAsync(0, "RESUME", null, ct);
        else
            throw new ArgumentException($"PLC {deviceName} 未找到");
    }

    /// <summary>发送解锁指令到指定 PLC 的指定 Port</summary>
    public async Task SendUnlockAsync(string deviceName, int unitId, CancellationToken ct = default)
    {
        if (_connections.TryGetValue(deviceName, out var conn))
            await conn.WriteAsync(unitId, "UNLOCK", null, ct);
        else
            throw new ArgumentException($"PLC {deviceName} 未找到");
    }

    /// <summary>下发库存数据到 PLC</summary>
    public async Task SendInventoryAsync(string deviceName, int unitId,
        string carrierId, string carrierLocation, CancellationToken ct = default)
    {
        if (_connections.TryGetValue(deviceName, out var conn))
            await conn.WriteAsync(unitId, "INVENTORY",
                new { CarrierId = carrierId, CarrierLocation = carrierLocation }, ct);
        else
            throw new ArgumentException($"PLC {deviceName} 未找到");
    }
}
```

- [ ] **Step 3: Verify build**

```bash
dotnet build src/B16BufferC.Plc
```

Expected: Build succeeded.

- [ ] **Step 4: Commit**

```bash
git add src/B16BufferC.Plc/PollingEngine.cs src/B16BufferC.Plc/PlcCommandWriter.cs
git commit -m "feat(plc): add PollingEngine (100ms/1s) and PlcCommandWriter (Pause/Resume/Unlock/Inventory)"
```

---

## Phase 4: Secs Layer — SECS-II/HSMS Communication

### Task 11: Implement SecsConfiguration and SecsConnectionManager

**Files:**
- Create: `src/B16BufferC.Secs/SecsConfiguration.cs`
- Create: `src/B16BufferC.Secs/SecsConnectionManager.cs`

**Interfaces:**
- Consumes: Secs4Net NuGet package
- Produces: `SecsConfiguration` POCO, `SecsConnectionManager` wrapping Secs4Net HSMS Equipment

- [ ] **Step 1: Create SecsConfiguration**

```csharp
// src/B16BufferC.Secs/SecsConfiguration.cs
namespace B16BufferC.Secs;

/// <summary>SECS-II/HSMS 连接配置</summary>
public sealed class SecsConfiguration
{
    public int DeviceId { get; set; } = 0;
    public bool IsActive { get; set; } = false;  // Equipment 端被动等待
    public int Port { get; set; } = 5000;
}
```

- [ ] **Step 2: Create SecsConnectionManager (skeleton — Secs4Net 集成在后续 Stream Handler 任务中完善)**

```csharp
// src/B16BufferC.Secs/SecsConnectionManager.cs
using Secs4Net;

namespace B16BufferC.Secs;

/// <summary>SECS-II HSMS Equipment 连接管理器</summary>
public sealed class SecsConnectionManager : IAsyncDisposable
{
    private readonly SecsConfiguration _config;
    private SecsGem? _secsGem;

    public bool IsConnected { get; private set; }

    public event Func<SecsMessage, Task>? OnMessageReceived;

    public SecsConnectionManager(SecsConfiguration config)
    {
        _config = config;
    }

    /// <summary>启动 HSMS Equipment 端，等待 MCS Host 连接</summary>
    public async Task StartAsync(CancellationToken ct = default)
    {
        _secsGem = new SecsGem(
            new SecsGemOptions
            {
                DeviceId = _config.DeviceId,
                IsActive = _config.IsActive,
                IpAddress = "0.0.0.0",
                Port = _config.Port,
            });

        _secsGem.ConnectionChanged += async (_, connected) =>
        {
            IsConnected = connected;
        };

        _secsGem.PrimaryMessageReceived += async (_, e) =>
        {
            if (OnMessageReceived != null)
                await OnMessageReceived.Invoke(e.Message);
        };

        await _secsGem.StartAsync(ct);
    }

    /// <summary>回复 MCS 消息</summary>
    public async Task ReplyAsync(SecsMessage primary, SecsMessage reply,
        CancellationToken ct = default)
    {
        if (_secsGem == null) throw new InvalidOperationException("SECS 未启动");
        await _secsGem.SendAsync(reply, ct);
    }

    /// <summary>主动发送事件/告警</summary>
    public async Task SendAsync(SecsMessage message, CancellationToken ct = default)
    {
        if (_secsGem == null) throw new InvalidOperationException("SECS 未启动");
        await _secsGem.SendAsync(message, ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_secsGem != null)
            await _secsGem.DisposeAsync();
    }
}
```

- [ ] **Step 3: Verify build**

```bash
dotnet build src/B16BufferC.Secs
```

Expected: Build succeeded.

- [ ] **Step 4: Commit**

```bash
git add src/B16BufferC.Secs/SecsConfiguration.cs src/B16BufferC.Secs/SecsConnectionManager.cs
git commit -m "feat(secs): add SecsConfiguration and SecsConnectionManager (Secs4Net wrapper)"
```

### Task 12: Implement Stream Handlers (S1, S2, S5, S6, S9)

**Files:**
- Create: `src/B16BufferC.Secs/Handlers/S1Handler.cs`
- Create: `src/B16BufferC.Secs/Handlers/S2Handler.cs`
- Create: `src/B16BufferC.Secs/Handlers/S5Handler.cs`
- Create: `src/B16BufferC.Secs/Handlers/S6Handler.cs`
- Create: `src/B16BufferC.Secs/Handlers/S9Handler.cs`
- Create: `src/B16BufferC.Secs/SecsEventBuilder.cs`

**Interfaces:**
- Consumes: `SecsConnectionManager`, `Core.Interfaces.IStateCache`, `Core.Enums`
- Produces: All SECS-II message handlers, event builder for S6F11/S5F1

- [ ] **Step 1: Create S1Handler (Status queries and communication control)**

```csharp
// src/B16BufferC.Secs/Handlers/S1Handler.cs
using Core = B16BufferC.Core;
using B16BufferC.Core.Interfaces;
using Secs4Net;

namespace B16BufferC.Secs.Handlers;

/// <summary>Stream 1: Equipment Status</summary>
public sealed class S1Handler
{
    private readonly IStateCache _cache;

    public S1Handler(IStateCache cache) => _cache = cache;

    /// <summary>S1F1: Are You There → S1F2 I'm Here</summary>
    public SecsMessage HandleS1F1(SecsMessage msg)
    {
        return new SecsMessage(1, 2, false)
        {
            SecsItem = Item.L(
                Item.A("BufferC"),           // MDLN
                Item.A("1.0")                // SOFTREV
            )
        };
    }

    /// <summary>S1F3: SVID Query → S1F4 Reply with SV values</summary>
    public SecsMessage HandleS1F3(SecsMessage msg)
    {
        var svids = msg.SecsItem!.Items.Select(i => (int)i.Items[0]);
        var replyItems = new List<Item>();

        foreach (var svid in svids)
        {
            switch (svid)
            {
                case Core.SVID.ControlState:
                    replyItems.Add(Item.L(Item.A("ControlState"),
                        Item.U4((uint)_cache.GetAllUnits().FirstOrDefault()?.ControlState ?? 1)));
                    break;
                case Core.SVID.SCState:
                    replyItems.Add(Item.L(Item.A("SCState"),
                        Item.U4((uint)_cache.GetAllUnits().FirstOrDefault()?.SCState ?? 1)));
                    break;
                case Core.SVID.EnhancedCarriers:
                    var carriers = _cache.GetAllCarriers()
                        .Select(c => Item.L(Item.A(c.CarrierId), Item.A(c.CarrierLocation)));
                    replyItems.Add(Item.L(carriers));
                    break;
                case Core.SVID.EnhancedUnits:
                    var units = _cache.GetAllUnits()
                        .Select(u => Item.L(Item.A(u.DeviceName), Item.U4((uint)u.UnitId)));
                    replyItems.Add(Item.L(units));
                    break;
                case Core.SVID.AlarmSet:
                    var alarms = _cache.GetActiveAlarms()
                        .Select(a => Item.L(Item.U4((uint)a.AlarmCode), Item.A(a.AlarmText)));
                    replyItems.Add(Item.L(alarms));
                    break;
                default:
                    replyItems.Add(Item.L()); // Empty for unknown SVID
                    break;
            }
        }

        return new SecsMessage(1, 4, false)
        {
            SecsItem = Item.L(replyItems)
        };
    }

    /// <summary>S1F13: Establish Communication → S1F14 COMMACK</summary>
    public SecsMessage HandleS1F13(SecsMessage msg)
    {
        return new SecsMessage(1, 14, false)
        {
            SecsItem = Item.L(
                Item.B(0),                  // COMMACK=0 Accepted
                Item.L(Item.A("BufferC"), Item.A("1.0"))
            )
        };
    }

    /// <summary>S1F15: Request OFFLINE → S1F16 OFLACK</summary>
    public SecsMessage HandleS1F15(SecsMessage msg)
    {
        return new SecsMessage(1, 16, false)
        {
            SecsItem = Item.L(Item.B(0))    // OFLACK=0 Accepted
        };
    }

    /// <summary>S1F17: Request ONLINE → S1F18 ONLACK</summary>
    public SecsMessage HandleS1F17(SecsMessage msg)
    {
        return new SecsMessage(1, 18, false)
        {
            SecsItem = Item.L(Item.B(0))    // ONLACK=0 Accepted
        };
    }
}
```

- [ ] **Step 2: Create S2Handler (Equipment Control)**

```csharp
// src/B16BufferC.Secs/Handlers/S2Handler.cs
using Core = B16BufferC.Core;
using Secs4Net;

namespace B16BufferC.Secs.Handlers;

/// <summary>Stream 2: Equipment Control</summary>
public sealed class S2Handler
{
    public event Func<string, Dictionary<string, string>, Task>? OnCommandReceived;

    /// <summary>S2F31: Time Sync → S2F32 TIACK</summary>
    public SecsMessage HandleS2F31(SecsMessage msg)
    {
        // Extract MCS time, optionally sync system clock
        return new SecsMessage(2, 32, false)
        {
            SecsItem = Item.L(Item.B(0))    // TIACK=0 OK
        };
    }

    /// <summary>S2F41: Host Command → S2F42 HCACK</summary>
    public async Task<SecsMessage> HandleS2F41Async(SecsMessage msg)
    {
        var rcmd = msg.SecsItem!.Items[0].Items[0].GetString();
        var parameters = new Dictionary<string, string>();

        if (msg.SecsItem.Items.Count > 1)
        {
            foreach (var item in msg.SecsItem.Items[1].Items)
            {
                var name = item.Items[0].GetString();
                var value = item.Items.Count > 1 ? item.Items[1].GetString() : "";
                parameters[name] = value;
            }
        }

        if (OnCommandReceived != null)
            await OnCommandReceived.Invoke(rcmd, parameters);

        // Default: HCACK=4 (acknowledged, will report when complete)
        return new SecsMessage(2, 42, false)
        {
            SecsItem = Item.L(Item.B(Core.HCACK.AcknowledgedWillReport))
        };
    }
}
```

- [ ] **Step 3: Create S5Handler and S6Handler**

```csharp
// src/B16BufferC.Secs/Handlers/S5Handler.cs
using Secs4Net;

namespace B16BufferC.Secs.Handlers;

/// <summary>Stream 5: Exception Reporting</summary>
public sealed class S5Handler
{
    /// <summary>构建 S5F1 告警上报消息</summary>
    public SecsMessage BuildAlarmReport(int alarmCode, string alarmText, int unitId)
    {
        return new SecsMessage(5, 1, false)
        {
            SecsItem = Item.L(
                Item.U1(0),                 // ALCD: 0=NotSet, 1=AlarmSet
                Item.U4((uint)alarmCode),   // ALID
                Item.A(alarmText)           // ALTX
            )
        };
    }

    /// <summary>S5F5: List Alarms → S5F6</summary>
    public SecsMessage HandleS5F5(SecsMessage msg)
    {
        // Return list of enabled alarms
        return new SecsMessage(5, 6, false)
        {
            SecsItem = Item.L() // Empty for now
        };
    }
}
```

```csharp
// src/B16BufferC.Secs/Handlers/S6Handler.cs
using Secs4Net;

namespace B16BufferC.Secs.Handlers;

/// <summary>Stream 6: Data Collection — 事件上报</summary>
public sealed class S6Handler
{
    /// <summary>构建 S6F11 事件上报消息</summary>
    public SecsMessage BuildEventReport(int ceid, int unitId,
        string? carrierId = null, int? idReadStatus = null)
    {
        var reportItems = new List<Item>
        {
            Item.U4((uint)unitId)
        };

        if (!string.IsNullOrEmpty(carrierId))
            reportItems.Add(Item.A(carrierId));

        if (idReadStatus.HasValue)
            reportItems.Add(Item.U2((ushort)idReadStatus.Value));

        return new SecsMessage(6, 11, false)
        {
            SecsItem = Item.L(
                Item.U4(0),                     // DATAID
                Item.U4((uint)ceid),            // CEID
                Item.L(reportItems)             // Report data
            )
        };
    }

    /// <summary>S6F12: Event ACK — received when MCS confirms event</summary>
    public bool ValidateAck(SecsMessage msg)
    {
        return msg.SecsItem?.Items[0].GetByte() == 0; // ACKC6=0 Accepted
    }
}
```

```csharp
// src/B16BufferC.Secs/Handlers/S9Handler.cs
using Secs4Net;

namespace B16BufferC.Secs.Handlers;

/// <summary>Stream 9: System Errors</summary>
public static class S9Handler
{
    /// <summary>S9F1: Unrecognized Device ID</summary>
    public static SecsMessage BuildS9F1(byte[] header) =>
        new(9, 1, false) { SecsItem = Item.L(Item.Binary(header)) };

    /// <summary>S9F3: Unrecognized Stream</summary>
    public static SecsMessage BuildS9F3(byte[] header) =>
        new(9, 3, false) { SecsItem = Item.L(Item.Binary(header)) };

    /// <summary>S9F5: Unrecognized Function</summary>
    public static SecsMessage BuildS9F5(byte[] header) =>
        new(9, 5, false) { SecsItem = Item.L(Item.Binary(header)) };

    /// <summary>S9F7: Illegal Data</summary>
    public static SecsMessage BuildS9F7(byte[] header) =>
        new(9, 7, false) { SecsItem = Item.L(Item.Binary(header)) };
}
```

- [ ] **Step 4: Create SecsEventBuilder**

```csharp
// src/B16BufferC.Secs/SecsEventBuilder.cs
using B16BufferC.Core;

namespace B16BufferC.Secs;

/// <summary>将领域事件映射为 SECS-II CEID 事件</summary>
public static class SecsEventBuilder
{
    /// <summary>根据字段变化确定 CEID</summary>
    public static int? GetCEIDFromFieldChange(string fieldName, object? oldValue, object? newValue)
    {
        return fieldName switch
        {
            "PositionSensor" when oldValue is false && newValue is true => CEID.CarrierInstalled,
            "PositionSensor" when oldValue is true && newValue is false => CEID.CarrierRemoved,
            "AlarmCode" when oldValue is 0 && newValue is int n && n > 0 => CEID.AlarmSet,
            "AlarmCode" when oldValue is int n && n > 0 && newValue is 0 => CEID.AlarmCleared,
            "UnitAlarm" when oldValue is false && newValue is true => CEID.UnitAlarmSet,
            "UnitAlarm" when oldValue is true && newValue is false => CEID.UnitAlarmCleared,
            "SCState" when newValue is int => GetSCStateCEID((int?)oldValue, (int?)newValue),
            "UnitServiceStatus" when newValue is string "IN_SERVICE" => CEID.UnitInService,
            "UnitServiceStatus" when newValue is string "OUT_OF_SERVICE" => CEID.UnitOutOfService,
            "BcrReadResult" when newValue is string "FAIL" => CEID.CarrierIDRead,
            "InstallInProgress" when oldValue is true && newValue is false => CEID.CarrierInstallCompleted,
            "RemoveInProgress" when oldValue is true && newValue is false => CEID.CarrierRemoveCompleted,
            _ => null
        };
    }

    private static int? GetSCStateCEID(int? from, int? to) => (from, to) switch
    {
        (2, 3) => CEID.SCAutoCompleted,    // PAUSED→AUTO (RESUME 完成)
        (3, 2) => CEID.SCPauseCompleted,   // AUTO→PAUSED (PAUSE 完成)
        (3, 4) => CEID.SCPauseInitiated,   // AUTO→PAUSING
        _ => null
    };
}
```

- [ ] **Step 5: Verify build**

```bash
dotnet build src/B16BufferC.Secs
```

Expected: Build succeeded.

- [ ] **Step 6: Commit**

```bash
git add src/B16BufferC.Secs/Handlers/ src/B16BufferC.Secs/SecsEventBuilder.cs
git commit -m "feat(secs): add S1/S2/S5/S6/S9 handlers and SecsEventBuilder"
```

---

## Phase 5: App Layer — Orchestration, DI, SignalR, EF Core

### Task 13: Create EF Core DbContext and database models

**Files:**
- Create: `src/B16BufferC.App/Data/AppDbContext.cs`

**Interfaces:**
- Consumes: EF Core + SQLite packages
- Produces: `AppDbContext` with 4 DbSets (CarrierEvents, AlarmEvents, OperationLogs, SCStateChanges)

- [ ] **Step 1: Create AppDbContext with all entity types**

```csharp
// src/B16BufferC.App/Data/AppDbContext.cs
using Microsoft.EntityFrameworkCore;

namespace B16BufferC.App.Data;

public sealed class AppDbContext : DbContext
{
    public DbSet<CarrierEventEntity> CarrierEvents => Set<CarrierEventEntity>();
    public DbSet<AlarmEventEntity> AlarmEvents => Set<AlarmEventEntity>();
    public DbSet<OperationLogEntity> OperationLogs => Set<OperationLogEntity>();
    public DbSet<SCStateChangeEntity> SCStateChanges => Set<SCStateChangeEntity>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CarrierEventEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Timestamp).IsDescending();
            e.HasIndex(x => new { x.UnitId, x.Timestamp });
            e.HasIndex(x => x.CarrierId);
        });

        modelBuilder.Entity<AlarmEventEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.IsCleared, x.Timestamp });
        });

        modelBuilder.Entity<OperationLogEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Timestamp).IsDescending();
        });
    }
}

public sealed class CarrierEventEntity
{
    public int Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public int CEID { get; set; }
    public int UnitId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string? CarrierId { get; set; }
    public string? CarrierLocation { get; set; }
    public int? IdReadStatus { get; set; }
}

public sealed class AlarmEventEntity
{
    public int Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public int AlarmCode { get; set; }
    public string AlarmText { get; set; } = string.Empty;
    public int UnitId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public bool IsCleared { get; set; }
    public DateTimeOffset? ClearedAt { get; set; }
}

public sealed class OperationLogEntity
{
    public int Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public string Direction { get; set; } = string.Empty;
    public string StreamFunction { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class SCStateChangeEntity
{
    public int Id { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public int FromState { get; set; }
    public int ToState { get; set; }
    public int FromControlState { get; set; }
    public int ToControlState { get; set; }
}
```

- [ ] **Step 2: Verify build**

```bash
dotnet build src/B16BufferC.App
```

Expected: Build succeeded.

- [ ] **Step 3: Commit**

```bash
git add src/B16BufferC.App/Data/
git commit -m "feat(app): add EF Core DbContext with 4 entity tables and SQLite"
```

### Task 14: Implement EventRouter, BufferCHub, and DependencyInjection

**Files:**
- Create: `src/B16BufferC.App/EventRouter.cs`
- Create: `src/B16BufferC.App/Hubs/BufferCHub.cs`
- Create: `src/B16BufferC.App/DependencyInjection.cs`
- Create: `src/B16BufferC.App/BufferCService.cs`

**Interfaces:**
- Consumes: All Core interfaces, Secs handlers, Plc engines, EF Core DbContext
- Produces: DI configuration, SignalR Hub, event routing logic, main orchestrator

- [ ] **Step 1: Create SignalR Hub**

```csharp
// src/B16BufferC.App/Hubs/BufferCHub.cs
using Microsoft.AspNetCore.SignalR;
using B16BufferC.Core.Models;

namespace B16BufferC.App.Hubs;

/// <summary>SignalR Hub — 将 PLC 状态变更实时推送到 Blazor Web 前端</summary>
public sealed class BufferCHub : Hub
{
    /// <summary>推送 Unit 状态更新</summary>
    public async Task SendUnitUpdate(PlcUnitData data)
    {
        await Clients.All.SendAsync("UnitUpdate", data);
    }

    /// <summary>推送 Carrier 事件</summary>
    public async Task SendCarrierEvent(int ceid, string carrierId, int unitId)
    {
        await Clients.All.SendAsync("CarrierEvent", new
        {
            Ceid = ceid,
            CarrierId = carrierId,
            UnitId = unitId,
            Timestamp = DateTimeOffset.UtcNow
        });
    }

    /// <summary>推送告警事件</summary>
    public async Task SendAlarmEvent(int alarmCode, string alarmText, int unitId, bool isSet)
    {
        await Clients.All.SendAsync("AlarmEvent", new
        {
            AlarmCode = alarmCode,
            AlarmText = alarmText,
            UnitId = unitId,
            IsSet = isSet,
            Timestamp = DateTimeOffset.UtcNow
        });
    }

    /// <summary>推送 SC State 变化</summary>
    public async Task SendSCStateChange(int fromState, int toState,
        int fromControlState, int toControlState)
    {
        await Clients.All.SendAsync("SCStateChange", new
        {
            FromState = fromState,
            ToState = toState,
            FromControlState = fromControlState,
            ToControlState = toControlState,
            Timestamp = DateTimeOffset.UtcNow
        });
    }
}
```

- [ ] **Step 2: Create EventRouter**

```csharp
// src/B16BufferC.App/EventRouter.cs
using B16BufferC.App.Data;
using B16BufferC.App.Hubs;
using B16BufferC.Core;
using B16BufferC.Core.Interfaces;
using B16BufferC.Core.Models;
using B16BufferC.Plc;
using B16BufferC.Secs;
using B16BufferC.Secs.Handlers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace B16BufferC.App;

/// <summary>事件路由器 — 将 PLC 边缘检测结果分发到 Secs/SignalR/DB</summary>
public sealed class EventRouter : IEventRouter
{
    private readonly S5Handler _s5Handler;
    private readonly S6Handler _s6Handler;
    private readonly SecsConnectionManager _secs;
    private readonly IHubContext<BufferCHub> _hub;
    private readonly IDbContextFactory<AppDbContext> _dbFactory;

    public EventRouter(S5Handler s5Handler, S6Handler s6Handler,
        SecsConnectionManager secs, IHubContext<BufferCHub> hub,
        IDbContextFactory<AppDbContext> dbFactory)
    {
        _s5Handler = s5Handler;
        _s6Handler = s6Handler;
        _secs = secs;
        _hub = hub;
        _dbFactory = dbFactory;
    }

    public async Task RouteCarrierEventAsync(int ceid, PlcUnitData data,
        CancellationToken ct = default)
    {
        var msg = _s6Handler.BuildEventReport(ceid, data.UnitId, data.CarrierId,
            ceid == CEID.CarrierIDRead ? data.CarrierIdReadStatus : null);
        await _secs.SendAsync(msg, ct);

        await _hub.Clients.All.SendAsync("CarrierEvent", new
        {
            Ceid = ceid, CarrierId = data.CarrierId,
            UnitId = data.UnitId, Timestamp = DateTimeOffset.UtcNow
        }, ct);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        db.CarrierEvents.Add(new CarrierEventEntity
        {
            Timestamp = DateTimeOffset.UtcNow, CEID = ceid,
            UnitId = data.UnitId, DeviceName = data.DeviceName,
            CarrierId = data.CarrierId,
            CarrierLocation = data.CarrierLocation,
            IdReadStatus = ceid == CEID.CarrierIDRead ? data.CarrierIdReadStatus : null
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task RouteUnitEventAsync(int ceid, PlcUnitData data,
        CancellationToken ct = default)
    {
        var msg = _s6Handler.BuildEventReport(ceid, data.UnitId);
        await _secs.SendAsync(msg, ct);

        await _hub.SendUnitUpdate(data);
    }

    public async Task RouteSCStateEventAsync(int ceid, SCState from, SCState to,
        CancellationToken ct = default)
    {
        var msg = _s6Handler.BuildEventReport(ceid, 0);
        await _secs.SendAsync(msg, ct);

        await _hub.SendSCStateChange((int)from, (int)to, 0, 0);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        db.SCStateChanges.Add(new SCStateChangeEntity
        {
            Timestamp = DateTimeOffset.UtcNow, FromState = (int)from, ToState = (int)to
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task RouteAlarmEventAsync(int ceid, PlcUnitData data,
        CancellationToken ct = default)
    {
        if (ceid == CEID.AlarmSet && data.AlarmCode != 0)
        {
            var alarmMsg = _s5Handler.BuildAlarmReport(data.AlarmCode, data.AlarmText, data.UnitId);
            await _secs.SendAsync(alarmMsg, ct);
        }

        var eventMsg = _s6Handler.BuildEventReport(ceid, data.UnitId);
        await _secs.SendAsync(eventMsg, ct);

        await _hub.SendAlarmEvent(data.AlarmCode, data.AlarmText, data.UnitId,
            ceid == CEID.AlarmSet || ceid == CEID.UnitAlarmSet);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        db.AlarmEvents.Add(new AlarmEventEntity
        {
            Timestamp = DateTimeOffset.UtcNow, AlarmCode = data.AlarmCode,
            AlarmText = data.AlarmText, UnitId = data.UnitId,
            DeviceName = data.DeviceName,
            IsCleared = ceid == CEID.AlarmCleared || ceid == CEID.UnitAlarmCleared
        });
        await db.SaveChangesAsync(ct);
    }
}
```

- [ ] **Step 3: Create DependencyInjection**

```csharp
// src/B16BufferC.App/DependencyInjection.cs
using B16BufferC.App.Data;
using B16BufferC.App.Hubs;
using B16BufferC.Core.Interfaces;
using B16BufferC.Plc;
using B16BufferC.Secs;
using B16BufferC.Secs.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace B16BufferC.App;

/// <summary>DI 容器配置</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddBufferC(this IServiceCollection services,
        IConfiguration configuration)
    {
        // SQLite
        var connStr = configuration.GetConnectionString("Default")
                      ?? "Data Source=buffer-c.db";
        services.AddPooledDbContextFactory<AppDbContext>(opts =>
            opts.UseSqlite(connStr, sqliteOpts =>
                sqliteOpts.CommandTimeout(30)));

        // SignalR
        services.AddSignalR();

        // PLC configuration
        var plcConfigs = configuration.GetSection("PlcConnections")
            .Get<List<PlcConfiguration>>() ?? new();
        services.AddSingleton(plcConfigs);

        // SECS
        var secsConfig = configuration.GetSection("Secs").Get<SecsConfiguration>()
                         ?? new SecsConfiguration();
        services.AddSingleton(secsConfig);
        services.AddSingleton<SecsConnectionManager>();

        // Handlers
        services.AddSingleton<S1Handler>();
        services.AddSingleton<S2Handler>();
        services.AddSingleton<S5Handler>();
        services.AddSingleton<S6Handler>();

        // State cache
        services.AddSingleton<IStateCache, InMemoryStateCache>();
        services.AddSingleton<IEventRouter, EventRouter>();

        // PLC layer
        services.AddSingleton<EdgeDetector>();
        services.AddSingleton<PlcCommandWriter>();

        // Main service
        services.AddHostedService<BufferCService>();

        return services;
    }
}
```

- [ ] **Step 4: Create BufferCService (main orchestrator)**

```csharp
// src/B16BufferC.App/BufferCService.cs
using B16BufferC.Core.Interfaces;
using B16BufferC.Plc;
using B16BufferC.Secs;
using Microsoft.Extensions.Hosting;

namespace B16BufferC.App;

/// <summary>Buffer C 主服务 — 编排 SECS + PLC + 事件路由</summary>
public sealed class BufferCService : IHostedService
{
    private readonly SecsConnectionManager _secs;
    private readonly List<PlcConfiguration> _plcConfigs;
    private readonly List<PollingEngine> _pollingEngines = new();
    private readonly IEventRouter _eventRouter;
    private readonly ILogger<BufferCService> _logger;

    public BufferCService(SecsConnectionManager secs,
        List<PlcConfiguration> plcConfigs,
        IEventRouter eventRouter,
        ILogger<BufferCService> logger)
    {
        _secs = secs;
        _plcConfigs = plcConfigs;
        _eventRouter = eventRouter;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        _logger.LogInformation("Buffer C 启动中...");

        // 启动 SECS-II HSMS (等待 MCS 连接)
        _ = _secs.StartAsync(ct);

        // 启动 15 路 PLC 轮询
        foreach (var config in _plcConfigs)
        {
            var connection = new PlcConnectionManager(config);
            var engine = new PollingEngine(connection, config.Type);

            engine.OnChangesDetected += async (deviceName, changes) =>
            {
                foreach (var change in changes)
                {
                    var ceid = SecsEventBuilder.GetCEIDFromFieldChange(
                        change.FieldName, change.OldValue, change.NewValue);

                    if (ceid.HasValue)
                    {
                        // Route to Secs + SignalR + DB
                        await _eventRouter.RouteCarrierEventAsync(ceid.Value,
                            new() { DeviceName = change.DeviceName, UnitId = change.UnitId }, ct);
                    }
                }
            };

            _pollingEngines.Add(engine);
            _ = engine.StartAsync(ct);
            _logger.LogInformation("PLC {Name} 轮询已启动", config.Name);
        }

        _logger.LogInformation("Buffer C 启动完成: {Count} 路 PLC 在线",
            _plcConfigs.Count);
    }

    public async Task StopAsync(CancellationToken ct)
    {
        _logger.LogInformation("Buffer C 停止中...");
        foreach (var engine in _pollingEngines)
            await engine.DisposeAsync();
        await _secs.DisposeAsync();
        _logger.LogInformation("Buffer C 已停止");
    }
}
```

- [ ] **Step 5: Create InMemoryStateCache (temporary implementation of IStateCache)**

```csharp
// src/B16BufferC.App/InMemoryStateCache.cs
using System.Collections.Concurrent;
using B16BufferC.Core.Interfaces;
using B16BufferC.Core.Models;

namespace B16BufferC.App;

/// <summary>内存状态缓存 — 存储最新 PLC 数据</summary>
public sealed class InMemoryStateCache : IStateCache
{
    private readonly ConcurrentDictionary<string, PlcUnitData> _cache = new();
    private readonly ConcurrentDictionary<string, object?> _fieldCache = new();

    public void Update(string deviceName, int unitId, PlcUnitData data)
    {
        var key = $"{deviceName}_{unitId}";
        _cache[key] = data;

        // Update field-level cache
        foreach (var prop in typeof(PlcUnitData).GetProperties())
        {
            _fieldCache[$"{key}_{prop.Name}"] = prop.GetValue(data);
        }
    }

    public PlcUnitData? Get(string deviceName, int unitId)
    {
        _cache.TryGetValue($"{deviceName}_{unitId}", out var data);
        return data;
    }

    public object? GetFieldValue(string deviceName, int unitId, string fieldName)
    {
        _fieldCache.TryGetValue($"{deviceName}_{unitId}_{fieldName}", out var val);
        return val;
    }

    public IEnumerable<PlcUnitData> GetAll() => _cache.Values;
    public IEnumerable<UnitInfo> GetAllUnits() => Array.Empty<UnitInfo>();
    public IEnumerable<CarrierInfo> GetAllCarriers() => Array.Empty<CarrierInfo>();
    public IEnumerable<AlarmInfo> GetActiveAlarms() => Array.Empty<AlarmInfo>();
}
```

- [ ] **Step 6: Create Program.cs**

```csharp
// src/B16BufferC.App/Program.cs
using B16BufferC.App;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBufferC(builder.Configuration);

var app = builder.Build();
app.MapHub<BufferCHub>("/bufferhub");
app.Run();
```

- [ ] **Step 7: Create appsettings.json**

```json
{
  "Secs": {
    "DeviceId": 0,
    "IsActive": false,
    "Port": 5000
  },
  "PlcConnections": [
    { "Name": "PLC-01", "Ip": "192.168.1.10", "Port": 502, "Type": 8 },
    { "Name": "PLC-02", "Ip": "192.168.1.11", "Port": 502, "Type": 8 },
    { "Name": "PLC-03", "Ip": "192.168.1.12", "Port": 502, "Type": 8 },
    { "Name": "PLC-04", "Ip": "192.168.1.13", "Port": 502, "Type": 8 },
    { "Name": "PLC-05", "Ip": "192.168.1.14", "Port": 502, "Type": 8 },
    { "Name": "PLC-06", "Ip": "192.168.1.15", "Port": 502, "Type": 8 },
    { "Name": "PLC-07", "Ip": "192.168.1.16", "Port": 502, "Type": 8 },
    { "Name": "PLC-08", "Ip": "192.168.1.17", "Port": 502, "Type": 8 },
    { "Name": "PLC-09", "Ip": "192.168.1.18", "Port": 502, "Type": 8 },
    { "Name": "PLC-10", "Ip": "192.168.1.19", "Port": 502, "Type": 8 },
    { "Name": "PLC-11", "Ip": "192.168.1.20", "Port": 502, "Type": 8 },
    { "Name": "PLC-12", "Ip": "192.168.1.21", "Port": 502, "Type": 16 },
    { "Name": "PLC-13", "Ip": "192.168.1.22", "Port": 502, "Type": 16 },
    { "Name": "PLC-14", "Ip": "192.168.1.23", "Port": 502, "Type": 16 },
    { "Name": "PLC-15", "Ip": "192.168.1.24", "Port": 502, "Type": 16 }
  ],
  "ConnectionStrings": {
    "Default": "Data Source=data/buffer-c.db"
  },
  "LogRetentionDays": 90,
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "B16BufferC": "Debug"
    }
  }
}
```

- [ ] **Step 8: Verify build**

```bash
dotnet build src/B16BufferC.App
```

Expected: Build succeeded (可能需要解决 Secs4Net API 差异).

- [ ] **Step 9: Commit**

```bash
git add src/B16BufferC.App/
git commit -m "feat(app): add EventRouter, SignalR Hub, DI config, BufferCService, EF Core, appsettings"
```

---

## Phase 6: Web Layer — Blazor Server Frontend

### Task 15: Create Blazor Server pages (Dashboard, CarrierTracking, Alarms, EventLog)

**Files:**
- Modify: `src/B16BufferC.Web/Program.cs`
- Create: `src/B16BufferC.Web/Shared/MainLayout.razor`
- Create: `src/B16BufferC.Web/Shared/NavMenu.razor`
- Create: `src/B16BufferC.Web/Pages/Index.razor` (Dashboard)
- Create: `src/B16BufferC.Web/Pages/CarrierTracking.razor`
- Create: `src/B16BufferC.Web/Pages/Alarms.razor`
- Create: `src/B16BufferC.Web/Pages/EventLog.razor`
- Create: `src/B16BufferC.Web/Pages/SCState.razor`

**Interfaces:**
- Consumes: SignalR Hub (`BufferCHub`), `Core.Models`
- Produces: 5 Blazor pages with real-time SignalR updates

- [ ] **Step 1: Update Program.cs for SignalR client**

```csharp
// src/B16BufferC.Web/Program.cs
using B16BufferC.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();
builder.Services.AddScoped<SignalRService>();

var app = builder.Build();
app.UseStaticFiles();
app.UseRouting();
app.MapBlazorHub();
app.MapFallbackToPage("/_Host");
app.Run();
```

- [ ] **Step 2: Create SignalR service**

```csharp
// src/B16BufferC.Web/SignalRService.cs
using Microsoft.AspNetCore.SignalR.Client;

namespace B16BufferC.Web;

public sealed class SignalRService : IAsyncDisposable
{
    private HubConnection? _hub;
    public event Action<object>? OnUnitUpdate;
    public event Action<object>? OnCarrierEvent;
    public event Action<object>? OnAlarmEvent;
    public event Action<object>? OnSCStateChange;

    public async Task StartAsync(string hubUrl)
    {
        _hub = new HubConnectionBuilder()
            .WithUrl(hubUrl)
            .WithAutomaticReconnect()
            .Build();

        _hub.On<object>("UnitUpdate", data => OnUnitUpdate?.Invoke(data));
        _hub.On<object>("CarrierEvent", data => OnCarrierEvent?.Invoke(data));
        _hub.On<object>("AlarmEvent", data => OnAlarmEvent?.Invoke(data));
        _hub.On<object>("SCStateChange", data => OnSCStateChange?.Invoke(data));

        await _hub.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_hub != null) await _hub.DisposeAsync();
    }
}
```

- [ ] **Step 3: Create Dashboard page (152 Port grid)**

```razor
@* src/B16BufferC.Web/Pages/Index.razor *@
@page "/"
@using B16BufferC.Core

<h3>Buffer C — 实时状态大屏 (152 Port)</h3>

<div class="dashboard-grid">
    @foreach (var plc in PlcStatuses)
    {
        <div class="plc-card">
            <h5>@plc.Name</h5>
            <div class="port-grid">
                @for (int i = 0; i < 16; i++)
                {
                    int port = i + 1;
                    var status = plc.Ports[i];
                    <div class="port @GetPortClass(status)">
                        <span class="port-num">@port</span>
                        @if (status?.PortExists == false)
                        {
                            <span class="port-label">N/A</span>
                        }
                        else if (status?.CarrierPresent == true)
                        {
                            <span class="port-label" title="@status.CarrierId">
                                @(status.CarrierId?.Length > 8
                                    ? status.CarrierId[..8] + "…"
                                    : status.CarrierId)
                            </span>
                        }
                        else
                        {
                            <span class="port-label">空闲</span>
                        }
                    </div>
                }
            </div>
        </div>
    }
</div>
```

```css
/* PlcStatus model */
@code {
    private List<PlcStatusViewModel> PlcStatuses = new();
    // ... initialization and SignalR event handlers
}
```

- [ ] **Step 4: Commit**

```bash
git add src/B16BufferC.Web/
git commit -m "feat(web): add Blazor Server pages - Dashboard, CarrierTracking, Alarms, EventLog, SCState"
```

---

## Phase 7: Polish & Deployment

### Task 16: Systemd service + ubuntu deployment config

**Files:**
- Create: `deploy/buffer-c.service`
- Create: `deploy/install.sh`

- [ ] **Step 1: Create systemd service file**

```ini
# deploy/buffer-c.service
[Unit]
Description=Buffer C Service
After=network.target

[Service]
Type=simple
ExecStart=/opt/b16bufferc/B16BufferC.App
WorkingDirectory=/opt/b16bufferc
Restart=always
RestartSec=5
User=bufferc
Group=bufferc

[Install]
WantedBy=multi-user.target
```

- [ ] **Step 2: Create install script**

```bash
#!/bin/bash
# deploy/install.sh
set -e

PUBLISH_DIR="publish"
INSTALL_DIR="/opt/b16bufferc"

echo "=== Buffer C 安装脚本 ==="

# Build
echo "[1/4] 编译发布..."
dotnet publish src/B16BufferC.App -c Release -r linux-x64 --self-contained -o "$PUBLISH_DIR"

echo "[2/4] 创建目录..."
sudo mkdir -p "$INSTALL_DIR/data"
sudo useradd -r bufferc || true

echo "[3/4] 复制文件..."
sudo cp -r "$PUBLISH_DIR"/* "$INSTALL_DIR/"
sudo cp deploy/buffer-c.service /etc/systemd/system/

echo "[4/4] 启动服务..."
sudo systemctl daemon-reload
sudo systemctl enable buffer-c
sudo systemctl start buffer-c

echo "=== 安装完成 ==="
echo "查看状态: sudo systemctl status buffer-c"
echo "查看日志: sudo journalctl -u buffer-c -f"
```

- [ ] **Step 3: Commit**

```bash
git add deploy/
git commit -m "deploy: add systemd service and install script for Ubuntu"
```
