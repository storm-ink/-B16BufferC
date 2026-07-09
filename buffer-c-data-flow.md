---
name: buffer-c-data-flow
description: PLC → Buffer C → MCS 三层交互数据流 — 各场景端到端时序与数据转换
tags: [project/b16-buffer-c]
metadata:
  node_type: document
  type: reference
---

# Buffer C 交互数据流

> **范围**: MCS (SECS-II/HSMS) ↔ Buffer C ↔ PLC (Modbus TCP/JSON) 三层架构下的完整数据流动。
>
> **阅读前提**: 理解 PLC JSON 数据模型 [[buffer-c-plc-data-mapping]] 与 SECS-II 消息 [[buffer-c-mcs-scenario-spec]]。

---

## 一、系统数据流总览

```
┌─────────────────────────────────────────────────────────────────┐
│  MCS (制造控制系统)                          SECS-II / HSMS-SS │
│      ↑  S6F11 事件上报       ↓  S1F3/S2F41 查询/命令           │
└──────────┬──────────────────────────────────┬───────────────────┘
           │                                  │
           │      Buffer C (中间层软件)        │
           │  ┌──────────────────────────┐    │
           │  │ • SECS-II 协议栈          │    │
           │  │ • 数据映射 (JSON↔SECS-II) │    │
           │  │ • 事件检测与触发          │    │
           │  │ • 命令解析与下发          │    │
           │  └──────────────────────────┘    │
           │                                  │
┌──────────┴──────────────────────────────────┴───────────────────┐
│  PLC ×15 (可编程逻辑控制器)              Modbus TCP / JSON    │
│      ↑  Modbus 写(控制)    ↓  JSON 上报(状态+事件)              │
└─────────────────────────────────────────────────────────────────┘
```

### 数据流向分类

| 流向 | 方向 | 协议 | 内容 |
|------|------|------|------|
| **PLC→Buffer C** | 上行 | Modbus TCP / JSON | 设备状态、传感器信号、Carrier 数据、BCR 结果、告警 |
| **Buffer C→MCS** | 上行 | SECS-II (S6F11/S5F1/S1F2…) | 事件上报、告警、状态回复 |
| **MCS→Buffer C** | 下行 | SECS-II (S1F3/S2F41…) | 状态查询、远程命令 |
| **Buffer C→PLC** | 下行 | Modbus TCP | 控制指令(启停/解锁/通知) |

---

## 二、各场景数据流

---

### 场景 1：系统初始化（OFFLINE → ONLINE）

这是系统启动的关键流程，Buffer C 需要先从 PLC 获取初始状态，才能应答 MCS。

```
PLC                          Buffer C                          MCS
│                              │                               │
│   ① Modbus TCP 连接建立       │                               │
│←────── 轮询请求 ────────────│                               │
│────── JSON 状态上报 ──────→│                               │
│                              │                               │
│                              │   ② SECS-II 通讯建立           │
│                              │←──── S1F13 (建立通讯) ────────│
│                              │──── S1F14 (COMMACK=0) ──────→│
│                              │                               │
│                              │   ③ ONLINE 请求                │
│                              │←──── S1F17 (请求ONLINE) ──────│
│                              │──── S1F18 (ONLACK=0) ───────→│
│                              │                               │
│                              │   ④ 握手 + 时间同步            │
│                              │←──── S1F1 (AreYouThere) ──────│
│                              │──── S1F2 (MDLN+SOFTREV) ────→│
│                              │←──── S2F31 (时间同步) ────────│
│                              │──── S2F32 (TIACK) ──────────→│
│                              │                               │
│                              │   ⑤ MCS 查询全部状态           │
│                              │←──── S1F3 (SVID=21 SCState) ──│
│   ⑥ 实时读取 PLC 寄存器       │                               │
│←────── 读 SCState ──────────│                               │
│────── sc_state=3(AUTO) ───→│                               │
│                              │──── S1F4 (SCState=3) ───────→│
│                              │                               │
│                              │←──── S1F3 (SVID=14,15,29,3) ─│
│   ⑥ 批量读取 PLC 寄存器       │                               │
│←────── 读全部状态 ──────────│                               │
│────── JSON 全量状态 ──────→│                               │
│                              │──── S1F4 (全部SV值) ─────────→│
│                              │                               │
│   ⑦ 初始化完成，进入正常轮询     │                               │
```

