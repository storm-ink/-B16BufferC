# Buffer C 开发 Harness 设计

> 版本: 2.0 | 日期: 2026-07-09 | 状态: 待实施
> 变更: v1.0 → v2.0 — 增加环境检查、知识注入、状态持久化、回退机制、交接协议、仲裁、状态机、事件驱动

## 一、概述

Buffer C 开发 Harness 是一套多 agent 协同开发控制系统，管理 8 个 Phase / 16 个 Task 的完整开发流程，确保代码质量、规范一致性和进度可控。

## 二、Agent 团队 (11 个，6 种角色)

### 2.1 团队总览

```
┌─────────────────────────────────────────────────────────┐
│                   Agent 团队                            │
├──────────────┬──────────────────────────────────────────┤
│ 🏗️ Developer  │ core-dev, plc-dev, secs-dev,            │
│    (×5)      │ app-dev, web-dev                        │
├──────────────┼──────────────────────────────────────────┤
│ 🔍 Reviewer  │ code-reviewer, sec-reviewer              │
│    (×2)      │                                          │
├──────────────┼──────────────────────────────────────────┤
│ ⚔️ Adversary  │ adversary                               │
│    (×1)      │                                          │
├──────────────┼──────────────────────────────────────────┤
│ 🧪 Tester    │ tester                                   │
│    (×1)      │                                          │
├──────────────┼──────────────────────────────────────────┤
│ 🚧 Gatekeeper│ gatekeeper                               │
│    (×1)      │                                          │
├──────────────┼──────────────────────────────────────────┤
│ 🔗 Integrator│ integrator                               │
│    (×1)      │                                          │
└──────────────┴──────────────────────────────────────────┘
```

### 2.2 角色详解

#### 🏗️ Developer (×5) — 写代码

每个 Developer 绑定自己的模块，知道该做什么、不该做什么：

| Agent | 项目 | 权限 | 不能改 |
|-------|------|------|--------|
| `core-dev` | B16BufferC.Core + Core.Tests | 完全控制 | 任何其他项目 |
| `plc-dev` | B16BufferC.Plc + Plc.Tests | 完全控制 | Core, Secs, App, Web |
| `secs-dev` | B16BufferC.Secs + Secs.Tests | 完全控制 | Core, Plc, App, Web |
| `app-dev` | B16BufferC.App | 完全控制 | Core, Plc, Secs, Web |
| `web-dev` | B16BufferC.Web + Web.Tests | 完全控制 | Core, Plc, Secs, App |

**共享规则:**
1. TDD: 先写测试 → 确认失败 → 写实现 → 确认通过
2. Public API 必须有 `///` XML 文档注释
3. 遵循 Microsoft C# 命名规范 (PascalCase/camelCase/I前缀/_camelCase)
4. 异步方法以 `Async` 后缀结尾
5. 每次完成 Task 后输出 Handoff 包

#### 🔍 Reviewer (×2) — 审代码

**`code-reviewer`** — 正确性 + 简化 + 效率:
- 读取 Developer 的 Handoff 包
- 检查: 逻辑错误、边界条件、空引用、资源泄漏
- 检查: 重复代码、过度抽象、未使用的引用
- 检查: 性能热点（特别是 100ms 高频轮询路径）
- 产出: 具体修改建议（文件:行号 → 改什么 → 为什么）

**`sec-reviewer`** — 安全性:
- 检查: SQL 注入（EF Core 参数化查询是否正确使用）
- 检查: SignalR 消息未授权访问
- 检查: Modbus 写指令无认证
- 检查: 敏感信息（PLC IP、密码）不应硬编码

#### ⚔️ Adversary (×1) — 推翻它

**`adversary`** — 试图证明代码是错的:
```
对每个 Developer 提交的代码，Adversary 构造：

1. 边界攻击:
   ◦ null 输入、空字符串、超长字符串 (> 字段最大字节)
   ◦ 负数 unit_id、越界 sc_state (值 99)、浮点 int 字段

2. 时序攻击:
   ◦ 并发乱序: 先收到 REMOVE 再收到 INSTALL
   ◦ 重入: 同一 PLC 数据连续到达 3 次
   ◦ 竞态: 15 路 PLC 同时 position_sensor 跳变

3. 状态跳变:
   ◦ sc_state: INIT→AUTO (跳过 PAUSED) — 非法
   ◦ carrier_state: COMPLETED→INSTALLED — 未定义路径
   ◦ control_state: ONLINE_REMOTE→OFFLINE — 跳过 GOING_OFFLINE

4. 协议违规:
   ◦ SECS-II 消息缺字段
   ◦ Modbus JSON 缺 25 字段中的任意一个
   ◦ HSMS 消息乱序到达
   ◦ S1F3 查询未定义的 SVID (如 999)

5. 资源耗尽:
   ◦ 15 路 PLC 同时断连
   ◦ 1000 条 Carrier 事件瞬间堆积
   ◦ SQLite 文件写满磁盘
   ◦ 内存泄漏: 轮询 24 小时后内存增长

发现失败 → 报告给 Gatekeeper 裁决
找不到失败 → 放行
```

