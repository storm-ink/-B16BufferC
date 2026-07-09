---
name: buffer-c-secs-message-reference
description: SECS-II 消息快速参考卡 — Buffer C 需要支持和处理的所有消息
tags: [project/b16-buffer-c]
metadata:
  node_type: memory
  type: reference
  originSessionId: dcac8ea7-d385-47aa-be81-8db76d74d693
---

# SECS-II 消息快速参考

## 方向标记
- **H→E**: MCS(Host) 发给 Buffer C(Equipment) — 你需要**响应**
- **H←E**: Buffer C 发给 MCS — 你需要**主动发送**
- **Reply**: 需要回复

## 必须支持的消息列表

### Stream 1 - Equipment Status
| 消息    | 方向  | 说明                      | Buffer C 动作                  |
| ----- | --- | ----------------------- | ---------------------------- |
| S1F1  | H→E | Are You There           | 回复 S1F2                      |
| S1F2  | H←E | I'm Here (On Line Data) | 回复 MDLN + SOFTREV            |
| S1F3  | H→E | 查询指定 SVID               | 回复 S1F4 返回对应 SV 值            |
| S1F4  | H←E | 返回查询结果                  | 按请求顺序返回各 SV                  |
| S1F13 | H→E | 建立通讯请求                  | 回复 S1F14(COMMACK)            |
| S1F14 | H←E | 通讯建立确认                  | 回复 COMMACK + (MDLN, SOFTREV) |
| S1F15 | H→E | 请求 OFFLINE              | 回复 S1F16(OFLACK)             |
| S1F16 | H←E | OFFLINE 确认              | 回复 OFLACK                    |
| S1F17 | H→E | 请求 ONLINE               | 回复 S1F18(ONLACK)             |
| S1F18 | H←E | ONLINE 确认               | 回复 ONLACK                    |
| S*F0  | 双向  | 中止事务                    | 仅 Header                     |

### Stream 2 - Equipment Control
| 消息 | 方向 | 说明 | Buffer C 动作 |
|---|---|---|---|
| S2F31 | H→E | 时间同步 | 回复 S2F32(TIACK) |
| S2F32 | H←E | 时间同步确认 | 回复 TIACK |
| S2F41 | H→E | Host 命令 | 解析 RCMD，回复 S2F42(HCACK) |
| S2F42 | H←E | 命令确认 | HCACK=0(已完成)/4(将完成并上报)/其他(错误) |

### Stream 5 - Exception Reporting
| 消息 | 方向 | 说明 | Buffer C 动作 |
|---|---|---|---|
| S5F1 | H←E | **上报告警** | 发送 ALCD+ALID+ALTX |
| S5F2 | H→E | 告警确认 | 回复 ACKC5 |
| S5F5 | H→E | 查询告警列表 | 回复 S5F6 |
| S5F6 | H←E | 返回告警数据 | 返回告警列表 |

### Stream 6 - Data Collection
| 消息 | 方向 | 说明 | Buffer C 动作 |
|---|---|---|---|
| S6F11 | H←E | **上报事件** | 发送 DATAID+CEID+RPTID+数据 |
| S6F12 | H→E | 事件确认 | 回复 ACKC6 |

### Stream 9 - System Errors
| 消息 | 方向 | 说明 | Buffer C 动作 |
|---|---|---|---|
| S9F1 | H←E | 无法识别的设备ID | 发送 MHEAD |
| S9F3 | H←E | 无法识别的 Stream | 发送 MHEAD |
| S9F5 | H←E | 无法识别的 Function | 发送 MHEAD |
| S9F7 | H←E | 非法数据 | 发送 MHEAD |
| S9F9 | H←E | 事务超时 | 发送 SHEAD |
| S9F11 | H←E | 数据过长 | 发送 MHEAD |
| S9F13 | H←E | 会话超时 | 发送 MEXP+EDID |

## 常用 HCACK 返回值
- **0**: 命令已执行完成
- **1**: 命令不存在
- **2**: 当前无法执行
- **3**: 参数无效
- **4**: 已确认，完成时通过事件通知（**最常用**）
- **5**: 拒绝，已请求过

**Why:** 快速查阅 Buffer C 需要实现的每条 SECS-II 消息
**How to apply:** 作为开发 SECS-II 协议栈时的速查表，每实现一条消息就勾掉一条