#### 数据转换：SVID 查询响应

| MCS 查询 (S1F3) | Buffer C 动作 | PLC 数据源 (JSON 字段) |
|----------------|--------------|----------------------|
| SVID 14 (ControlState) | 从最近一次 PLC 数据中提取 | `control_state` |
| SVID 21 (SCState) | 从最近一次 PLC 数据中提取 | `sc_state` |
| SVID 15 (EnhancedCarriers) | 从最近一次 PLC 数据中组装 | `carrier_present`, `carrier_id`, `carrier_state` |
| SVID 29 (EnhancedUnits) | 从最近一次 PLC 数据中组装 | `devicename`, `unit_id`, `device_status` |
| SVID 3 (AlarmSet) | 从最近一次 PLC 数据中提取 | `alarm_code`, `alarm_text` |

#### Buffer C 内部逻辑

```
初始化状态机:
  INIT → 等待 PLC JSON 首次上报 → 缓存全量状态 → 应答 MCS → ONLINE
```

---

### 场景 2：正常轮询（状态同步）

系统正常运行时的周期性数据采集。

```
PLC                          Buffer C                          MCS
│                              │                               │
│   ── 循环: 每 100ms~1s ──    │                               │
│                              │                               │
│←────── Modbus 读请求 ───────│                               │
│────── JSON 状态数据 ──────→│                               │
│                              │                               │
│   ① 状态缓存更新              │                               │
│   ② 状态变化检测              │                               │
│   ┌──────────────────┐      │                               │
│   │ 比较 vs 上次状态   │      │                               │
│   │ • position_sensor │      │                               │
│   │ • alarm_code      │      │                               │
│   │ • carrier_present  │      │                               │
│   └──────────────────┘      │                               │
│                              │                               │
│   ③ 如有变化 → 触发事件上报   │                               │
│   ④ 如无变化 → 继续等待      │                               │
│                              │                               │
│   MCS 可能随时发起 S1F3 查询   │                               │
│                              │←──── S1F3 (SVID=xx) ────────│
│   ⑤ 从缓存直接回复，不再读 PLC  │                               │
│                              │──── S1F4 (缓存SV值) ─────────→│
```

#### Buffer C 内部逻辑

```
轮询处理逻辑:
  PLC JSON 到达 → 更新本地缓存
     → 对比上次缓存，检测变化
        ├─ 无变化 → 丢弃，等待下一轮
        ├─ sensor 变化 → 进入场景3/4/6
        └─ alarm 变化 → 进入场景7
  MCS S1F3 查询 → 直接返回缓存数据（不穿透到 PLC）
```

---

### 场景 3：Carrier Install（AGV 自动放入）

这是最核心的物理事件流 — Carrier 被放入 Buffer 位置。

