---
name: buffer-c-plc-data-mapping
description: PLC → Buffer C → MCS 数据映射 — 从 SECS-II 需求反向推导的 PLC 数据采集清单
tags: [project/b16-buffer-c]
metadata:
  node_type: document
  type: reference
---

# PLC 数据采集需求映射

> **问题**: 下接多个 PLC，每个 PLC 上报 JSON 如 `{"devicename":"buffer01", "设备状态":"01", ...}`。根据 MCS 的 SECS-II 需求，PLC 侧还需要采集哪些数据？
>
> **方法**: 从 MCS 的 SVID 查询、CEID 事件上报、RCMD 命令执行三个维度，反向推导 PLC 数据需求。

---

## 一、采集维度总览

| 维度           | 数据分类         | 对应 MCS 需求                                |
| ------------ | ------------ | ---------------------------------------- |
| ① 基础标识       | 设备名称、单元编号、类型 | 识别设备身份                                   |
| ② 设备主状态      | 运行模式、服务状态    | SVID 14 (ControlState)、SVID 21 (SCState) |
| ③ Carrier 数据 | 载具有无、ID、位置状态 | SVID 15 (EnhancedCarriers)、CEID 201-204  |
| ④ BCR 数据     | 条形码读取结果      | CEID 501 (CarrierIDRead)                 |
| ⑤ 传感器信号      | 到位、光幕、门状态    | 事件触发的物理基础                                |
| ⑥ 告警数据       | 告警码、告警文本     | SVID 3 (AlarmSet)、S5F1、CEID 401-402      |

---

## 二、每个 Buffer 位置的完整数据模型

### 2.1 基础标识

```json
{
  "devicename": "buffer01",
  "unit_id": 1,
  "unit_type": "STBC"
}
```

| 字段 | 类型 | 说明 |
|------|------|------|
| `devicename` | string | PLC 设备名称，MCS 识别设备身份的关键标识 |
| `unit_id` | int | Buffer 单元编号 (1~N)，对应 SECS-II UnitID |
| `unit_type` | string | `STBC` — 目前项目定位为 STBC (Stock Buffer) |

### 2.2 设备主状态

```json
{
  "device_status": "ONLINE",
  "unit_service_status": "IN_SERVICE",
  "control_state": 5,
  "sc_state": 3,
  "sub_state": "NO_ALARM"
}
```

| 字段 | 可选值 | 映射到 SVID |
|------|--------|------------|
| `device_status` | `ONLINE` / `OFFLINE` / `FAULT` | — |
| `unit_service_status` | `IN_SERVICE` / `OUT_OF_SERVICE` | → CEID 301/302 |
| `control_state` | 1=OFFLINE, 2=GOING_OFFLINE, 3=HOST_OFFLINE, 4=ONLINE_LOCAL, 5=ONLINE_REMOTE | **SVID 14** |
| `sc_state` | 1=INIT, 2=PAUSED, 3=AUTO, 4=PAUSING | **SVID 21** |
| `sub_state` | `NO_ALARM` / `ALARM` | 与 AlarmSet 联动 |

**设备状态"01"改进建议**: 当前 `"设备状态":"01"` 含义不明确，建议拆分为 `device_status` + `service_status` + `control_state` 三个明确字段，直接映射到 SVID。

### 2.3 Carrier 数据（核心）

> **Carrier 是什么？** 在半导体工厂中，Carrier 即**载具**，是装载晶圆（Wafer）的容器，行业标准名称为 **FOUP**（前开式晶圆传送盒）。一个 Carrier 内装有多片晶圆，通过 AGV（自动导引车）或天车在设备之间搬运。
>
> **在你的项目中**，Buffer C 的核心职责就是**跟踪 Carrier 在 Buffer 站点上的完整生命周期**：从放入到位 → BCR 读码识别 → 停留缓存 → 取走离位，每一步都需上报 MCS。
>
> MCS 实时追踪每盒晶圆的位置，所以 Carrier 数据是 **MCS 最关心的核心数据**。Carrier 数据回答的就是这几个问题：
> - "当前位置上有没有 Carrier？" → `carrier_present`
> - "这个 Carrier 叫什么名字？" → `carrier_id`
> - "它现在处于什么阶段？" → `carrier_state`
> - "放在哪个位置？" → `carrier_location`
> - "正在放入/取走中吗？" → `install_in_progress`

