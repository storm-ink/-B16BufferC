# Buffer C 技术设计文档

> 版本: 1.0  
> 日期: 2026-07-09  
> 状态: 待审核

## 一、项目概述

Buffer C 是半导体工厂自动化中间层软件，桥接 MCS（上游制造控制系统）与 PLC（下游可编程逻辑控制器），同时提供基于 Web 的实时状态监控与历史查询前端。

### 核心职责

- **对上 (MCS)**: SECS-II Equipment 端，响应查询/命令，主动上报事件和告警
- **对下 (PLC)**: Modbus TCP 轮询接收 JSON 状态数据，下发控制指令
- **对用户**: Blazor Web 前端，152 Port 实时状态大屏 + 历史事件/告警查询

### 硬件规模

| 设备类型 | 数量 | 每台 Port | 合计 |
|---------|:----:|:--------:|:----:|
| 8PORT PLC | 11 | 8 | 88 |
| 16PORT PLC | 4 | 16 | 64 |
| **总计** | **15** | — | **152** |

---

## 二、技术栈

| 层 | 技术 | 版本 | 选型理由 |
|-----|------|:---:|---------|
| 运行时 | .NET | 10.0 LTS | 跨平台，Ubuntu 原生支持 |
| 语言 | C# | 14 | async/await 天然适配多连接并发 |
| SECS-II/HSMS | **Secs4Net** | 3.x (MIT) | 唯一成熟 .NET SECS-II 开源库，23k+ 下载 |
| Modbus TCP | **NModbusAsync** | 3.x | 纯异步 I/O，低延迟轮询 |
| 实时推送 | **SignalR** | — | ASP.NET Core 内建，Blazor 原生支持 |
| 数据库 | **SQLite** | — | 嵌入式、零配置、工业现场友好 |
| ORM | **EF Core** | 10.x | .NET 生态标准，SQLite provider 成熟 |
| 前端 | **Blazor Server** | .NET 10 | 全栈 .NET 统一，SignalR 实时渲染 |
| 测试 | **xUnit** | 2.x | 现代 .NET 首选测试框架 |
| 部署 | Ubuntu | 22.04+ | 生产服务器 |

---

## 三、项目结构

```
B16BufferC/
├── src/
│   ├── B16BufferC.Core/           # 领域模型、接口、枚举、常量
│   ├── B16BufferC.Secs/           # SECS-II/HSMS 通信层
│   ├── B16BufferC.Plc/            # Modbus TCP 通信层
│   ├── B16BufferC.App/            # 后端 Host（编排、DI、SignalR Hub）
│   └── B16BufferC.Web/            # Blazor Server 前端
├── tests/
│   ├── B16BufferC.Core.Tests/
│   ├── B16BufferC.Secs.Tests/
│   ├── B16BufferC.Plc.Tests/
│   └── B16BufferC.Web.Tests/
├── docs/                          # 设计文档 + 协议规格
│   └── design/                    # 本设计文档
├── B16BufferC.sln
├── CLAUDE.md
├── MEMORY.md
└── .claude/                       # Claude Code 配置
```

### 模块依赖

```
B16BufferC.App ───────────→ B16BufferC.Secs
      │                           │
      ├──────────────────→ B16BufferC.Plc
      │                           │
      ├──────────────────→ B16BufferC.Web (引用其 Pages/Components)
      │                           │
      └──────────────┬───→ B16BufferC.Core ←── 被所有项目引用
                     │
                     └───→ EF Core + SQLite
```

### 模块职责

#### B16BufferC.Core
- Carrier / Unit / Alarm 领域模型
- SVID / CEID / RCMD 枚举和常量
- SC State / Carrier State 状态机
- PLC JSON 数据模型 (25 字段)
- 公共接口定义 (IEventDetector, IStateCache, ICommandHandler)
- **零外部依赖**

#### B16BufferC.Secs
- HSMS-SS 连接管理（作为 Equipment 端）
- Stream 1/2/5/6/9/10 消息处理
- S1F3 查询 → 从缓存回复（不穿透 PLC）
- S2F41 命令解析 → 转发到 Plc 层执行
- S6F11 事件/ S5F1 告警主动上报
- Secs4Net 依赖注入封装

