# Buffer C (STBC / Inventory-SEM)

半导体工厂自动化中间层软件 — 桥接 MCS（上游制造控制系统）与 PLC（下游可编程逻辑控制器）。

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

<!-- TODO: 待确定编程语言和框架 -->

## 目录结构

<!-- TODO: 待项目初始化后补充 -->

## 构建 / 运行 / 测试

<!-- TODO: 待项目初始化后补充 -->

## 编码约定

<!-- TODO: 待确定 -->