```json
{
  "port_exists": true,
  "carrier_present": true,
  "carrier_id": "CARR-12345",
  "carrier_id_read_status": 0,
  "carrier_state": "STORED",
  "carrier_location": "BUFFER01",
  "install_in_progress": false,
  "remove_in_progress": false
}
```

| 字段 | 类型 | 说明 | 对应需求 |
|------|------|------|---------|
| `port_exists` | bool | 该 Port 物理是否存在（8PORT 的 9~16=false） | 区分物理不存在 vs 空闲 |
| `carrier_present` | bool | 是否有 Carrier 在位 | 事件触发前置条件 |
| `carrier_id` | string | BCR 读取的 Carrier ID | **SVID 15** 核心字段 |
| `carrier_id_read_status` | int | 0=OK, 1=NG(失败), 2=UNK(未知) | CEID 501 |
| `carrier_state` | enum | 见下方状态机 | **SVID 15** |
| `carrier_location` | string | 物理位置标识 | SVID 15 |
| `install_in_progress` | bool | 正在放入中 | 防重复触发 |
| `remove_in_progress` | bool | 正在取走中 | 防重复触发 |

**Carrier 状态机**（对应 [[buffer-c-mcs-message-spec]] 定义）：

```
INSTALLED
  ├─ WAIT IN / WAIT OUT / TRANSFERRING
  └─ STORED → COMPLETED / ALTERNATE
```

> **当前 `{"devicename":"buffer01","设备状态":"01"}` 完全缺失 Carrier 数据**，这是 MCS 最关心的核心数据，必须优先补充。

### 2.4 BCR（条形码阅读器）数据

```json
{
  "bcr_status": "IDLE",
  "bcr_read_result": "SUCCESS",
  "barcode_data": "CARR-12345",
  "bcr_error_code": 0
}
```

| 字段                | 可选值                                        | 说明               |
| ----------------- | ------------------------------------------ | ---------------- |
| `bcr_status`      | `IDLE` / `READING` / `COMPLETED` / `ERROR` | BCR 当前状态         |
| `bcr_read_result` | `SUCCESS` / `FAIL` / `TIMEOUT`             | 读取结果             |
| `barcode_data`    | string                                     | 成功时返回 Carrier ID |
| `bcr_error_code`  | int                                        | 失败时返回错误码         |

**触发流程**:
1. Carrier 到位 → `carrier_present=true`
2. BCR 自动触发读取 → `bcr_status=READING`
3. 读码完成 → `bcr_status=COMPLETED`, `barcode_data="CARR-xxx"` 或 `bcr_read_result=FAIL`
4. Buffer C 组装 `CarrierIDRead` 事件 (CEID 501) → 上报 MCS

### 2.5 传感器信号（事件触发基础）

```json
{
  "position_sensor": true,
  "light_curtain": false,
  "door_status": "CLOSED",
  "bcr_trigger": false
}
```

| 字段 | 类型 | 说明 |
|------|------|------|
| `position_sensor` | bool | Carrier 到位传感器，**Carrier 事件的物理触发源** |
| `light_curtain` | bool | 光幕状态（安全互锁） |
| `door_status` | `OPEN` / `CLOSED` | Buffer 门状态（如有） |
| `bcr_trigger` | bool | BCR 触发信号 |

**为什么 Buffer C 需要这些信号？**

| 信号变化 | → Buffer C 动作 |
|---------|----------------|
| `position_sensor: false → true` | → 上报 CarrierInstalled (CEID=203)；PLC 自主触发 BCR 读取 |
| `position_sensor: true → false` | → 上报 CarrierRemoved (CEID=204) |
| `door_status: OPEN` | → 阻止 PAUSE/RESUME 命令，返回 HCACK=2（当前无法执行） |
| `light_curtain: true` | → 触发 Alarm（安全侵入） |

