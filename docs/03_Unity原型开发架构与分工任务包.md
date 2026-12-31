# Unity 原型开发架构与三方分工任务包（策划 / Codex / Gemini）

> **协作模式**：  
> - **主策与架构（我）**：出创意、定规则与帧数据、维护 GDD、审查实现偏差、验收手感。  
> - **Codex（复杂逻辑执行）**：负责 Unity C# 核心战斗架构、状态机、帧数据驱动判定、醉意耦合系统、Boss Utility AI、单元测试/控制台调试器。  
> - **Gemini（前端 / UI / 交互可视化）**：负责极简水墨酒意 HUD、菜单/结算出场、以及可直接在浏览器打开玩的 **「战斗数值与手感/HUD 交互原型网页」**（用来先低成本验证醉意四档视觉反馈、HUD 读信息效率、危招提示和出招状态流转！）。

---

## 一、Unity 工程推荐目录（URP）

```text
Assets/
├── _Project/
│   ├── Art/                    # 模型、贴图、材质、Decal（酒渍/尘土）
│   ├── Audio/                  # SFX / 人声起哄 / 梆子危招提示
│   ├── Data/
│   │   ├── Attacks/            # AttackDataSO（武松 & 蒋门神所有招式帧数据）
│   │   ├── Config/             # DrunkConfigSO、CombatTuningSO
│   │   └── Arena/              # 阶段配置、环境交互物配置
│   ├── Prefabs/                # Player、Boss_Jiang、DestructibleVat、StoolProp
│   ├── Scenes/
│   │   └── 03_KuaiHuoLin_Greybox.unity
│   ├── Scripts/
│   │   ├── Combat/             # Hitbox, Hurtbox, DamageInfo, Hitstop, InputBuffer
│   │   ├── Player/             # PlayerStateMachine, PlayerStates/*, DrunkSystem, CourageSystem
│   │   ├── Boss/               # JiangBrain, BossStateMachine, SuspicionMemory, BossMoves/*
│   │   ├── Environment/        # DestructibleProp, WetZone, ThrowableProp
│   │   ├── Camera/             # LockOnCameraRig, CameraImpulseBridge
│   │   └── UI/                 # CombatHudViewModel, HudPresenter（与逻辑解耦）
│   └── Tests/                  # EditMode 数值/状态转换测试
```

> **解耦铁律**：所有战斗逻辑层**严禁直接引用 UI 组件**，统一通过 C# `event` 或轻量 `CombatSnapshot`（只读结构体）向外广播，方便 Codex 与 Gemini 并行施工！

---

## 二、核心类职责与接口约定

| 类 / 接口 | 职责 | 关键字段 / 方法 |
| :--- | :--- | :--- |
| `AttackDataSO` (`ScriptableObject`) | 描述单招完整帧数据 | `id`, `startupFrames`, `activeFrames`, `recoveryFrames`, `cancelWindowFrame`, `damage`, `postureDamage`, `courageDelta`, `drunkDelta`, `isUnblockable`, `isParryable`, `hitstopFrames`, `knockbackDistance`, `hasLowPoise` |
| `DrunkSystem` | 四档醉意状态机 + 痛觉钝化队列 | `CurrentDrunk (0~100)`, `CurrentTier`, `AddDrunk(float)`, `ConsumeDrunk(float)`, `ApplyIncomingDamage(float)`, `Tick(float dt)`, `OnHiccupTriggered`, `OnTierChanged` |
| `PostureSystem` | 只狼式架势槽 | `Current`, `Max`, `AddPosture(float)`, `TickDecay(float dt)`, `ResetAfterBreak()`, `OnPostureBroken` |
| `CourageSystem` | 黑猴式胆气槽 | `Current (0~300)`, `FilledSlots (0~3)`, `Add(float)`, `TrySpend(float)` |
| `InputBuffer` | 9f（150ms）输入缓冲队列 | `Push(PlayerCommand)`, `TryConsume(Predicate<PlayerCommand>, out PlayerCommand)`, `Tick(float dt)` |
| `PlayerStateMachine` | 严格按优先级驱动玩家 10 个状态 | `FixedUpdate`（固定 60Hz Tick）推进帧计数；禁止散落 `Update` 写战斗状态 |
| `HitboxController` | 按帧开关的精确碰撞箱 | 仅在 `[startup, startup+active)` 开启，单次挥击通过 `HashSet<int> _hitTargets` 去重 |
| `BossBrain` (蒋门神) | 阶段管理 + 权重选招 + 警惕记忆 | `CurrentPhase (1~3)`, `Suspicion (0~1)`, `NotifyPlayerFeintSuccess()`, `PickNextAttack(BossContext)` |
| `CombatSnapshot` (struct) | 只读 HUD 数据包 | `playerHp`, `pendingBleed`, `playerPosture`, `courage`, `drunk`, `drunkTier`, `gourdCharges`, `bossName`, `bossHp`, `bossPosture`, `bossPhase`, `unblockableWarning` |