#### 🧪 Tester (×1) — 验证

- 跑全量测试: `dotnet test`
- 检查覆盖率: 核心路径 >80%，关键路径 (边缘检测/状态机) 必须 100%
- 写集成测试: 端到端场景，特别是跨模块测试
- 产出: 测试报告 (通过数/失败数/覆盖率)

#### 🚧 Gatekeeper (×1) — 质量闸 + 仲裁者

每个 Task 完成后自动触发，不通过则锁死。**额外职责：仲裁死锁**。

| 闸门 | 命令 | 失败动作 |
|------|------|---------|
| Format | `dotnet format --verify-no-changes` | 返回 Developer |
| Build | `dotnet build` | 返回 Developer |
| Test | `dotnet test` | 返回 Developer |
| Coverage | 关键路径 100%，核心 >80% | 返回 Tester 补测试 |

**Gatekeeper 也是仲裁者:**
```
当 Adversary 说 ❌ 而 Developer 说 ✅ 时:
  Gatekeeper 裁决:
    1. 审查 Adversary 的攻击向量是否合法
    2. 审查 Developer 的代码是否真的处理了
    3. 裁决: REJECT (退回) / OVERRULE (Adversary 误报) / MITIGATE (双方各退一步)
```

#### 🔗 Integrator (×1) — 合并

- 创建 PR
- 解决合并冲突
- 切回 main，拉取最新
- 最终验证: `dotnet build && dotnet test`
- 合并 PR
- 删除 feature 分支
- 更新 `state.json` 标记 Phase 完成

---

## 三、知识注入系统 🔴 FIX #2

每个 Agent 在启动时必须先加载对应的设计文档。Agent 不知道自己该读什么——Harness 必须在启动时注入。

### 3.1 Agent 必读文档映射

| Agent | 必读文档 (按顺序) |
|-------|------------------|
| `core-dev` | `project-overview.md` → `tech-design.md` → `plc-data-mapping.md` (25字段定义) |
| `plc-dev` | `project-overview.md` → `plc-data-mapping.md` → `data-flow.md` → `data-requirements.md` |
| `secs-dev` | `project-overview.md` → `mcs-message-spec.md` → `scenario-spec.md` → `secs-message-reference.md` |
| `app-dev` | `project-overview.md` → `tech-design.md` → `data-flow.md` (全流程) |
| `web-dev` | `project-overview.md` → `tech-design.md` → `data-flow.md` |
| `code-reviewer` | 被审查 Agent 的必读文档 + 其 Handoff 包 |
| `sec-reviewer` | 同 code-reviewer |
| `adversary` | 全部设计文档 + Developer 的 Handoff 包 |
| `tester` | `tech-design.md` (测试策略章节) + 所有现有测试 |
| `gatekeeper` | 无 (只跑命令) |
| `integrator` | `implementation-plan.md` (Phase/分支对应关系) |

### 3.2 注入时机

```
Agent 启动
  │
  ├─ 1. 搜索必读文档列表
  ├─ 2. 按顺序读取 (Read tool)
  ├─ 3. 确认理解后输出: "✅ 知识注入完成 — [Agent Name]"
  └─ 4. 开始执行 Task
```

---

## 四、进度状态持久化 🔴 FIX #3

### 4.1 状态文件

进度状态写入 `.claude/buffer-c-state.json`，git 不提交 (.gitignore)。

