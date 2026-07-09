---
name: buffer-c-mcs-scenario-spec
description: MCS Inventory-SEM Scenario Spec 文档核心交互流程解读
aliases: [mcs-scenario-spec-summary]
tags: [project/b16-buffer-c]
metadata:
  node_type: memory
  type: reference
  originSessionId: dcac8ea7-d385-47aa-be81-8db76d74d693
---

# MCS Scenario Spec 核心流程

**文件**: `MCS Inventory-SEM Scenario SpecV1.0.doc` (17页, V1.0, 2026/05/27)
**用途**: 定义 MCS 与 Buffer C 在各种场景下的消息交互时序

## 1. 初始化流程

### OFFLINE → ONLINE
1. MCS 发送 S1F13（建立通讯）→ Buffer C 回复 S1F14(COMMACK)
2. 重复直到 COMMACK=0
3. MCS 发送 S1F17（请求ONLINE）→ Buffer C 回复 S1F18(ONLACK)
4. MCS 发送 S1F1(AreYouThere) → Buffer C 回复 S1F2(IamHere)
5. MCS 发送 S2F31（时间同步）
6. MCS 发送 S1F3（查询 SCState=21 等状态）
7. 如果 SCState=AUTO: MCS 先 PAUSE 再 RESUME（触发状态刷新）
8. MCS 查询全部状态（ControlState=14, EnhancedCarriers=15, EnhancedUnits=29, AlarmSet=3）
9. 流程完成

### ONLINE → OFFLINE
1. MCS 发送 S1F15 → Buffer C 回复 S1F16
2. Buffer C 主动上报 S6F11(Offline=1)

### OFFLINE → ONLINEREMOTE (由CIM触发)
- 类似 ONLINE 流程，但由 CIM 端先触发 Offline 再 OnlineRemote

## 2. 远程命令流程

### PAUSE
MCS → S2F41(PAUSE) → Buffer C → S2F42(HCACK=0/4) → S6F11(SCPauseInitiated=107) → S6F11(SCPauseCompleted=105)

### RESUME
MCS → S2F41(RESUME) → Buffer C → S2F42(HCACK=0/4) → S6F11(SCAutoCompleted=103)

### CarrierDataInstall
MCS → S2F41(CarrierDataInstall, {CARRIERID, CARRIERLOC}) → Buffer C → S2F42 → S6F11(CarrierInstallCompleted=201)

### CarrierDataRemove
MCS → S2F41(CarrierDataRemove, {CARRIERID}) → Buffer C → S2F42 → S6F11(CarrierRemoveCompleted=202)

### InventoryDataSend
1. Buffer C 先上报 S6F11(InventoryUpdateRequest=502) 请求数据
2. MCS 多次发送 S2F41(InventoryDataSend, {多个CARRIERID+CARRIERLOC})
3. 每次 Buffer C 回复 S2F42

## 3. Buffer C 主动上报事件

### Unit 事件
- **UnitInService(301)**: Buffer C → S6F11 → MCS
- **UnitOutOfService(302)**: Buffer C → S6F11 → MCS

### Carrier 事件
- **CarrierInstalled(204)**: AGV 自动放 Carrier 到 Buffer 时上报
- **CarrierRemoved(203)**: AGV 自动从 Buffer 取走 Carrier 时上报
- **CarrierInstallCompleted(201)**: 手动放 Carrier（含 BCR NG/UNK carrier）
- **CarrierRemoveCompleted(202)**: 手动取走 Carrier

## 4. 异常场景

### BCR 读码失败
1. Buffer C → S6F11(CarrierIDRead=501, IDReadStatus=1, CarrierID=UNK-xxx)
2. Buffer C → S6F11(CarrierInstallCompleted=201)

### 告警流程
1. Buffer C → S5F1(Alarm Report) → MCS → S5F2(ACK)
2. Buffer C → S6F11(AlarmSet=102)
3. Buffer C → S6F11(UnitAlarmSet=402, 带具体 UnitID)
4. 清除时反向: UnitAlarmCleared(401) → AlarmCleared(101)

**Why:** 这是开发 Buffer C 交互逻辑的时序参考
**How to apply:** 每个场景的实现需严格按照此处定义的消息顺序；注意 Buffer C 主动上报和被动响应的不同模式