### 2.6 告警数据

```json
{
  "alarm_code": 0,
  "alarm_text": "",
  "unit_alarm": false
}
```

| 字段 | 说明 |
|------|------|
| `alarm_code` | 0=无告警，非 0=告警码，对应 ALID |
| `alarm_text` | 告警描述，对应 ALTX |
| `unit_alarm` | 单元级告警标记，对应 CEID 401/402 |

---

## 三、多个 PLC 场景的处理

### 3.1 硬件规格

**实际配置**: 15 台设备，各配一个 PLC，通过独立 IP 与 Buffer C 连接。

| 设备类型 | 数量 | 每台 Buffer 位置 | Buffer 总数 |
|---------|:----:|:---------------:|:----------:|
| **8PORT** | 11 | 8 | 88 |
| **16PORT** | 4 | 16 | 64 |
| **合计** | **15** | — | **152** |

设备型号对应的 `unit_id` 范围：

```
8PORT PLC:   unit_id = 1 ~ 8
16PORT PLC:  unit_id = 1 ~ 16
```

每个 PLC 固定管理 N 个 Buffer 位置（8 或 16），通过 Modbus TCP 分别连接：

```
PLC-01 (8PORT, 192.168.1.10) ──→ Buffer C   |  unit_id 1~8
PLC-02 (8PORT, 192.168.1.11) ──→ Buffer C   |  unit_id 1~8
...
PLC-11 (8PORT, 192.168.1.20) ──→ Buffer C   |  unit_id 1~8
PLC-12 (16PORT, 192.168.1.21) ──→ Buffer C  |  unit_id 1~16
PLC-13 (16PORT, 192.168.1.22) ──→ Buffer C  |  unit_id 1~16
PLC-14 (16PORT, 192.168.1.23) ──→ Buffer C  |  unit_id 1~16
PLC-15 (16PORT, 192.168.1.24) ──→ Buffer C  |  unit_id 1~16
```

Buffer C 侧维护 IP ↔ PLC 名称的映射表，**JSON 中不需要嵌套 PLC 层**。

### 3.2 统一数据长度（全部 16 条）

**约定：无论 8PORT 还是 16PORT，所有 PLC 每次上报固定 16 条数据。**

| PLC 类型 | 上报长度 | unit_id 范围 | port_exists |
|---------|:-------:|:----------:|:----------:|
| 8PORT | **16 条** | 1~8 = true, 9~16 = false | 区分实际 Port 与空占位 |
| 16PORT | **16 条** | 1~16 = true | 全部有效 |

这样做的好处：**Buffer C 端永远按 16 条解析，不需要判断设备型号**。

#### 8PORT 设备上报示例

```json
[
  {
    "devicename": "buffer01",
    "unit_id": 1,
    "port_exists": true,
    "device_status": "ONLINE",
    "control_state": 5,
    "sc_state": 3,
    "sub_state": "NO_ALARM",
    "carrier_present": true,
    "carrier_id": "CARR-12345",
    "carrier_id_read_status": 0,
    "carrier_state": "STORED",
    "carrier_location": "BUFFER01",
    "install_in_progress": false,
    "remove_in_progress": false,
    "position_sensor": true,
    "bcr_status": "IDLE",
    "bcr_read_result": "SUCCESS",
    "barcode_data": "CARR-12345",
    "alarm_code": 0,
    "alarm_text": "",
    "unit_alarm": false
  },
  ... 2~8 正常数据 ...
  {
    "devicename": "buffer09",
    "unit_id": 9,
    "port_exists": false,           ← 物理不存在
    "carrier_present": false,
    "device_status": "OFFLINE"
  },
  {
    "devicename": "buffer10",
    "unit_id": 10,
    "port_exists": false,           ← 物理不存在
    "carrier_present": false,
    "device_status": "OFFLINE"
  }
  ... 直到 unit_id = 16
]
```

> **Buffer C 职责**: 根据 TCP 连接来源 IP 识别是哪个 PLC，统一接收 16 条；`port_exists=false` 的位置直接跳过，不进入事件检测、不上报 MCS。