```
PLC                          Buffer C                          MCS
│                              │                               │
│   ① Carrier 物理到位          │                               │
│   position_sensor: 0 → 1     │                               │
│                              │                               │
│←────── 轮询到 sensor 变化 ────│                               │
│────── {position_sensor:1,  ─→│                               │
│        carrier_present:true, │                               │
│        install_in_progress:  │                               │
│          true}               │                               │
│                              │                               │
│   ② Buffer C 检测到 Carrier   │                               │
│      到位事件                 │                               │
│                              │──── S6F11 (CEID=203           │
│                              │       CarrierInstalled) ────→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │                               │
│   ③ BCR 自动触发读取          │                               │
│←────── 下发 BCR 触发信号 ────│                               │
│                              │                               │
│   BCR 开始读码               │                               │
│   bcr_status: IDLE→READING   │                               │
│                              │                               │
│   ④ BCR 完成读码              │                               │
│   ┌─ 成功分支 ────────────┐  │                               │
│   │ bcr_status: COMPLETED  │  │                               │
│   │ barcode_data:          │  │                               │
│   │   "CARR-12345"         │  │                               │
│   │ bcr_read_result:       │  │                               │
│   │   SUCCESS              │  │                               │
│   └────────────────────────┘  │                               │
│   ┌─ 失败分支 ────────────┐  │                               │
│   │ bcr_status: ERROR      │  │                               │
│   │ barcode_data: ""       │  │                               │
│   │ bcr_read_result: FAIL  │  │                               │
│   └────────────────────────┘  │                               │
│                              │                               │
│←────── 轮询到 BCR 完成 ──────│                               │
│────── JSON (带barcode) ────→│                               │
│                              │                               │
│   ⑤ Buffer C 上报 BCR 结果    │                               │
│                              │──── S6F11 (CEID=501           │
│                              │       CarrierIDRead,          │
│                              │       IDReadStatus=0,         │
│                              │       CarrierID=CARR-12345)   │
│                              │   ──────────────────────────→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │                               │
│   ⑥ Buffer C 上报安装完成     │                               │
│                              │──── S6F11 (CEID=201           │
│                              │       CarrierInstallCompleted)│
│                              │   ──────────────────────────→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │                               │
│   carrier_state: STORED      │                               │
│   install_in_progress: false │                               │
│                              │                               │
│   ⑦ PLC 更新状态              │                               │
│←────── 写寄存器(清除安装标记) ─│                               │
```

#### 数据转换：Carrier Install 事件

| 步骤 | PLC JSON 变化 | → Buffer C 生成 SECS-II 消息 |
|------|-------------|---------------------------|
| ① | `position_sensor: 1` | 触发检测 |
| ② | — | **S6F11** (CEID=203 CarrierInstalled) |
| ③ | — | 写 Modbus 触发 BCR |
| ④ | `barcode_data: "CARR-12345"` | — |
| ⑤ | — | **S6F11** (CEID=501 CarrierIDRead, ID=CARR-12345) |
| ⑥ | — | **S6F11** (CEID=201 CarrierInstallCompleted) |

---

### 场景 4：Carrier Remove（AGV 自动取走）

```
PLC                          Buffer C                          MCS
│                              │                               │
│   ① position_sensor: 1→0    │                               │
│   carrier_present: true→false│                               │
│                              │                               │
│←────── 轮询到变化 ───────────│                               │
│────── JSON ────────────────→│                               │
│                              │                               │
│   ② Buffer C 检测到取走       │                               │
│                              │──── S6F11 (CEID=204           │
│                              │       CarrierRemoved) ──────→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │──── S6F11 (CEID=202           │
│                              │       CarrierRemoveCompleted)│
│                              │   ──────────────────────────→│
│                              │←──── S6F12 (ACKC6) ──────────│
```

---

### 场景 5：MCS 远程命令

#### 5a. PAUSE / RESUME

```
PLC                          Buffer C                          MCS
│                              │                               │
│                              │←──── S2F41 (RCMD=PAUSE) ─────│
│                              │                               │
│   ① Buffer C 检查 PLC 状态    │                               │
│   ← 检查 door_status: CLOSED │                               │
│   ← 检查 light_curtain: false│                               │
│   ← 检查 carrier_present     │                               │
│                              │                               │
│   ┌─ 安全条件满足 ──────────┐│                               │
│                              │                               │
│   ② 下发 PAUSE 到 PLC        │                               │
│────── Modbus 写(暂停) ──────→│                               │
│                              │                               │
│   ③ PLC 执行暂停             │                               │
│   sc_state: 3→2 (AUTO→PAUSED)│                               │
│                              │                               │
│←────── 轮询到状态变化 ────────│                               │
│────── JSON(sc_state=2) ────→│                               │
│                              │                               │
│   ④ 回复 MCS                 │                               │
│                              │──── S2F42 (HCACK=0) ────────→│
│                              │──── S6F11 (CEID=105           │
│                              │       SCPauseCompleted) ────→│
│                              │                               │
│   ┌─ 安全条件不满足 ────────┐│                               │
│   (door OPEN 或 carrier      │                               │
│    transferring 中)          │                               │
│                              │──── S2F42 (HCACK=2) ────────→│
│                              │   (当前无法执行)               │
│   └──────────────────────────┘│                               │
```