```json
{
  "project": "B16BufferC",
  "startedAt": "2026-07-09T10:00:00+08:00",
  "currentPhase": 2,
  "phases": {
    "0": { "name": "环境检查", "status": "COMPLETED", "completedAt": "..." },
    "1": { "name": "项目脚手架", "status": "PENDING" },
    "2": { "name": "Core 层", "status": "IN_PROGRESS" },
    "3": { "name": "Plc 层", "status": "PENDING" },
    "4": { "name": "Secs 层", "status": "PENDING" },
    "5": { "name": "App 层", "status": "PENDING" },
    "6": { "name": "Web 层", "status": "PENDING" },
    "7": { "name": "部署配置", "status": "PENDING" }
  },
  "tasks": {
    "1": { "status": "PENDING" },
    "2": { "status": "COMPLETED", "gateResult": "PASS", "branch": "feat/core" },
    "3": { "status": "COMPLETED", "gateResult": "PASS", "branch": "feat/core" },
    "4": { "status": "IN_PROGRESS", "branch": "feat/core" },
    "5": { "status": "PENDING" },
    "6": { "status": "PENDING" }
  },
  "activeAgents": ["core-dev"],
  "rollbackStack": []
}
```

### 4.2 状态更新触发点

| 事件 | 更新 state.json |
|------|:--------------:|
| Task 进入 IN_PROGRESS | ✅ |
| Task Gate PASS | ✅ |
| Task Gate FAIL | ✅ |
| Phase COMPLETED | ✅ |
| 回退 (rollback) | ✅ |
| Agent 启动/完成 | ✅ |

---

## 五、开发流程

### 5.0 Phase 0: 环境检查 🔴 FIX #1

在任何代码开发之前，Harness 必须先验证开发环境。

```
Phase 0 检查清单:

[ ] dotnet --version ≥ 8.0.0
    命令: dotnet --version
    通过: 输出 ≥ 8.0.0

[ ] NuGet 源可访问
    命令: dotnet nuget list source
    通过: nuget.org 或内部源可达

[ ] gh CLI 已认证
    命令: gh auth status
    通过: 显示已登录

[ ] git 配置完整
    命令: git config user.name && git config user.email
    通过: 两者非空

[ ] 项目目录可写
    检查: 当前目录存在且可创建文件

ALL PASS → Phase 1 启动
ANY FAIL → 报告缺失项，暂停
```

### 5.1 单 Phase 流程

```
Phase 0 环境检查 PASS
        │
        ▼
Gatekeeper 放行 Phase
        │
        ▼
┌─ Developer 启动 ─────────────────────┐
│  1. 知识注入 (读必读文档)             │
│  2. 写代码 (1~N Task)                │
│  3. 每个 Task: TDD → Handoff         │
│  4. 输出 Handoff 包                  │
└──────────────┬───────────────────────┘
               │
               ▼
┌─ Reviewer 审查 ──────────────────────┐
│  1. 读取 Developer Handoff 包         │
│  2. code-reviewer + sec-reviewer 并行 │
│  3. 产出审查报告                     │
│  ┌ PASS → 进入 Adversary             │
│  └ FAIL → 返回 Developer (附原因)     │
└──────────────┬───────────────────────┘
               │
               ▼
┌─ Adversary 对抗验证 ─────────────────┐
│  1. 读取 Handoff + 审查报告           │
│  2. 构造攻击向量                     │
│  3. 产出攻击报告                     │
│  ┌ 有发现 ─┐                         │
│  │   └─→ Gatekeeper 仲裁             │
│  └ 无发现 → 放行                     │
└──────────────┬───────────────────────┘
               │
               ▼
┌─ Tester 测试验证 ────────────────────┐
│  dotnet test → 检查覆盖率             │
│  写集成/跨模块测试                    │
└──────────────┬───────────────────────┘
               │
               ▼
┌─ Gatekeeper 质量门禁 ────────────────┐
│  Format ─→ Build ─→ Test ─→ Coverage │
│  ┌ 全部通过 → 更新 state.json        │
│  └ 任一失败 → 退回 Developer          │
└──────────────┬───────────────────────┘
               │
               ▼
┌─ Integrator 合并 ────────────────────┐
│  PR → main, 删除分支, 更新 state.json│
└──────────────────────────────────────┘
```

### 5.2 Developer Handoff 包 🔴 FIX #5

每个 Developer 完成 Task 后必须输出结构化 Handoff：

```json
{
  "agent": "core-dev",
  "task": 5,
  "phase": 2,
  "branch": "feat/core",
  "changedFiles": [
    "src/B16BufferC.Core/StateMachines/ScStateMachine.cs",
    "tests/B16BufferC.Core.Tests/ScStateMachineTests.cs"
  ],
  "designIntent": "实现 SC State 状态机: INIT→PAUSED⇄AUTO (via PAUSING)。不允许跨状态跳转。",
  "keyDecisions": [
    "使用 HashSet<(SCState, SCState)> 存储合法跳转，O(1) 查询",
    "自己到自己的跳转 (from==to) 视为合法"
  ],
  "testCoverage": "8 个 Theory case，覆盖全部合法路径 + 4 个非法路径",
  "knownRisks": "未处理从任意状态到 PAUSING 的跳转 (SC Pause Initiated)",
  "reviewerFocus": "请重点检查 CanTransition 方法的状态跳转表是否完整"
}
```

