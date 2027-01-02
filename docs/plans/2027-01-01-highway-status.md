# 官道状态
1. Tests/EditMode/HighwayStatusTests.cs 通过真实 Tick 检查反击、硬直、狂怒、重试、死亡和多目标隔离。
2. Scripts/Progression/HighwayStatus.cs 用只读查询给界面提供即时状态，不另开倒计时，不改伤害。
3. 用 Unity 自带 Mono 编译并运行官道 NUnit 用例，交开发合测。