#### 5b. CarrierDataInstall（MCS 通知放 Carrier）

```
PLC                          Buffer C                          MCS
│                              │                               │
│                              │←──── S2F41 (RCMD=             │
│                              │       CarrierDataInstall,     │
│                              │       {CARRIERID=,            │
│                              │        CARRIERLOC=}) ────────│
│                              │                               │
│   ① Buffer C 解析命令         │                               │
│   → 确定目标 unit_id          │                               │
│   → 检查是否空闲               │                               │
│                              │                               │
│   ② 解锁目标 Buffer 位置       │                               │
│────── Modbus 写(解锁) ───────→│                               │
│                              │                               │
│   ③ 回复 HCACK=4 (将完成并上报)│                               │
│                              │──── S2F42 (HCACK=4) ────────→│
│                              │                               │
│   ④ 等待物理放入               │                               │
│   (→ 等待场景3 的 Carrier     │                               │
│      Install 事件发生)        │                               │
│                              │                               │
│   ⑤ 物理放入完成时              │                               │
│   (来自场景3)                 │                               │
│                              │──── S6F11 (CEID=201           │
│                              │       CarrierInstallCompleted)│
│                              │   ──────────────────────────→│
```

#### 5c. CarrierDataRemove（MCS 通知取 Carrier）

```
PLC                          Buffer C                          MCS
│                              │                               │
│                              │←──── S2F41 (RCMD=             │
│                              │       CarrierDataRemove,      │
│                              │       {CARRIERID=}) ─────────│
│                              │                               │
│   ① 确认 Carrier 在位         │                               │
│   ② 通知 PLC 准备取走         │                               │
│────── Modbus 写(解锁取走) ───→│                               │
│                              │                               │
│   ③ 回复 HCACK=4             │                               │
│                              │──── S2F42 (HCACK=4) ────────→│
│                              │                               │
│   ④ 等待物理取走               │                               │
│   (→ 等待场景4 的 Carrier     │                               │
│      Remove 事件发生)         │                               │
│                              │                               │
│   ⑤ 取走完成时                 │                               │
│   (来自场景4)                 │                               │
│                              │──── S6F11 (CEID=202           │
│                              │       CarrierRemoveCompleted) │
│                              │   ──────────────────────────→│
```

---

### 场景 6：BCR 读码失败

```
PLC                          Buffer C                          MCS
│                              │                               │
│   [Carrier 到位]             │                               │
│   BCR 尝试读取但失败          │                               │
│                              │                               │
│←────── 轮询到 BCR 失败 ──────│                               │
│────── {                      │                               │
│        bcr_read_result: FAIL,│                               │
│        barcode_data: "",     │                               │
│        carrier_id_read_      │                               │
│          status: 1           │                               │
│       } ───────────────────→│                               │
│                              │                               │
│   ① Buffer C 上报 BCR 失败    │                               │
│                              │──── S6F11 (CEID=501           │
│                              │       CarrierIDRead,          │
│                              │       IDReadStatus=1,         │
│                              │       CarrierID=UNK-xxx) ───→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │                               │
│   ② 继续上报安装完成           │                               │
│      (带 UNK carrier)        │                               │
│                              │──── S6F11 (CEID=201           │
│                              │       CarrierInstallCompleted,│
│                              │       CarrierID=UNK-xxx) ───→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │                               │
│   ③ 等待 MCS 或人工处理        │                               │
│   → MCS 可能下发               │                               │
│     InventoryDataSend         │                               │
│     来更新 CarrierID          │                               │
```

