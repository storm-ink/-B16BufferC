---
name: buffer-c-project-overview
description: Buffer C 软件项目背景与系统架构
tags: [project/b16-buffer-c]
metadata:
  node_type: memory
  type: project
  originSessionId: dcac8ea7-d385-47aa-be81-8db76d74d693
---

# Buffer C 软件项目

## 系统定位
Buffer C 是一个中间层软件系统，在半导体工厂自动化架构中处于以下位置：

```
MCS (上游制造控制系统)
  │
  │ SECS-II / HSMS-SS (TCP/IP)
  │
Buffer C (本项目)  ← 文档中称为 STBC / Inventory-SEM
  │
  │ Modbus 通讯
  │
PLC (下游可编程逻辑控制器)
```

## 核心职责
- 向上：作为 SECS-II Equipment 端，响应 MCS 的查询和命令，主动上报事件
- 向下：通过 Modbus 与 PLC 通讯，接收物理设备信号，下发控制指令
- 转换：将 PLC 的物理事件（Carrier 到位、BCR 读取、告警等）转换为 SECS-II 消息；将 MCS 命令转换为 PLC 指令

## 项目目录
- 主目录：`C:\Users\Sineva_CL\Desktop\B16`
- MCS 上游规格文件：
  - `MCS Inventory-SEM Message SpecV1.0.doc` (38页，消息协议规格)
  - `MCS Inventory-SEM Scenario SpecV1.0.doc` (17页，场景交互规格)

## 硬件配置
| 设备类型 | 数量 | 每台 Port 数 | 合计 Port |
|---------|:----:|:----------:|:--------:|
| 8PORT | 11 | 8 | 88 |
| 16PORT | 4 | 16 | 64 |
| **总计** | **15** | — | **152** |

每台设备配备一个 PLC，通过 Modbus TCP（独立 IP）与 Buffer C 通讯。

**Why:** 用户自我介绍项目角色，需要理解上游 MCS 发来的 spec 文档
**How to apply:** 所有开发工作需同时考虑 SECS-II 层（对上）和 Modbus 层（对下）的双向转换
