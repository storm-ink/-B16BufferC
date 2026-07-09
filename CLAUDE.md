# Buffer C (STBC / Inventory-SEM)

半导体工厂自动化中间层软件 — 桥接 MCS（上游制造控制系统）与 PLC（下游可编程逻辑控制器）。

## 会话恢复指令

如果是新会话，先读取进度状态:

```
1. Read .claude/buffer-c-state.json — 了解当前 Phase/Task 进度
2. 如果 currentPhase > 0 → 使用 /goal status 查看进度
3. 如果 currentPhase == 0 → 提示用户执行 Phase 0 环境检查
```

**Context 分层原则:**
- 会话启动只加载 CLAUDE.md + MEMORY.md + state.json (~2k tokens)
- 设计文档由 Agent 启动时按需 Read，不预加载
- 每个 Phase 用独立 git worktree 隔离
- Agent 只读自己需要的文档，不加载全部 7 份

## 架构

```
MCS (制造控制系统)
  │  SECS-II / HSMS-SS (TCP/IP) — Buffer C 是 Equipment 端
  │
Buffer C ← 本项目
  │  Modbus TCP / JSON — 轮询 + 控制指令
  │
PLC ×15 (8PORT×11 + 16PORT×4, 合计 152 Port)
```

## 核心职责

- **对上 (MCS)**: SECS-II Equipment 端，响应查询/命令，主动上报事件和告警
- **对下 (PLC)**: Modbus TCP 轮询接收 JSON 状态数据，下发控制指令
- **中间层**: PLC 物理事件 → SECS-II 消息的转换；MCS 命令 → PLC 指令的转换

## 协议与数据

### SECS-II (MCS 侧)
- 传输层: HSMS-SS (SEMI E37.1, TCP/IP)
- Buffer C 角色: Equipment
- 需实现的 Stream: S1, S2, S5, S6, S9, S10
- 关键 SVID: 14(ControlState), 15(EnhancedCarriers), 21(SCState), 29(EnhancedUnits), 3(AlarmSet)
- 关键 CEID: 101-107(SC状态), 201-204(Carrier), 301-302(Unit), 401-402(UnitAlarm), 501(CarrierIDRead), 502(InventoryUpdateRequest)
- HCACK 常用值: 0=已完成, 2=无法执行, 4=已确认将上报

### Modbus/JSON (PLC 侧)
- 每个 PLC 通过独立 IP 连接，上报固定 16 条 JSON（每条 25 个固定字段）
- 8PORT 设备: unit_id 1~8 有效，9~16 标记 `port_exists=false`
- 16PORT 设备: unit_id 1~16 全部有效
- 字段名、类型、顺序固定不变；超过最大字节数截断；不允许 null 或缺字段
- 详细字段定义见 `buffer-c-plc-data-mapping.md`

### 轮询策略
| 频率 | 数据 | 用途 |
|------|------|------|
| 高频 (~100ms) | position_sensor, carrier_present, bcr_trigger, alarm_code | 事件快速响应 |
| 中频 (~1s) | device_status, control_state, sc_state, carrier_state | 状态同步 |
| 低频 (变化时) | carrier_id, barcode_data, alarm_text | 事件后读取 |

## 项目文档

所有协议和设计文档都在当前目录下，开发时请优先参考：

| 文档 | 用途 |
|------|------|
| `buffer-c-project-overview.md` | 系统架构、硬件配置 |
| `buffer-c-mcs-message-spec.md` | MCS 协议: 状态模型、SVID/CEID/RCMD 定义 |
| `buffer-c-mcs-scenario-spec.md` | 交互时序: 初始化、远程命令、事件上报、异常场景 |
| `buffer-c-secs-message-reference.md` | SECS-II 消息速查表 |
| `buffer-c-plc-data-mapping.md` | PLC 数据模型：25字段完整定义、取值范围、默认值 |
| `buffer-c-data-flow.md` | PLC↔Buffer C↔MCS 端到端时序与数据转换 |
| `buffer-c-mcs-data-requirements.md` | Buffer C→MCS 每条数据的触发条件和来源 |