---

## 三、AttackDataSO 数值示例（给 Codex 直接做模板）

```json
[
  {
    "id": "wusong_light_1",
    "displayName": "探马直拳",
    "startupFrames": 7,
    "activeFrames": 4,
    "recoveryFrames": 11,
    "cancelWindowFrame": 14,
    "damage": 18,
    "postureDamage": 10,
    "courageDelta": 8,
    "drunkDelta": 0,
    "isParryable": true,
    "isUnblockable": false,
    "hitstopFrames": 3,
    "knockbackDistance": 0.4,
    "hasLowPoise": false
  },
  {
    "id": "wusong_yuanyangjiao",
    "displayName": "玉环步·鸳鸯脚",
    "startupFrames": 12,
    "activeFrames": 9,
    "recoveryFrames": 20,
    "cancelWindowFrame": 38,
    "damage": 170,
    "postureDamage": 52,
    "courageDelta": -200,
    "drunkDelta": -20,
    "isParryable": false,
    "isUnblockable": true,
    "hitstopFrames": 10,
    "knockbackDistance": 5.5,
    "hasLowPoise": true
  }
]
```

---

## 四、给 Codex 的执行任务包（核心逻辑分批投喂）

建议按 **3 个小包** 投给 Codex，每包都能独立跑测试、不炸上下文：

### Codex 包 1：纯 C# 核心数值与帧状态机底座（可先无 Unity 引擎或 EditMode 测试）
> **Prompt 摘要**：依据 `02_第三回_快活林_原型设计规格书.md` 实现 `DrunkSystem`（四档倍率 + 烂醉 30% 痛觉钝化缓扣队列且不致死 + 满 100 触发 48f 打嗝回落至 85）、`PostureSystem`、`CourageSystem`、`InputBuffer`（9f/150ms），并编写完整单元测试覆盖：
> - 醉意跨越 `24/25`, `59/60`, `84/85`, `100` 边界；
> - 酣畅甜区（60~84）胆气 ×1.25；
> - 识破与鸳鸯脚消耗 20 醉意不会跌破 0；
> - 烂醉缓扣最低保留 `1 HP`。

### Codex 包 2：Unity 灰盒玩家 FSM + 帧数据 Hitbox + Hitstop
> **Prompt 摘要**：使用固定 `60Hz` 步进（`Time.fixedDeltaTime = 1/60f`）搭建 `PlayerStateMachine`（10 状态严格优先级）、`AttackDataSO`、帧驱动 `HitboxController`（单招去重防多段误伤）、`HitstopController`（局部 timeScale 或冻结 Tick）。先用胶囊体 + 红/绿 Debug Box 可视化前摇/判定/后摇，跑通：轻1~4、重击、切手重、弹反(10f)、醉步(11f/13f)、佯醉→识破→派生鸳鸯脚、饮酒、抄凳/投掷。