### 3.3 按采集频率分组

| 频率 | 数据 | 用途 |
|------|------|------|
| **高频 (轮询 ~100ms)** | `position_sensor`, `carrier_present`, `bcr_trigger`, `alarm_code` | 事件快速响应 |
| **中频 (轮询 ~1s)** | `device_status`, `control_state`, `sc_state`, `carrier_state` | 状态同步 |
| **低频 (变化时上报)** | `carrier_id`, `barcode_data`, `alarm_text` | 仅在事件发生后读取 |

---

## 四、数据格式规范

### 4.1 字段定义总表（固定顺序 + 固定大小）

**所有 PLC 必须按此顺序组装 JSON 字段**，每条 25 个字段，字段名、类型、顺序、最大长度固定不变。

超过最大长度的值应截断，不允许超限发送。

| 序号 | 字段名 | 类型 | 最大字节 | 正常值示例 | `port_exists=false` 默认值 | 对应 MCS 需求 |
|:---:|--------|:----:|:-------:|-----------|:------------------------:|-------------|
| 1 | `devicename` | string | **20** | `"buffer01"` | `"buffer09"` | 设备标识 |
| 2 | `unit_id` | int | 4 | `1` | `9` | 单元编号 |
| 3 | `port_exists` | bool | 1 | `true` | **`false`** | 物理存在标记 |
| 4 | `device_status` | string | **20** | `"ONLINE"` | `"OFFLINE"` | — |
| 5 | `unit_service_status` | string | **20** | `"IN_SERVICE"` | `"OUT_OF_SERVICE"` | CEID 301/302 |
| 6 | `control_state` | int | 4 | `5` | `1` | **SVID 14** |
| 7 | `sc_state` | int | 4 | `3` | `1` | **SVID 21** |
| 8 | `sub_state` | string | **10** | `"NO_ALARM"` | `"NO_ALARM"` | 与 AlarmSet 联动 |
| 9 | `carrier_present` | bool | 1 | `true` | `false` | 事件触发前置条件 |
| 10 | `carrier_id` | string | **32** | `"CARR-12345"` | `""` (空字符串) | **SVID 15** |
| 11 | `carrier_id_read_status` | int | 4 | `0` | `0` | CEID 501 |
| 12 | `carrier_state` | string | **16** | `"STORED"` | `"INSTALLED"` | **SVID 15** |
| 13 | `carrier_location` | string | **20** | `"BUFFER01"` | `""` (空字符串) | SVID 15 |
| 14 | `install_in_progress` | bool | 1 | `false` | `false` | 防重复触发 |
| 15 | `remove_in_progress` | bool | 1 | `false` | `false` | 防重复触发 |
| 16 | `position_sensor` | bool | 1 | `true` | `false` | 事件物理触发源 |
| 17 | `light_curtain` | bool | 1 | `false` | `false` | 安全互锁 |
| 18 | `door_status` | string | **10** | `"CLOSED"` | `"CLOSED"` | 安全互锁 |
| 19 | `bcr_status` | string | **16** | `"IDLE"` | `"IDLE"` | BCR 状态 |
| 20 | `bcr_read_result` | string | **10** | `"SUCCESS"` | `""` (空字符串) | BCR 结果 |
| 21 | `barcode_data` | string | **32** | `"CARR-12345"` | `""` (空字符串) | CEID 501 |
| 22 | `bcr_error_code` | int | 4 | `0` | `0` | BCR 错误码 |
| 23 | `alarm_code` | int | 4 | `0` | `0` | **SVID 3**, S5F1 |
| 24 | `alarm_text` | string | **50** | `""` | `""` (空字符串) | S5F1 ALTX |
| 25 | `unit_alarm` | bool | 1 | `false` | `false` | CEID 401/402 |

**大小约束说明**:
- **string** — 按 UTF-8 字节数计算，超过则截断，不传 `null`
- **int** — 32 位有符号整数 (4 字节)，范围 -2³¹ ~ 2³¹-1
- **bool** — 固定 1 字节，只接受 `true` / `false`