#### B16BufferC.Plc
- 15 路 Modbus TCP 连接池（独立 IP，`TcpClient` 管理）
- 3 级轮询策略:
  - 高频 100ms: `position_sensor`, `carrier_present`, `bcr_trigger`, `alarm_code`
  - 中频 1s: `device_status`, `control_state`, `sc_state`, `carrier_state`
  - 低频（按需）: `carrier_id`, `barcode_data`, `alarm_text`
- 跳变沿检测 + 防抖（连续同值不重复触发）
- JSON 25 字段解析与校验
- `port_exists=false` 位置跳过，不上报 MCS
- Modbus 写指令（PAUSE/RESUME/解锁/更新库存）

#### B16BufferC.App
- 通用 Host (Generic Host) 启动编排
- 依赖注入容器配置
- SignalR Hub（PLC 状态变更 → Web 实时推送）
- PLC ↔ SECS-II 数据映射与事件路由
- EF Core DbContext + SQLite 连接
- 操作日志记录（事件、告警、命令）
- 优雅关闭（PLC 断连 + SECS-II 下线）

#### B16BufferC.Web
- 实时大屏: 152 Port 状态网格（颜色编码: 空闲/占用/告警/离线）
- Carrier 追踪: 当前位置、状态、ID、停留时间
- 告警面板: 当前活跃告警列表 + 历史查询
- 事件日志: Carrier/Unit/SC 事件按时间线查询
- SC State 状态栏: INIT/PAUSED/AUTO/PAUSING + ControlState
- Blazor Server 模式（无需 Web API 层，SignalR 直连）

---

## 四、架构与数据流

### 4.1 系统架构图

```
┌──────────────────────────────────────────────────────────┐
│  MCS (制造控制系统)                                       │
│  SECS-II / HSMS-SS (TCP/IP) — Buffer C 是 Equipment 端   │
└────────────────────┬─────────────────────────────────────┘
                     │
┌────────────────────┴─────────────────────────────────────┐
│  B16BufferC.App (Host)                                   │
│  ┌──────────────────┐  ┌──────────────────┐              │
│  │ B16BufferC.Secs  │  │ B16BufferC.Plc   │              │
│  │ S1/S2/S5/S6/S9/  │  │ 15×Modbus TCP    │              │
│  │ S10 消息处理      │  │ 100ms/1s/按需轮询 │              │
│  └────────┬─────────┘  └────────┬─────────┘              │
│           │            ┌───────┴────────┐                │
│           └─────→ Core ← Domain/State/ │                │
│                  ↑       │  Event       │                │
│                  │       └───────┬──────┘                │
│                  │               │                        │
│           ┌──────┴───────┐ ┌────┴────────┐              │
│           │ SignalR Hub  │ │ EF Core      │              │
│           │ (实时推送)    │ │ + SQLite     │              │
│           └──────┬───────┘ └─────────────┘              │
└──────────────────┼───────────────────────────────────────┘
                   │
┌──────────────────┴───────────────────────────────────────┐
│  B16BufferC.Web (Blazor Server)                          │
│  实时大屏 │ Carrier 追踪 │ 告警面板 │ 事件日志            │
└──────────────────────────────────────────────────────────┘
                     │
┌────────────────────┴─────────────────────────────────────┐
│  PLC ×15 (Modbus TCP / JSON)                             │
│  8PORT×11 + 16PORT×4 = 152 Port                          │
└──────────────────────────────────────────────────────────┘
```

### 4.2 上行数据流（PLC → Buffer C → MCS / Web）

```
PLC JSON 到达 (每 100ms/1s)
  │
  ├─→ Plc 层解析 & 校验 (25 字段, port_exists 过滤)
  │
  ├─→ 跳变沿检测 (对比上次缓存)
  │     ├─ 无变化 → 丢弃
  │     └─ 有变化 → 进入事件路由
  │
  ├─→ Core 层更新状态缓存
  │
  └─→ 事件路由:
        ├─ Carrier 事件 → Secs.S6F11(CEID 203/204/201/202/501)
        ├─ SC 事件     → Secs.S6F11(CEID 101-107)
        ├─ Unit 事件   → Secs.S6F11(CEID 301/302/401/402)
        ├─ 告警       → Secs.S5F1 + S6F11(CEID 102)
        ├─ SignalR Hub → Web 实时更新
        └─ EF Core    → SQLite 历史记录
```

### 4.3 下行数据流（MCS → Buffer C → PLC）

