---
name: buffer-c-mcs-data-requirements
description: MCS 要求 Buffer C 传输的数据清单 — 传什么、何时传、数据从哪来
tags: [project/b16-buffer-c]
metadata:
  node_type: document
  type: reference
---

# MCS 数据需求清单

> **范围**: Buffer C → MCS 的所有数据传输需求，按传输方向（被动响应 / 主动上报）和触发时机分类。

---

## 一、总览

Buffer C 与 MCS 的数据传输分三大类：

| 分类 | 方向 | 说明 | 消息类型 |
|------|:---:|------|---------|
| **① 被动响应** | MCS→Buffer C→MCS | MCS 先发请求，Buffer C 回复 | S1F2/F4/F14/F16/F18, S2F32/F42 |
| **② 事件上报** | Buffer C→MCS | 物理世界变化时主动推送 | S6F11 |
| **③ 告警上报** | Buffer C→MCS | 异常发生时主动推送 | S5F1 + S6F11 |

---

## 二、被动响应（MCS 查询/命令 → Buffer C 回复）

### 2.1 握手与通讯建立

| 时机 | MCS 发 | Buffer C 回复 | 数据内容 | PLC 数据源 |
|------|-------|-------------|---------|-----------|
| 初始化握手 | S1F13 (建立通讯) | **S1F14** (COMMACK) | `COMMACK=0` | 无需 PLC 数据 |
| 请求 ONLINE | S1F17 (请求ONLINE) | **S1F18** (ONLACK) | `ONLACK=0` | 无需 PLC 数据 |
| 握手确认 | S1F1 (AreYouThere) | **S1F2** (I'm Here) | `MDLN + SOFTREV` | 无需 PLC 数据（固件定值） |
| 时间同步 | S2F31 (时间同步) | **S2F32** (TIACK) | `TIACK=0` | 无需 PLC 数据 |
| 请求 OFFLINE | S1F15 (请求OFFLINE) | **S1F16** (OFLACK) | `OFLACK=0` | 无需 PLC 数据 |

> **数据来源**: 这些是 SECS-II 协议层面的标准应答，数据由 Buffer C 自身维护，**不依赖 PLC**。

### 2.2 SVID 查询响应（S1F3 → S1F4）

MCS 随时可能通过 S1F3 查询以下 SVID，Buffer C 需从**最近一次 PLC 上报的缓存**中回复：

| SVID | 名称 | 回复数据来源 (PLC JSON 字段) | 说明 |
|:----:|------|----------------------------|------|
| **14** | ControlState | `control_state` | 1=OFFLINE, 2=GOING_OFFLINE, 3=HOST_OFFLINE, 4=ONLINE_LOCAL, 5=ONLINE_REMOTE |
| **15** | EnhancedCarriers | `carrier_present`, `carrier_id`, `carrier_state`, `carrier_location` 等 | 所有 Carrier 详细信息 |
| **21** | SCState | `sc_state` | 1=INIT, 2=PAUSED, 3=AUTO, 4=PAUSING |
| **29** | EnhancedUnits | `devicename`, `unit_id`, `device_status`, `unit_service_status` | 所有 Buffer Unit 信息 |
| **3** | AlarmSet | `alarm_code`, `sub_state` | 告警集合 |

> **响应策略**: Buffer C 从内存缓存中读取，**不穿透查询 PLC**。缓存由 PLC 轮询数据持续更新。

### 2.3 远程命令响应（S2F41 → S2F42）

MCS 下发远程命令，Buffer C 处理后回复 HCACK：

| 命令 | 收到时 Buffer C 动作 | HCACK | 后续动作 |
|------|-------------------|:-----:|---------|
| **PAUSE** | 检查安全条件(door/light_curtain)→通知 PLC 暂停 | `0`=已完成 / `4`=将完成并上报 / `2`=当前无法执行 | → PLC sc_state 变化 → 上报 S6F11(SCPauseCompleted=105) |
| **RESUME** | 通知 PLC 恢复运行 | `0` / `4` | → PLC sc_state 变化 → 上报 S6F11(SCAutoCompleted=103) |
| **CarrierDataInstall** | 解析{CARRIERID, CARRIERLOC}→确定目标位置→解锁 | `4` (将完成) | → 等待物理放入完成 → 上报 S6F11(Completed=201) |
| **CarrierDataRemove** | 确认 Carrier 在位→通知 PLC 准备取走 | `4` (将完成) | → 等待物理取走完成 → 上报 S6F11(Completed=202) |
| **InventoryDataSend** | 接收 MCS 批量数据→写入 PLC | `0` | → PLC 更新本地库存 |

---

## 三、主动上报事件（物理世界变化触发）

这是 Buffer C 最核心的职责——**检测 PLC 数据变化，组装成 SECS-II 事件推送给 MCS**。

### 3.1 Carrier 事件

|  CEID   | 事件名称                    | 触发条件 (PLC 数据变化)                             | 上报数据                                |
| :-----: | ----------------------- | ------------------------------------------- | ----------------------------------- |
| **203** | CarrierInstalled        | `position_sensor: false → true`             | CEID + UnitID + Timestamp           |
| **204** | CarrierRemoved          | `position_sensor: true → false`             | CEID + UnitID + Timestamp           |
| **501** | CarrierIDRead           | BCR 读码完成 (`bcr_status=COMPLETED` 或 `ERROR`) | CEID + `IDReadStatus` + `CarrierID` |
| **201** | CarrierInstallCompleted | 安装流程全部完成                                    | CEID + CarrierID + UnitID           |
| **202** | CarrierRemoveCompleted  | 取走流程全部完成                                    | CEID + CarrierID + UnitID           |

#### Carrier 完整事件链（以自动放入为例）

```
时间线  PLC 信号变化                    Buffer C 上报
  │
  │  position_sensor: 0→1
  ├──→ 检测到到位
  │                                ──→ S6F11 (CEID=203 CarrierInstalled)
  │
  │  bcr_status: IDLE→READING→COMPLETED
  ├──→ BCR 读码结果
  │    成功: barcode_data="CARR-xxx"   ──→ S6F11 (CEID=501 CarrierIDRead,
  │    失败: bcr_read_result=FAIL          IDReadStatus, CarrierID)
  │
  │  install_in_progress: true→false
  ├──→ Carrier 完全就位
  │                                ──→ S6F11 (CEID=201 CarrierInstallCompleted)
  │
  ▼   carrier_state: STORED
```

### 3.2 SC 状态事件

| CEID | 事件名称 | 触发条件 (PLC 数据变化) | 说明 |
|:----:|---------|----------------------|------|
| **101** | AlarmCleared | `sub_state: ALARM→NO_ALARM` | 告警清除 |
| **102** | AlarmSet | `sub_state: NO_ALARM→ALARM` | 告警产生 |
| **103** | SCAutoCompleted | `sc_state: 2→3` (PAUSED→AUTO) | RESUME 完成 |
| **105** | SCPauseCompleted | `sc_state: 3→2` (AUTO→PAUSED) | PAUSE 完成 |
| **107** | SCPauseInitiated | PAUSE 命令执行中 | PAUSE 开始 |

> **注意**: CEID 104、106 在文档中预留，当前未使用。

### 3.3 Unit 事件

| CEID | 事件名称 | 触发条件 (PLC 数据变化) | 说明 |
|:----:|---------|----------------------|------|
| **301** | UnitInService | `unit_service_status: OUT_OF_SERVICE→IN_SERVICE` | 设备恢复服务 |
| **302** | UnitOutOfService | `unit_service_status: IN_SERVICE→OUT_OF_SERVICE` | 设备停止服务 |
| **401** | UnitAlarmCleared | `unit_alarm: true→false` | 单元告警清除 |
| **402** | UnitAlarmSet | `unit_alarm: false→true` | 单元告警产生 |

### 3.4 特殊事件

| CEID | 事件名称 | 触发条件 | 说明 |
|:----:|---------|---------|------|
| **502** | InventoryUpdateRequest | Buffer C 判断需要同步库存时 | Buffer C 主动请求 MCS 下发库存数据 |
| **1-3** | ControlState 切换 | `control_state` 值变化 | 1→2→3→5 等 |

---

## 四、主动上报告警

| SECS-II | 触发条件 (PLC 数据变化) | 上报数据 |
|---------|----------------------|---------|
| **S5F1** | `alarm_code: 0→非0` | ALCD(告警等级) + ALID(告警码) + ALTX(告警描述) |
| **S6F11** (CEID=102) | `sub_state: NO_ALARM→ALARM` | AlarmSet 事件 |
| **S6F11** (CEID=402) | `unit_alarm: false→true` | UnitAlarmSet 事件 |

**告警清除链**:
```
S6F11 (CEID=401 UnitAlarmCleared)  ←  unit_alarm: true→false
S6F11 (CEID=101 AlarmCleared)       ←  sub_state: ALARM→NO_ALARM
```

---

## 五、按 PLC 字段汇总触发逻辑

每条 PLC JSON 数据到达 Buffer C 后，按以下规则检测变化并决定是否上报：

| PLC JSON 字段 | 变化检测 | 触发上报 |
|--------------|---------|---------|
| `position_sensor` | `false→true` | → S6F11 (CEID=203 CarrierInstalled) + 启动 BCR |
| `position_sensor` | `true→false` | → S6F11 (CEID=204 CarrierRemoved) |
| `bcr_status` | `→COMPLETED` | → S6F11 (CEID=501 CarrierIDRead) |
| `bcr_status` | `→ERROR` | → S6F11 (CEID=501 CarrierIDRead, IDReadStatus=1) |
| `install_in_progress` | `true→false` | → S6F11 (CEID=201 CarrierInstallCompleted) |
| `remove_in_progress` | `true→false` | → S6F11 (CEID=202 CarrierRemoveCompleted) |
| `sc_state` | 值变化 | → S6F11 (CEID=103/105/107 SC状态事件) |
| `control_state` | 值变化 | → S6F11 (CEID=1~3 ControlState切换) |
| `unit_service_status` | 值变化 | → S6F11 (CEID=301/302 Unit事件) |
| `alarm_code` | `0→非0` | → S5F1 (告警) + S6F11 (CEID=102/402) |
| `alarm_code` | `非0→0` | → S6F11 (CEID=401/101 告警清除) |
| `unit_alarm` | 值变化 | → S6F11 (CEID=401/402 Unit告警) |
| `carrier_state` | 值变化 | 状态机流转，部分变化伴随上述事件 |
| — (MCS 主动 S1F3) | — | → S1F4 (从缓存回复，不触发新上报) |
| — (MCS 主动 S2F41) | — | → S2F42 (回复 HCACK) |

---

## 六、上报频率控制

| 事件类型 | 上报频率 | 说明 |
|---------|:-------:|------|
| SVID 查询回复 (S1F4) | MCS 发起时 | 被动，无频率限制 |
| 命令回复 (S2F42) | MCS 发起时 | 被动，无频率限制 |
| Carrier 事件 (CEID 201-204) | **事件触发** | sensor 变化每次都要报，注意防抖 |
| BCR 事件 (CEID 501) | **事件触发** | BCR 完成一次报一次 |
| SC 状态事件 (CEID 101-107) | **事件触发** | sc_state 变化才报 |
| Unit 事件 (CEID 301/302) | **事件触发** | 状态切换时报 |
| Unit 告警 (CEID 401/402) | **事件触发** | 告警产生/清除时报 |
| 告警 (S5F1) | **事件触发** | 告警产生时报 |

> **防抖原则**: 同一 PLC 同一字段值连续上报相同时，第二次不上报。如 `position_sensor` 持续为 `true`，只在 `false→true` 的跳变沿触发一次，而不是每轮轮询都报。

---

## 七、相关笔记

- [[buffer-c-mcs-message-spec]] — SVID/CEID/RCMD 完整定义
- [[buffer-c-mcs-scenario-spec]] — 交互时序参考
- [[buffer-c-plc-data-mapping]] — PLC 数据模型与字段定义
- [[buffer-c-data-flow]] — 三层端到端数据流
- [[buffer-c-secs-message-reference]] — SECS-II 消息速查
- [[buffer-c-project-overview]] — 系统架构

**How to apply:** 将此文档作为 Buffer C 开发时 MCS 数据上报的实现清单，逐条实现、逐条勾销。
