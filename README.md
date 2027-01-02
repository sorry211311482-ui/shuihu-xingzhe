# 《行者》景阳冈 · 哨棒折

首发切片与阳谷县过渡段见 [Unity 操作说明](unity-prototype/README.md)。第三回快活林保留独立原型。


PC 第三人称越肩、北宋写实狠人江湖动作游戏（《只狼》弹反架势 × 《黑神话：悟空》胆气切手 × 原创「真醉 / 佯醉」双刃剑系统），Unity URP 个人独立开发项目。

## 目录规划

- `docs/` — GDD 总纲、第三回原型设计规格书、Unity 架构与协作任务包
- `unity-prototype/` — Unity URP 核心 C# 逻辑（由 **Codex** 主导实现）
  - `Assets/_Project/Scripts/Combat/` — 帧数据 `AttackDataSO`、输入缓冲、Hitbox/Hurtbox、Hitstop
  - `Assets/_Project/Scripts/Player/` — `DrunkSystem`、架势、胆气、`PlayerStateMachine`
  - `Assets/_Project/Scripts/Boss/` — 蒋门神 `BossBrain`、`SuspicionMemory`、阶段配置
  - `Assets/_Project/Scripts/Environment/` — 酒缸湿滑区、木凳/酒坛交互
  - `Assets/_Project/Tests/` — EditMode 单元测试
- `web-hud-prototype/` — 北宋水墨风「快活林」HUD 与醉意视觉交互原型（由 **Gemini** 主导实现）

## 协作分工

| 角色 | 负责内容 |
| :--- | :--- |
| **主策 / 架构** | 核心创意、帧数据规范、验收标准、任务拆解与集成审查 |
| **Codex** | 核心战斗逻辑、状态机、Boss AI、测试与工程架构 |
| **Gemini** | 水墨 HUD 前端原型、视觉反馈、动效曲线与 UI 规范 |

## 当前进度

- [x] GDD 总纲与核心设计（v0.1）
- [x] 第三回「快活林 · 醉打蒋门神」Unity 原型规格书（v0.1）
- [x] Unity 原型开发架构与分工任务包
- [ ] Codex 包 1：核心数值系统（Drunk/Posture/Courage/InputBuffer）+ 测试
- [ ] Gemini 包 1：可交互水墨 HUD & 醉意视觉原型网页