## 关键设计约束

1. **事件驱动 + 边缘检测**: PLC 字段只在跳变沿触发上报（如 `position_sensor: false→true`），持续同值不重复上报
2. **缓存优先**: MCS 的 S1F3 查询从 Buffer C 内存缓存回复，不穿透查询 PLC
3. **防抖**: 同一字段连续相同值不重复触发
4. **HCACK=4 模式**: 远程命令先回复"已确认"，完成时通过 S6F11 事件通知
5. **统一 16 条**: 所有 PLC 上报固定 16 条，Buffer C 端不区分设备型号
6. **字段契约**: PLC JSON 25 字段固定顺序/类型/最大长度，不传 null，不缺字段

## 三大状态模型

- **SC State**: INIT(1) → PAUSED(2) ⇄ AUTO(3) (经由 PAUSING(4))
- **Carrier State**: INSTALLED → WAIT IN/OUT/TRANSFERRING → STORED → COMPLETED/ALTERNATE
- **Unit Alarm**: NO ALARMS ⇄ ALARMS

## 技术栈

| 层 | 技术 | 说明 |
|-----|------|------|
| 运行时 | .NET 10.0 LTS | 跨平台，Ubuntu 22.04+ 部署 |
| 语言 | C# 14 | async/await 多连接并发 |
| SECS-II/HSMS | **Secs4Net** 3.x (MIT) | SEMI E37/E5 协议栈 |
| Modbus TCP | **NModbusAsync** 3.x | 纯异步 I/O |
| 实时推送 | **SignalR** | ASP.NET Core 内建 |
| 数据库 | **SQLite** (WAL) + **EF Core** 8.x | 嵌入式，工业现场友好 |
| 前端 | **Blazor Server** (.NET 10) | 全栈 .NET 统一 |
| 测试 | **xUnit** | 现代 .NET 首选 |
| 部署 | Ubuntu 22.04+ | systemd 托管 |

## 目录结构

```
B16BufferC/
├── src/
│   ├── B16BufferC.Core/    # 领域模型、接口、枚举、状态机
│   ├── B16BufferC.Secs/    # SECS-II/HSMS 通信层 (S1/S2/S5/S6/S9/S10)
│   ├── B16BufferC.Plc/     # Modbus TCP 通信层 (15路连接、轮询、边缘检测)
│   ├── B16BufferC.App/     # 后端 Host (编排、DI、SignalR Hub、EF Core)
│   └── B16BufferC.Web/     # Blazor Server 前端 (实时大屏 + 历史查询)
├── tests/
│   ├── B16BufferC.Core.Tests/
│   ├── B16BufferC.Secs.Tests/
│   ├── B16BufferC.Plc.Tests/
│   └── B16BufferC.Web.Tests/
├── docs/
│   └── design/             # 技术设计文档
├── B16BufferC.sln
└── CLAUDE.md
```

依赖关系: `App` → `Secs` + `Plc` + `Web`; `Secs`/`Plc`/`Web` → `Core`; `App` → EF Core + SQLite

## 构建 / 运行 / 测试

```bash
# 恢复依赖
dotnet restore

# 编译
dotnet build

# 运行测试
dotnet test

# 发布 (Ubuntu x64, 自包含)
dotnet publish -c Release -r linux-x64 --self-contained -o publish/

# 运行 (开发环境)
dotnet run --project src/B16BufferC.App
```

## 编码约定

- **命名**: 遵循 [Microsoft C# 命名规范](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions)
  - 类/方法/属性: PascalCase
  - 变量/参数: camelCase
  - 接口: `I` 前缀 (如 `IEventDetector`)
  - 常量: PascalCase
  - 私有字段: `_camelCase`
- **文档注释**: 公有 API（public/protected）必须使用 `///` XML 文档注释
- **文件组织**: 一个文件一个类，文件名与类名一致
- **using 排序**: `System` → 第三方 → 项目内部
- **异步命名**: 异步方法以 `Async` 后缀结尾
- **格式化**: `.editorconfig` 强制统一格式