---

### 场景 7：告警上报

```
PLC                          Buffer C                          MCS
│                              │                               │
│   ① PLC 检测到告警            │                               │
│   alarm_code: 0 → 1015       │                               │
│   alarm_text: "BCR Timeout"  │                               │
│   unit_alarm: false → true   │                               │
│                              │                               │
│←────── 轮询到告警变化 ─────────│                               │
│────── JSON(带告警) ─────────→│                               │
│                              │                               │
│   ② Buffer C 上报告警         │                               │
│                              │──── S5F1 (ALCD=1,             │
│                              │       ALID=1015,              │
│                              │       ALTX="BCR Timeout")   →│
│                              │←──── S5F2 (ACKC5) ──────────│
│                              │                               │
│   ③ 上报 AlarmSet 事件        │                               │
│                              │──── S6F11 (CEID=102           │
│                              │       AlarmSet) ────────────→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │                               │
│   ④ 上报 UnitAlarmSet        │                               │
│                              │──── S6F11 (CEID=402           │
│                              │       UnitAlarmSet,           │
│                              │       UnitID=1) ────────────→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │                               │
│   [告警清除]                  │                               │
│   alarm_code: 1015 → 0       │                               │
│                              │                               │
│←────── 轮询到告警清除 ─────────│                               │
│────── JSON(alarm_code=0) ───→│                               │
│                              │                               │
│   ⑤ Buffer C 清除告警上报      │                               │
│                              │──── S6F11 (CEID=401           │
│                              │       UnitAlarmCleared) ────→│
│                              │──── S6F11 (CEID=101           │
│                              │       AlarmCleared) ────────→│
```

#### 数据转换：告警事件

| PLC JSON 字段 | → SVID 映射 | → CEID 映射 |
|--------------|------------|------------|
| `alarm_code` | SVID 3 (AlarmSet) | CEID 102 (AlarmSet) / 101 (Cleared) |
| `alarm_text` | ALTX (S5F1 内容) | — |
| `unit_alarm=true` | — | CEID 402 (UnitAlarmSet) |
| `unit_alarm=false` | — | CEID 401 (UnitAlarmCleared) |

---

### 场景 8：InventoryDataSend（MCS 批量下发库存）

```
PLC                          Buffer C                          MCS
│                              │                               │
│   [Buffer C 侧触发]           │                               │
│   ① 当 PLC 检测到库存变化时     │                               │
│                              │                               │
│                              │──── S6F11 (CEID=502           │
│                              │       InventoryUpdateRequest)│
│                              │   ──────────────────────────→│
│                              │←──── S6F12 (ACKC6) ──────────│
│                              │                               │
│                              │   ② MCS 开始批量下发            │
│                              │←──── S2F41 (InventoryDataSend,│
│                              │       {CARRIERID1, LOC1}) ───│
│                              │──── S2F42 (HCACK=0) ────────→│
│                              │                               │
│                              │←──── S2F41 (InventoryDataSend,│
│                              │       {CARRIERID2, LOC2}) ───│
│                              │──── S2F42 (HCACK=0) ────────→│
│                              │←──── ... 重复 ... ───────────│
│                              │                               │
│   ③ Buffer C 将库存数据写入 PLC │                               │
│────── Modbus 写(更新库存表) ──→│                               │
│                              │                               │
│   ④ PLC 更新本地库存          │                               │
│   carrier_id: 更新为 MCS 指定 │                               │
│   的值                       │                               │
```

---

## 三、数据流汇总表