### Codex 包 3：蒋门神 P1~P3 Boss AI + 竞技场交互
> **Prompt 摘要**：实现 `BossBrain`（P1/P2/P3 状态切换、招式表驱动、`suspicion` 警惕记忆），以及 `DestructibleProp`（大酒缸爆开生成半径 `3m` 持续 `12s` 的 `WetZone`，使敌方额外吃 `+18` 架势伤害）、立柱撞击自我晕眩 `42f`。通过 `CombatSnapshot` 事件每秒 60 次或脏标记向 UI 广播，零耦合 UI 代码。

---

## 五、给 Gemini 的执行任务包（前端 UI / 视觉原型）

Gemini 非常适合快速把“冷冰冰的 GDD 数值”变成**有北宋市井味儿的可视化交互页面**和 **游戏内 UI 资产/规范**：

### Gemini 包 1：可交互「快活林 HUD & 醉意视觉原型」（HTML/CSS/JS 单页）
> **Prompt 摘要**：依据 `02_第三回_快活林_原型设计规格书.md` 第六节，设计一个**电影感北宋水墨风战斗 HUD 交互原型**（暖金 `#E2A458` / 油泥灰 `#4F5356` / 朱红 `#A63429` / 素麻 `#D9D0BE`）。要求包含：
> - 左下角：粗墨气血条（支持显示暗红抖动缓扣虚影段）+ 3 颗胆气珠（≥2 档呼吸脉冲）+ **竖式酒葫芦液面指示器**（随醉意 `0~100` 实时变色并驱动屏边暖金/暗红氛围滤镜）；
> - 中下方：只狼式双向扩散架势槽；
> - 中上方：蒋门神印章风血条 + 架势槽 + 三阶段圆点；
> - 交互控制条：可点击模拟「喝一口酒」「精准弹反」「佯醉识破」「玉环步·鸳鸯脚」「烂醉受击」「危招梆子闪烁」「破防处决」，直观验证信息层级与视觉压迫感。

### Gemini 包 2：Unity UI Toolkit / UGUI 风格切图与动效规范
> **Prompt 摘要**：基于包 1 验证通过的视觉稿，输出完整的配色 Token、字体层级、SVG/九宫格水墨边框元素、状态切换缓动曲线（如破防闪烁、醉意溢出微颤、危字印章弹出），方便直接贴进 Unity UI Toolkit 或 UGUI 绑定 `CombatSnapshot`。

---

## 六、首周 7 天推进路线（建议节奏）

| 天数 | 我（策划/验收） | Codex（逻辑） | Gemini（前端） |
| :--- | :--- | :--- | :--- |
| Day 1 | 确认 GDD 细节、审帧数据冲突 | 完成 **Codex 包 1**（数值系统 + 单元测试） | 启动 **Gemini 包 1**（水墨 HUD 交互原型） |
| Day 2–3 | 用 Gemini 原型试调醉意四档视觉反馈 | 完成 **Codex 包 2**（Unity 灰盒玩家 FSM + 判定） | 迭代 HUD 可读性与危招提示冲击力 |
| Day 4–5 | 实际灰盒上手测试“佯醉→识破→鸳鸯脚”手感 | 完成 **Codex 包 3**（蒋门神 P1~P3 + 酒缸/立柱） | 输出 **Gemini 包 2**（UI 切图/动效规范） |
| Day 6–7 | **里程碑验收**：打通 3 局不腻，输出 M2 美术/动作清单 | 修复手感 Bug、接音效占位与 `CombatSnapshot` 联调 | 协助做 Demo 宣传/标题菜单界面 |

---

> **小提醒**：当你觉得可以动手时，只要告诉我先开哪条线——比如「先帮我把 Codex 包 1 派出去」或者「先做个网页版战斗模拟器给 Gemini/你自己看效果」——我随时帮你把精确 Prompt 和验收清单甩出来！