### 4.2 字段取值范围说明

| 序号 | 字段名 | 取值范围 | 值说明 |
|:---:|--------|---------|--------|
| 1 | `devicename` | `"buffer01"` ~ `"buffer16"` | 设备名称，按实际位置编号填充 |
| 2 | `unit_id` | `1` ~ `16` | Port 编号，8PORT 用 1~8，16PORT 用 1~16 |
| 3 | `port_exists` | `true` / `false` | 该 Port 物理是否存在 |
| 4 | `device_status` | `"ONLINE"` / `"OFFLINE"` / `"FAULT"` | 设备在线状态 |
| 5 | `unit_service_status` | `"IN_SERVICE"` / `"OUT_OF_SERVICE"` | 设备服务状态 |
| 6 | `control_state` | `1`=OFFLINE / `2`=GOING_OFFLINE / `3`=HOST_OFFLINE / `4`=ONLINE_LOCAL / `5`=ONLINE_REMOTE | 控制状态，映射 **SVID 14** |
| 7 | `sc_state` | `1`=INIT / `2`=PAUSED / `3`=AUTO / `4`=PAUSING | 系统状态，映射 **SVID 21** |
| 8 | `sub_state` | `"NO_ALARM"` / `"ALARM"` | 告警子状态 |
| 9 | `carrier_present` | `true` / `false` | 是否有 Carrier 在位 |
| 10 | `carrier_id` | 字符串，最大 32 字节 | 如 `"CARR-A0001"`，空值传 `""` |
| 11 | `carrier_id_read_status` | `0`=OK / `1`=NG(失败) / `2`=UNK(未知) | BCR 读取状态 |
| 12 | `carrier_state` | `"INSTALLED"` / `"WAIT IN"` / `"WAIT OUT"` / `"TRANSFERRING"` / `"STORED"` / `"COMPLETED"` / `"ALTERNATE"` | Carrier 状态机 |
| 13 | `carrier_location` | 字符串，最大 20 字节 | 物理位置标识，如 `"BUFFER01"` |
| 14 | `install_in_progress` | `true` / `false` | 正在放入中 |
| 15 | `remove_in_progress` | `true` / `false` | 正在取走中 |
| 16 | `position_sensor` | `true` / `false` | Carrier 到位传感器 |
| 17 | `light_curtain` | `true` / `false` | 光幕状态（安全互锁） |
| 18 | `door_status` | `"OPEN"` / `"CLOSED"` | Buffer 门状态 |
| 19 | `bcr_status` | `"IDLE"` / `"READING"` / `"COMPLETED"` / `"ERROR"` | BCR 当前状态 |
| 20 | `bcr_read_result` | `"SUCCESS"` / `"FAIL"` / `"TIMEOUT"` | BCR 读取结果 |
| 21 | `barcode_data` | 字符串，最大 32 字节 | BCR 读到的条形码数据 |
| 22 | `bcr_error_code` | `0`=无错误，非 `0`=错误码 | BCR 错误码 |
| 23 | `alarm_code` | `0`=无告警，非 `0`=告警码 | 告警编码 |
| 24 | `alarm_text` | 字符串，最大 50 字节 | 告警描述文本 |
| 25 | `unit_alarm` | `true` / `false` | 单元级告警标记 |

#### Carrier 状态机流转

```
INSTALLED（初始）
  │
  ├── WAIT IN / WAIT OUT / TRANSFERRING（过渡中）
  │
  └── STORED（已存储）
        │
        ├── COMPLETED（已完成——可被取走）
        └── ALTERNATE（替代完成）
```

### 4.3 默认值规则

为防止 PLC 内存未初始化或字段缺失，明确定义每个类型在"无数据"时的默认值：

| 数据类型 | 默认值 | 说明 |
|---------|:------:|------|
| string | `""` | 空字符串，不传 `null` |
| int | `0` | 零值 |
| bool | `false` | 布尔假 |
| enum (string) | 取枚举最小安全值 | 如 `"INSTALLED"`、`"NO_ALARM"`、`"IDLE"`、`"CLOSED"` |