| # | 场景 | 触发源 | PLC→Buffer C | Buffer C 内部逻辑 | Buffer C→MCS | MCS→Buffer C |
|---|------|--------|-------------|-----------------|-------------|-------------|
| 1 | 初始化 | 系统启动 | JSON 全量状态 | 缓存状态，应答 S1F3 | S1F2/S1F4/S1F14/S1F18 | S1F13/S1F17/S1F1/S2F31 |
| 2 | 正常轮询 | 定时器 | JSON 增量/全量状态 | 缓存更新 + 变化检测 | — (被动等待查询) | S1F3 (随时查询) |
| 3 | Carrier Install | sensor 上升沿 | position_sensor+carrier_id | 检测到位→触发BCR→上报MCS | S6F11×3 (CEID 203/501/201) | S6F12 (ACK) |
| 4 | Carrier Remove | sensor 下降沿 | position_sensor=0 | 检测取走→上报MCS | S6F11×2 (CEID 204/202) | S6F12 (ACK) |
| 5a | PAUSE/RESUME | MCS 命令 | sc_state 变化 | 检查安全条件→下发PLC→回复 | S2F42 + S6F11 | S2F41 |
| 5b | CarrierDataInstall | MCS 命令 | — | 解析→解锁位置→回复→等待物理完成 | S2F42 + S6F11 | S2F41 |
| 5c | CarrierDataRemove | MCS 命令 | — | 确认在位→通知PLC→回复→等待物理完成 | S2F42 + S6F11 | S2F41 |
| 6 | BCR 失败 | BCR 超时/错误 | bcr_read_result=FAIL | 上报 UNK carrier | S6F11 (CEID 501+201) | S6F12 |
| 7 | 告警 | alarm_code 变化 | alarm_code+alarm_text | 触发告警上报链 | S5F1 + S6F11×2 | S5F2 + S6F12 |
| 8 | InventoryDataSend | Buffer C 请求 | — | 请求库存→接收→写入PLC | S6F11 (CEID 502) + S2F42 | S2F41×N |

---

## 四、Buffer C 核心状态机

```
                         ┌──────────────┐
                         │   INIT       │
                         │   (初始化)    │
                         └──────┬───────┘
                                │ PLC 首次 JSON 到达
                                ▼
                         ┌──────────────┐
           ┌─────────────│   ONLINE     │←──── S1F15 (OFFLINE 请求)
           │             │   (正常运行)  │────── S1F16
           │             └──────┬───────┘
           │                    │
           │    ┌───────────────┼───────────────────┐
           │    │               │                   │
           │    ▼               ▼                   ▼
           │  ┌──────┐   ┌──────────┐   ┌──────────────┐
           │  │IDLE  │   │ PAUSED   │   │   ALARM     │
           │  │(空闲) │   │ (暂停)   │   │  (告警中)    │
           │  └──────┘   └──────────┘   └──────────────┘
           │
           │   事件检测循环（每轮 PLC 数据到达时执行）:
           │   ┌───────────────────────────────────────┐
           │   │ if position_sensor 上升沿:            │
           │   │   → Carrier Install 流程 (场景3)       │
           │   │ if position_sensor 下降沿:            │
           │   │   → Carrier Remove 流程 (场景4)       │
           │   │ if alarm_code 从 0→非0:               │
           │   │   → Alarm 上报流程 (场景7)             │
           │   │ if alarm_code 从非0→0:                │
           │   │   → Alarm 清除流程 (场景7)             │
           │   │ if bcr_read_result = FAIL:            │
           │   │   → BCR 失败流程 (场景6)               │
           │   └───────────────────────────────────────┘
```

---

## 五、相关笔记

- [[buffer-c-plc-data-mapping]] — PLC 数据模型与字段定义
- [[buffer-c-mcs-message-spec]] — SVID/CEID/RCMD 定义
- [[buffer-c-mcs-scenario-spec]] — MCS 侧时序参考
- [[buffer-c-secs-message-reference]] — SECS-II 消息速查
- [[buffer-c-project-overview]] — 系统架构

**How to apply:** 每个场景的实现需严格按照此处的三层数据流开发；PLC 通讯层负责 JSON 收发，SECS-II 层负责 MCS 通讯，中间层负责数据映射和事件检测。