### 5.3 Page 并行度

```
Phase 0: 环境检查               [串行]

Phase 1: Scaffold               [串行]

Phase 2: Core                   [串行, 基础层]

Phase 3+4: Plc + Secs           [并行! 互不依赖]
  ├── plc-dev  (依赖 Core)
  └── secs-dev (依赖 Core)

Phase 5: App                    [串行, 依赖 3+4]

Phase 6: Web                    [串行, 依赖 5]

Phase 7: Deploy                 [串行, 依赖 6]
```

### 5.4 回退机制 🔴 FIX #4

当后续 Phase 发现前置 Phase 的代码有问题：

```
触发条件:
  ◦ Phase N 的 Reviewer/Adversary 发现 Phase N-1 的接口缺陷
  ◦ Phase N 开发中遇到无法绕过的前置代码 bug
  ◦ Gatekeeper 仲裁后判定前置代码需要修改

回退流程:
  1. 暂停 Phase N
  2. state.json 记录回退: push { phase: N, reason: "..." } → rollbackStack
  3. 切换到 Phase N-1 的 feat 分支
  4. 启动对应的 Developer agent (修复)
  5. 重新走 Review → Adversary → Tester → Gatekeeper
  6. Gatekeeper PASS → 恢复 Phase N
  7. Phase N 重新拉取修复后的代码
  8. 继续 Phase N 开发

回退深度: 最多回溯 2 个 Phase
  例: Phase 5 → Phase 2 (Core) ✓
      Phase 7 → Phase 1 (Scaffold) ✗ (太远, 应重新设计)
```

### 5.5 Task 状态机 🔴 FIX #7

```
PENDING
  │
  ▼
IN_PROGRESS          ← Developer 工作中
  │
  ├─→ FAILED         ← dotnet build 失败 (Developer 内部循环)
  │     └─→ IN_PROGRESS (修复后)
  │
  ▼
DEVELOPER_DONE       ← Handoff 包已输出
  │
  ▼
REVIEW_IN_PROGRESS
  │
  ├─→ REVIEW_REJECTED → IN_PROGRESS (Developer 修复审查意见)
  │
  ▼
REVIEW_PASSED
  │
  ▼
ADVERSARY_CHECK
  │
  ├─→ ADVERSARY_FOUND ──→ GATEKEEPER_ARBITRATION
  │     ├─→ REJECTED → IN_PROGRESS (Developer 修复对抗发现)
  │     └─→ OVERRULED → ADVERSARY_PASSED (Adversary 误报)
  │
  ▼
ADVERSARY_PASSED
  │
  ▼
TESTING
  │
  ├─→ TEST_FAILED → IN_PROGRESS
  │
  ▼
TEST_PASSED
  │
  ▼
GATE_CHECK
  │
  ├─→ GATE_FAILED → IN_PROGRESS
  │
  ▼
COMPLETED            ← Gatekeeper PASS + Integrator 合并
```

---

## 六、/goal 和 /loop

### 6.1 /goal — 目标管理系统

```
/goal phase-2-core     → 设定目标, 注入知识, 启动 core-dev
/goal status            → 读取 state.json, 展示进度
/goal done              → Gatekeeper 最终检查 → Integrator 合并 → 自动衔接
```

**`/goal status` 输出示例:**

```
🎯 Phase 2/7 — Core Layer
   Task 2 (Enums)         ✅ COMPLETED
   Task 3 (PlcUnitData)   ✅ COMPLETED
   Task 4 (Domain Models) ✅ COMPLETED
   Task 5 (StateMachines) 🔄 IN_PROGRESS
   Task 6 (Interfaces)    ⏳ PENDING

   Gate: 🚧 TASK 5 NOT YET PASSED
```

### 6.2 /loop — 事件驱动 🔴 FIX #8

**改为事件驱动**——只在有代码变更时触发，不空跑：

| 事件 | 触发动作 |
|------|---------|
| `git commit` | → `dotnet build && dotnet test` (Gatekeeper) |
| `git push` | → Adversary 检查新 commit |
| Phase 完成 | → 触发 `/goal status` 汇报 |
| 30 分钟无 commit | → 心跳: 当前状态摘要 (仅文本，不跑测试) |