**关键约束**:
- ❌ 不允许 `null` — JSON 中任何字段都不传 null
- ❌ 不允许缺少字段 — 每条必须包含全部 25 个字段
- ❌ 不允许改变字段顺序 — Buffer C 可能按序号解析

### 4.4 数据规格汇总

| 规格项 | 值 |
|-------|:--:|
| 每 Port 字段数 | **25 个**（固定顺序） |
| 每 Port 内容最大字节 | ≈ **287 字节**（string 256B + int 24B + bool 7B） |
| 每 PLC 上报条数 | **16 条**（固定长度） |
| 每 PLC 总字段数 | 16 × 25 = **400 个** |
| 每 PLC 内容最大字节 | 16 × 287 ≈ **4 592 字节** |
| 8PORT 有效 Port | `port_exists=true`, unit_id 1~8 |
| 8PORT 空占位 | `port_exists=false`, unit_id 9~16 |
| 16PORT 有效 Port | `port_exists=true`, unit_id 1~16 |
| 不可用值 | `null` ❌ |
| 字段缺少 | ❌ |
| 字段超长截断 | ✅ 超最大字节则截断，不允许超限发送 |

---

## 五、当前 JSON 到建议模型的差距矩阵

| 当前字段 | 问题 | 建议替换/补充 |
|---------|------|-------------|
| `devicename` | ✅ 保留 | 可保留 |
| `设备状态: "01"` | ❌ 含义模糊，无法映射到 SVID | 拆分为 `device_status` + `control_state` + `sc_state` |
| （缺失） | ❌ **缺 Carrier 数据** | 新增 `carrier_present`, `carrier_id`, `carrier_state` 等 |
| （缺失） | ❌ **缺 BCR 数据** | 新增 `bcr_status`, `bcr_read_result`, `barcode_data` |
| （缺失） | ❌ **缺传感器信号** | 新增 `position_sensor`, `door_status` 等 |
| （缺失） | ❌ **缺告警数据** | 新增 `alarm_code`, `alarm_text` |
| （缺失） | ❌ **缺 PLC 级状态** | 新增 `plc_status`, `timestamp` |
| （缺失） | ❌ **缺 unit_id** | 多 buffer 场景必须区分单元 |

---

## 六、实施建议

### 优先级

1. **P0 — 必须立即补充**
   - `carrier_present` + `carrier_id` + `carrier_state` — 无此数据 MCS 无法工作
   - `position_sensor` — Carrier 事件的物理信号源

2. **P1 — 尽快补充**
   - `control_state` + `sc_state` — MCS 主动查询的系统状态
   - `bcr_status` + `barcode_data` — CEID 501 上报需求

3. **P2 — 逐步完善**
   - `alarm_code` + `unit_alarm` — 告警上报
   - `door_status` + `light_curtain` — 安全互锁

### 与 PLC 厂商的对接要点

- **明确状态编码**: 与 PLC 确认每个字段的取值枚举（如 `control_state: 1~5` 的定义）
- **事件脉冲 vs 电平**: 确认 `position_sensor` 的跳变沿类型（上升沿触发 vs 电平保持）
- **BCR 通讯方式**: BCR 是直连 PLC 还是通过独立串口？数据如何汇聚到 PLC JSON 中？
- **多个 PLC 时序**: 各 PLC 时钟是否需要同步？`timestamp` 字段是否有必要统一？

---

## 七、相关笔记

- [[buffer-c-project-overview]] — 系统架构：Buffer C 在 MCS 与 PLC 之间的桥梁角色
- [[buffer-c-mcs-message-spec]] — MCS 协议需求：SVID、CEID、RCMD 定义
- [[buffer-c-mcs-scenario-spec]] — 交互流程：各场景的消息时序
- [[buffer-c-secs-message-reference]] — SECS-II 消息速查

**How to apply:** 将此文档作为 PLC 通讯协议定义的输入端 — PLC 团队按照此清单提供数据，Buffer C 团队按照此映射转换为 SECS-II 消息。
