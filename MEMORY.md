---
name: b16-buffer-c-moc
description: Buffer C 项目知识地图 — 体系架构、协议参考与交互流程
tags: [project/b16-buffer-c]
metadata:
  node_type: memory
  type: index
  originSessionId: dcac8ea7-d385-47aa-be81-8db76d74d693
---

# Buffer C 项目总览

> 半导体工厂自动化中的中间层软件系统，桥接 MCS（SECS-II）与 PLC（Modbus）。

## 📂 项目笔记

| #   | 笔记                                                   | 说明                        |
| --- | ---------------------------------------------------- | ------------------------- |
| 1   | [[buffer-c-project-overview\|项目概览]]                  | 系统架构、项目角色与核心职责            |
| 2   | [[buffer-c-mcs-message-spec\|MCS Message Spec 解读]]   | 通讯协议核心：状态模型、SVID/CEID、消息流 |
| 3   | [[buffer-c-mcs-scenario-spec\|MCS Scenario Spec 解读]] | 交互时序：初始化、远程命令、事件上报、异常场景   |
| 4   | [[buffer-c-secs-message-reference\|SECS-II 消息速查]]    | 所有需支持的消息列表、方向、HCACK 返回值   |
| 5   | [[buffer-c-plc-data-mapping\|PLC 数据采集映射]]      | MCS 需求→PLC 数据反向推导，完整字段清单   |
| 6   | [[buffer-c-data-flow\|交互数据流]]              | PLC↔Buffer C↔MCS 端到端时序、数据转换与内部逻辑 |
| 7   | [[buffer-c-mcs-data-requirements\|MCS 数据需求清单]]    | Buffer C→MCS 每一条数据：传什么、何时传、数据源 |
| 8   | [[REVIEW-ISSUES\|文档审查问题追踪]]                         | 审查发现的问题及处理状态 |
| 9   | [[2026-07-09-buffer-c-tech-design\|技术设计文档]]           | 完整技术方案：架构、技术栈、数据库、部署 |

## 🧠 项目记忆

> 持久化记忆文件，Claude 跨会话自动加载。

| # | 记忆 | 说明 |
|---|------|------|
| M1 | [[project-identity]] | 项目定位与核心职责 |
| M2 | [[architecture-three-layer]] | 三层架构与数据流向 |
| M3 | [[hardware-config]] | 15台PLC、152 Port 硬件配置 |
| M4 | [[plc-data-contract]] | PLC JSON 数据契约（25字段/16条/不传null） |
| M5 | [[event-detection-pattern]] | 边缘触发+防抖的事件检测模式 |
| M6 | [[secs-query-caching]] | S1F3 查询从缓存回复、不穿透PLC |
| M7 | [[hcack-pattern]] | HCACK=4 先确认后通知的远程命令模式 |
| M8 | [[source-location]] | 源码与 Obsidian 笔记同目录 |
| M9 | [[tech-stack]] | 技术栈: .NET 10 + Secs4Net + NModbusAsync + Blazor + SQLite |
| M10 | [[project-structure]] | 项目结构: 5个src + 4个test + docs |
| M11 | [[frontend-design]] | Blazor Server 前端: 152 Port 实时大屏 + 历史查询 |

## 🔗 架构关系

```
MCS (上游制造控制系统)
  │
  │ SECS-II / HSMS-SS (TCP/IP)
  │
  Buffer C ← 本项目
  │
  │ Modbus
  │
  PLC (下游可编程逻辑控制器)
```

## 🏷️ 标签索引

- `#project/b16-buffer-c` — 所有本项目相关笔记

---

*最后更新: 2026-07-09*