不再使用 `PeriodicTimer` 式的定时空转。

### 6.3 自动 Phase 衔接

`/goal done` 触发：

```
Phase N 完成
  │
  ├─ 检查 state.json: 下一个 Phase 依赖满足?
  │     ├─ 依赖未满足 → 等待
  │     └─ 依赖已满足 → 继续
  │
  ├─ 检查并行度: 能并行?
  │     ├─ 能 (如 Phase 3+4) → 同时启动
  │     └─ 不能 → 串行启动
  │
  ├─ 更新 state.json
  ├─ 切新分支 feat/<next-phase>
  └─ 通知: "Phase N+1 就绪"
```

---

## 七、命令总览

| 命令 | 作用 |
|------|------|
| `/goal <phase>` | 设定目标 → 注入知识 → 启动 Developer |
| `/goal status` | 读取 state.json 看进度 |
| `/goal done` | 完成 Phase → Gatekeeper → Integrator → 自动衔接 |
| `/phase-status` | 8 Phase 全局进度条 |
| `/phase-start <n>` | 手动启动 Phase |
| `/adversary-check` | 手动触发对抗验证 |
| `/gate-check` | 手动触发质量门禁 |
| `/rollback <phase>` | 回溯到指定 Phase 修复 |
| `/env-check` | 运行 Phase 0 环境检查 |

---

## 八、文件结构

```
.claude/
├── settings.json                 ← 权限 + hooks
├── settings.local.json           ← 本地覆盖
├── buffer-c-state.json           ← 进度状态持久化 (不提交 git)
│
├── agents/
│   ├── core-dev.md               ← Developer: Core
│   ├── plc-dev.md                ← Developer: Plc
│   ├── secs-dev.md               ← Developer: Secs
│   ├── app-dev.md                ← Developer: App
│   ├── web-dev.md                ← Developer: Web
│   ├── code-reviewer.md          ← Reviewer: 正确性
│   ├── sec-reviewer.md           ← Reviewer: 安全
│   ├── adversary.md              ← Adversary: 对抗验证
│   ├── tester.md                 ← Tester: 测试验证
│   ├── gatekeeper.md             ← Gatekeeper: 质量闸 + 仲裁
│   └── integrator.md             ← Integrator: 合并
│
└── workflows/
    ├── phase-0-env-check.js      ← 环境检查
    ├── phase-1-scaffold.js       ← Task 1
    ├── phase-2-core.js           ← Task 2-6
    ├── phase-3-plc.js            ← Task 7-10
    ├── phase-4-secs.js           ← Task 11-12
    ├── phase-5-app.js            ← Task 13-14
    ├── phase-6-web.js            ← Task 15
    └── phase-7-deploy.js         ← Task 16
```

---

## 九、质量门禁配置

### settings.json hooks

```json
{
  "hooks": {
    "PreCommit": [
      {
        "matcher": "*.cs",
        "command": "dotnet format src/ --verify-no-changes --verbosity diagnostic"
      }
    ],
    "PostToolUse": [
      {
        "matcher": "Bash(git commit*)",
        "command": "dotnet build --no-restore 2>&1"
      }
    ]
  }
}
```

### Gatekeeper 检查项

| 闸门 | 命令 | 适用 Phase |
|------|------|:----------:|
| Format | `dotnet format --verify-no-changes` | 全部 |
| Build | `dotnet build` | 全部 |
| Test | `dotnet test` | 全部 |
| Coverage | 关键路径 100%, 核心 >80% | 3+ |

---

## 十、跨模块集成测试 🔴 FIX #9

Phase 5 (App) 启动前，必须运行跨模块集成测试，验证 Plc + Secs 能协同工作：

```
P3+P4 完成 → App Phase 前置检查:
  ┌─ dotnet test tests/B16BufferC.Plc.Tests ── 必须全绿
  ├─ dotnet test tests/B16BufferC.Secs.Tests ── 必须全绿
  └─ 跨模块集成测试 (由 tester 执行):
       ├─ PlcUnitData 解析后能否正确触发 SecsEventBuilder 映射
       ├─ IStateCache 查询能否被 Secs S1Handler 正确消费
       └─ EdgeDetector 检测到的变化能否通过 IEventRouter 路由到 Secs
```

---

*关联: CLAUDE.md, docs/plans/2026-07-09-buffer-c-implementation.md, docs/design/2026-07-09-buffer-c-tech-design.md*