```
MCS 消息到达
  │
  ├─→ S1F3 (SVID 查询)
  │     └─→ 从 Core 缓存读取 → 直接回复 S1F4 (不穿透 PLC)
  │
  ├─→ S2F41 (远程命令)
  │     ├─ PAUSE/RESUME
  │     │   ├─→ 检查安全条件 (door/light_curtain)
  │     │   ├─→ Plc 层 Modbus 写指令
  │     │   ├─→ 回复 S2F42 (HCACK=0/4/2)
  │     │   └─→ 等待 PLC 状态变化 → S6F11 通知
  │     │
  │     ├─→ CarrierDataInstall/Remove
  │     │   ├─→ 定位目标 unit_id
  │     │   ├─→ Plc 层 Modbus 写 (解锁)
  │     │   ├─→ 回复 S2F42 (HCACK=4)
  │     │   └─→ 等待物理完成 → S6F11 通知
  │     │
  │     └─→ InventoryDataSend
  │           ├─→ Plc 层 Modbus 写 (更新库存表)
  │           └─→ 回复 S2F42 (HCACK=0)
  │
  └─→ S1F13/F15/F17 (通讯控制)
        └─→ Secs 层直接处理，不涉及 PLC
```

---

## 五、数据库设计

### 5.1 表结构

#### CarrierEvents
| 列 | 类型 | 说明 |
|-----|------|------|
| Id | int (PK, auto) | 自增主键 |
| Timestamp | datetime | 事件发生时间 |
| CEID | int | 事件 ID (201-204, 501) |
| UnitId | int | Buffer 位置编号 (1~152) |
| DeviceName | string | 设备名称 ("buffer01"~"buffer15") |
| CarrierId | string | Carrier ID (可为空) |
| CarrierLocation | string | 物理位置 |
| IdReadStatus | int? | BCR 读码状态 (仅 CEID 501) |

#### AlarmEvents
| 列 | 类型 | 说明 |
|-----|------|------|
| Id | int (PK, auto) | 自增主键 |
| Timestamp | datetime | 告警发生时间 |
| AlarmCode | int | 告警码 (ALID) |
| AlarmText | string | 告警描述 (ALTX) |
| UnitId | int | 关联单元 |
| IsCleared | bool | 是否已清除 |
| ClearedAt | datetime? | 清除时间 |

#### OperationLogs
| 列 | 类型 | 说明 |
|-----|------|------|
| Id | int (PK, auto) | 自增主键 |
| Timestamp | datetime | 操作时间 |
| Direction | string | "MCS→BC" 或 "BC→MCS" |
| StreamFunction | string | 消息类型 (S1F3, S2F41, S6F11...) |
| Detail | string | 操作摘要 |

#### SCStateChanges
| 列 | 类型 | 说明 |
|-----|------|------|
| Id | int (PK, auto) | 自增主键 |
| Timestamp | datetime | 状态切换时间 |
| FromState | int | 旧 SCState |
| ToState | int | 新 SCState |
| FromControlState | int | 旧 ControlState |
| ToControlState | int | 新 ControlState |

### 5.2 索引策略

| 表 | 索引 | 用途 |
|-----|------|------|
| CarrierEvents | Timestamp DESC | 按时间倒序查询 |
| CarrierEvents | UnitId + Timestamp | 按位置查询历史 |
| CarrierEvents | CarrierId | 按 Carrier 追踪轨迹 |
| AlarmEvents | IsCleared + Timestamp | 活跃告警快速过滤 |
| OperationLogs | Timestamp DESC | 操作日志时间线 |

### 5.3 数据保留

| 表 | 保留策略 | 清理方式 |
|-----|:------:|------|
| CarrierEvents | 90 天 | 定时任务 (每天凌晨) |
| AlarmEvents | 90 天 | 定时任务 |
| OperationLogs | 90 天 | 定时任务 |
| SCStateChanges | 90 天 | 定时任务 |

---

## 六、关键技术设计

### 6.1 连接管理

```
TcpClient 生命周期:
  创建 → ConnectAsync(PLC_IP, 502)
       → 持续读写 (轮询 ↔ 指令)
       → 断线检测 (连续 3 次无响应)
       → 自动重连 (指数退避: 1s→2s→4s→...→30s 封顶)
       → 重连后全量同步状态

15 个 PLC 各自独立 Task.RunLongRunning → 线程池隔离
```

### 6.2 事件检测引擎

