---
name: buffer-c-mcs-message-spec
description: MCS Inventory-SEM Message Spec 文档核心内容解读
aliases: [mcs-message-spec-summary]
tags: [project/b16-buffer-c]
metadata:
  node_type: memory
  type: reference
  originSessionId: dcac8ea7-d385-47aa-be81-8db76d74d693
---

# MCS Message Spec 核心内容

**文件**: `MCS Inventory-SEM Message SpecV1.0.doc` (38页, V1.0, 2026/05/27)
**用途**: 定义 MCS 与 Buffer C (STBC/Inventory-SEM) 之间的 SECS-II 通讯协议

## 通讯协议
- **协议**: SECS-II (SEMI E5 标准)
- **传输层**: HSMS-SS (SEMI E37.1, 基于 TCP/IP)
- **角色**: MCS = Host, Buffer C = Equipment

## 三大状态模型

### SC State Model（系统状态）
```
INIT → PAUSED ⇄ AUTO (经由 PAUSING)
```
- 1=INIT, 2=PAUSED, 3=AUTO, 4=PAUSING
- 子状态: NO ALARM ⇄ ALARM

### Carrier State Model（载具状态）
```
INSTALLED
  ├─ WAIT IN / WAIT OUT / TRANSFERRING
  └─ STORED → COMPLETED / ALTERNATE
```

### Unit Alarm State Model（设备单元告警）
NO ALARMS ⇄ ALARMS

## 关键数据项
- **SVID 14 (ControlState)**: 1=OFFLINE, 2=Going OFFLINE, 3=Host OFFLINE, 4=ONLINE LOCAL, 5=ONLINE REMOTE
- **SVID 15 (EnhancedCarriers)**: 所有 Carrier 详细信息
- **SVID 21 (SCState)**: 系统状态
- **SVID 29 (EnhancedUnits)**: 所有 Buffer Unit 信息

## 关键 CEID（事件ID）
- **1-3**: ControlState 切换
- **101-107**: SC 状态切换 (AlarmSet/Cleared, Pause/Resume)
- **201-204**: Carrier 事件 (InstallCompleted/RemoveCompleted/Installed/Removed)
- **301-302**: Unit 事件 (InService/OutOfService)
- **401-402**: Unit Alarm 事件
- **501**: CarrierIDRead (BCR 读码结果)
- **502**: InventoryUpdateRequest

## 支持的 SECS-II Streams
- **S1**: Equipment Status (S1F1/F2/F3/F4/F13/F14/F15/F16/F17/F18)
- **S2**: Equipment Control (S2F31/F32/F41/F42/F49/F50)
- **S5**: Exception Reporting (S5F1/F2/F5/F6)
- **S6**: Data Collection (S6F11/F12)
- **S9**: System Errors (S9F1/F3/F5/F7/F9/F11/F13)
- **S10**: Terminal Services (S10F1/F2/F3/F4)

## RCMD 命令列表
- **PAUSE**: 暂停系统
- **RESUME**: 恢复自动运行
- **CarrierDataInstall**: MCS 通知放入 Carrier（参数: CARRIERID, CARRIERLOC）
- **CarrierDataRemove**: MCS 通知取走 Carrier（参数: CARRIERID）
- **InventoryDataSend**: MCS 批量下发 Inventory 数据

**Why:** 这是开发 Buffer C 与 MCS 通讯的完整协议参考
**How to apply:** 实现 SECS-II 协议栈时参照此文档的消息格式；使用 SVID/CEID/RCMD 定义