```
每次 PLC JSON 到达:
  foreach (16 条 × 15 PLC = 240 units):
    if !port_exists → skip
    foreach (关键字段):
      lastValue = _cache.Get(deviceId, unitId, fieldName)
      newValue = Parse(json[unitId][fieldName])
      if newValue != lastValue:
        _cache.Update(...)
        DetectEdge(lastValue, newValue)
          → position_sensor: false→true → CarrierInstalled(203)
          → position_sensor: true→false → CarrierRemoved(204)
          → alarm_code: 0→N           → Alarm
          → alarm_code: N→0           → AlarmClear
          → sc_state: 变化             → SC State 事件
          → ...
          → SignalR.SendAsync(...)
          → DbContext.Add(...); SaveChangesAsync()
```

### 6.3 防抖机制

- 同一字段连续相同值不重复触发
- 仅在**跳变沿**（值真正改变）时触发一次
- `install_in_progress` / `remove_in_progress` 作为辅助防抖标记

### 6.4 三级轮询

| 频率 | 字段 | 实现 |
|------|------|------|
| 100ms | `position_sensor`, `carrier_present`, `bcr_trigger`, `alarm_code` | `PeriodicTimer(100ms)` |
| 1s | `device_status`, `control_state`, `sc_state`, `carrier_state`, `sub_state`, `unit_alarm` | `PeriodicTimer(1000ms)` |
| 事件后 | `carrier_id`, `barcode_data`, `alarm_text` | 高频轮询检测到事件后立即读取 |

轮询交织策略: 高频周期触发时携带上一轮中频数据，减少请求次数。每隔 10 个高频周期（1 秒），完整拉取中频数据。

### 6.5 HCACK=4 模式

```
MCS → S2F41 (命令)
Buffer C → S2F42 (HCACK=4, "已确认，完成时通知")
Buffer C → 下发 PLC 指令 → 等待 PLC 状态变更
PLC → 状态变更 → Buffer C 检测到
Buffer C → S6F11 (CEID=完成事件) → MCS 确认
```

---

## 七、测试策略

| 层级 | 类型 | 覆盖目标 | 工具 |
|------|------|---------|------|
| Core | 单元测试 | 状态机流转、枚举映射、数据校验 | xUnit |
| Plc | 集成测试 | JSON 解析、边缘检测、防抖逻辑 | xUnit + Mock Modbus Server |
| Secs | 集成测试 | 消息组装/解析、SVID 查询回复 | xUnit + Mock HSMS |
| App | 集成测试 | 端到端事件链路、SignalR 推送 | xUnit + TestServer |
| Web | E2E 测试 | 页面渲染、交互流程 | bUnit |

---

## 八、构建与部署

### 8.1 构建

```bash
dotnet restore
dotnet build
dotnet test
dotnet publish -c Release -r linux-x64 --self-contained
```

输出: `publish/` 目录，包含所有依赖的单个可执行文件 + SQLite 运行时库。

### 8.2 Ubuntu 部署

```bash
# systemd 服务
[Unit]
Description=Buffer C Service
After=network.target

[Service]
Type=simple
ExecStart=/opt/b16bufferc/B16BufferC.App
WorkingDirectory=/opt/b16bufferc
Restart=always
RestartSec=5

[Install]
WantedBy=multi-user.target
```

### 8.3 配置 (appsettings.json)

```json
{
  "Secs": {
    "DeviceId": 0,
    "IsActive": false,        // Equipment 端，被动连接
    "Port": 5000
  },
  "PlcConnections": [
    { "Name": "PLC-01", "Ip": "192.168.1.10", "Port": 502, "Type": "8PORT" },
    { "Name": "PLC-12", "Ip": "192.168.1.21", "Port": 502, "Type": "16PORT" }
  ],
  "ConnectionStrings": {
    "Default": "Data Source=/opt/b16bufferc/data/buffer-c.db"
  },
  "LogRetentionDays": 90
}
```

---

## 九、待定事项（已记录但不阻塞实现）

以下问题已在 `docs/REVIEW-ISSUES.md` 中追踪，待后续确定：

| # | 问题 | 优先级 |
|---|------|:------:|
| 5 | 异常处理规格（PLC/MCS 断连、Modbus 写失败、SECS-II 重传） | P1 |
| 7 | CEID 104/106 定义 | P2 |
| 8 | 术语统一 | P2 |
| 9 | CIM 术语定义 | P3 |
| 10 | 源文件路径硬编码 | P3 |

---

*关联文档: CLAUDE.md, MEMORY.md, REVIEW-ISSUES.md, buffer-c-*.md*
