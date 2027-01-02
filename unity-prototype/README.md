# 《行者》Unity 原型

## 第二回 · 紫石街疑案（独立预览）

在干净的普通场景（非播放状态、未指定 Play Mode Start Scene）执行 **Xingzhe → 紫石街疑案 → 启动独立预览**，编辑器会切入临时空场景自动进入 Play 并聚焦 Game 视图，退出播放后还原原场景。

- 开场按 `1`（此前送过饼）或 `2`（此前未送饼）从东京驿署交差开局，存在上次预览记录时可按 `Enter` 续查。预览进度独立写入 `Library/ZishiCasePreview/progress-v1.json`，不读写正式游戏存档。
- `WASD` 行走（按住 `Shift` 快走），`E` 主交互，同点位存在第二交互（如查验何记收殓副签）时按 `R`，`J` 开关案卷、`←` / `→` 翻页。完成东京交差返抵阳谷后，依次经武家敲门报丧、王婆茶坊/茶坊后巷郓哥/何九叔案边取证与验签（送饼线可问东头鞋匠），在县衙外案递状受阻后向台阶旁郓哥问得狮子楼线索。
- 若工程已导入 `Assets/_Project/Models/Yanggu/Street.fbx` 与 `Bowl0.fbx`，预览会自动复用阳谷街景构件与武大缺口碗，缺省回退为基础几何体。测试入口为 `Xingzhe.ZishiCase.EditModeTests` 与 `Xingzhe.ZishiCase.PlayModeTests`。

## 官道战斗 2.0

按 Q 或鼠标中键锁定最近敌人，Tab 循环切换，Q 解锁。目标倒下自动选择存活敌人。手柄右摇杆按下锁定，右肩键切换。多人战斗镜头跟随敌群距离调整。

脱战后按 B 打开行囊，数字 1–4 选择拳、刀、棒、护腕，E 穿戴，R 强化选中的武器，B 关闭。每段清场获得 1 点，每点增加 4 攻击，单系上限 2 点。旧存档按既有清场数量补发未消耗点数。重练使用临时进度，独立试玩不会写入正式存档。

左键连击，刀用斜劈、回斩、落刃，棍用两次横扫和突刺。精准格挡后按左键可接专属反击。刀、棒分别使用四段来自 Blender 的 60 帧骨骼动作。攻击可在收招阶段接下一招或闪避。木箱与酒坛需正面击中。

## 第二回 · 官道遇袭

Unity 6000.7.1f1 打开工程，等待导入，选 **Xingzhe → Preview Highway Ambush**，再按 Play 并点击 Game 视图。此入口使用临时进度，武松已戴护腕、持有猎刀和哨棒，开局空手。正式路线在次晨领差后按 E 出城，左键可回整备。旧档已领差时可在整备按左键上官道。请重新生成场景，旧场景没有官道对象。

| 操作 | 效果 |
|---|---|
| WASD | 沿路移动，战斗中自动面向最近的敌人 |
| 鼠标左键 | 连按三击，第三击范围更宽 |
| 鼠标右键或 F | 按住减伤。红字转金时按下，成功后按左键接铁肘反击 |
| 空格 | 按方向闪避，静止时后撤。消耗 23 体力 |
| C | 在拳脚、刀和已获得的棍之间切换 |
| E | 查车辕、看账、拾取武器、放行或出站 |
| Enter | 战败重试，通关后可重练，重练不覆盖正式档 |

沿右边翻车处前行。路障两波，清场后路中可捡雁翎刀。左侧松风驿可查账。驿院三波，头目半血后加速，清场后可捡长棍。打碎路边木箱或酒坛可回复气血。走到最后的东京路牌按 E 结束。调查、放行和拾取均可略过。

首次清场各获 50 阅历。第二处清场后达到 4 级。每次清场及拾取会更新正式档，战败可退回本段起点并回满气血体力。未拾取物品可在出站前折返。关卡无新增过场。试玩尚未加入配音。

### 石横架势破防

在 Unity 选择 **Xingzhe → Preview Shi Heng Posture Duel**，按 Play 后聚焦 Game 视图。武松持哨棒直接对阵石横。倒地按 Enter 重开单挑。想体验完整五波，从 **Xingzhe → Preview Highway Ambush** 进入。两个入口都使用临时进度。

石横血条下的细线显示剩余架势。三连末击实际命中削减 34 点，对石横的精准格挡削减 36 点。金字提示出现时按下右键或 F，即可尝试精准格挡。

架势共 100 点，耗尽时打断蓄力，开放 72 帧追击窗口。窗口结束后，石横有 72 帧重整期，可出招并抵抗新的硬直。距离超过 4 米，且石横未蓄力或出招，持续 120 帧后才以每秒 20 点恢复。破防后架势恢复到至少 50 点才重新允许削架势。计时使用 60 Hz 的非顿帧。试验数值集中于 `Assets/_Project/Scripts/Progression/ShiHengPosture.cs`。

## 阳谷县 · 一担炊饼

使用下方指定的 Unity 版本。退出 Play 后重新搭建场景，旧场景缺少新增引用。菜单会生成未保存场景。

- **Xingzhe → Preview Zishi Street** 直接从校场通往紫石街的门下开始。按 Play 后用 WASD 行走，按住 Shift 或按住左摇杆奔跑，E / A 接担。该入口只使用临时进度。负重、室内和战斗保留单独速度。

- **Xingzhe → Preview Yanggu Town** 直达城门，按 Play 开始。模拟首通，临时进度不读写正式档。
- **Xingzhe → Build Jingyanggang Greybox Scene** 从景阳冈开局。已通关可在山林按 Enter / Start 继续。校场旧档可以按左键 / X 去南街，无须重打。
- **Xingzhe → Inspect Yanggu FBX Layout** 仅看建模版整街，用于对照比例和方向，未接玩法。可玩版使用重新对齐的 Street.fbx 和 WuSong.fbx，场景搭建时载入赏银、护腕、短刀、扁担和三只碗的 FBX，缺件改用几何体。

### 试走路线

WASD / 左摇杆移动，E / A 交互。演出使用字幕。直达版从以下第 1 步开始。

1. 穿过朱门，到左手县衙公案分赏授职。继续往前到右边兵架木箱取装备，再走到黄土校场点卯。装备键见下方。
2. 胜后 C / Y 拾棒，E / A 去南街，或 Enter / Start 回整备。落败仅回整备。从校场走进紫石街，人群招呼时自动触发《两声二郎》35 秒八镜实时演出。武大让担、武松翻掌和握放后，镜头交回玩家。Enter / Start 跳过。正常播完或跳过后按 E / A 接担，跳过本身不接担。正式档在演出中断时回到相认前的街口，演出结束后保存至待接担。示范版使用字幕，无配音。
3. 接担触发 20 秒《一担炊饼》，第 4 秒交担，Enter / Start 可跳过。中途退出仍从待接担开始。播完或跳过后可负重行走。饼摊按 E 答应送饼，到补鞋摊再按 E 交饼。可直接走过。接担、答应和交饼分别保存，读档回到对应位置。茶坊招呼按路段触发。红灯下自动卸担，按 E 进门。
4. 往前走到灶边取碗，后退至左侧方桌旁摆碗。送饼结果影响饭桌对白。走回门口按 E 带门，次晨镜头已转向县衙，继续向前走，案前按 E 领差。按 E 出发进入官道。
5. 正式档可在接担、送饼、进屋、饭后、次晨和领差后重进。取碗是临时动作，摆碗前重进需重取，饭后保留桌上三碗。领差后可回整备，重练不重复结算。地图和对白为灰盒节奏，未含语音、实机碰撞或完整角色动作。

## 第一回 · 景阳冈 · 哨棒折

按下方「第一次打开」配置工程。退出播放，执行 **Xingzhe → Build Jingyanggang Greybox Scene**，另存为 `Assets/_Project/Scenes/Jingyanggang.unity`，按 Play。此入口使用基础体，不依赖 FBX。下方快活林菜单仍可单独回归。

- WASD 或左摇杆绕过中央山岩。左路沿溪，靠近包袱按 E / 手柄南键检查。右路绕行后向左回到红旗下。靠近酒案按 E / 南键停杯，或 C / 北键续饮。首次选择生效，折返不能再喝。
- 三碗暂取 56 点，续饮合并到 90 点。微醺伤害 ×1.15、攻击间隔 26 帧，大醉 ×1.45、30 帧且部分受伤延迟结算。逻辑每秒 60 帧。过榜后可回望，再向青石前进。
- 虎战自动锁定。前进贴身，左键 / 西键攻击，空格 / 东键闪避。伏肩、转胯、甩尾末段看「闪！」。哨棒射程 2.8 米，命中三次折断，同键出拳需靠到 1.6 米内。败后 Enter / Start 从青石重试。手柄需开启新版 Input System，屏幕按 Xbox 键位标识。
- 走查两条路，分别在持棒、断棒后落败。核对重试保留酒量、双方满血、三次耐久、第一扑完整前摇。胜利后进入阳谷县过渡段。重新播放可重走第一回，或在山林按 Enter / Start 读取成长进度。
- 此版用平面距离、路径边界与几何体姿态验证玩法，未接四足动画、配音或正式模型。需在编辑器检查镜头遮挡、中文字体及真机操作。

## 打虎之后 · 两声二郎（灰盒）

1. E / A 随猎户下冈，再按一次分赏银、接腰牌。查过包袱会触发猎户支线。走近前方木箱，E / A 领取旧护腕与猎刀。首通阅历 +100，铁肘记录为解锁，尚无主动招式输入。
2. 整备时 C / Y 切换猎刀，空格 / B 切换护腕，E / A 校场切磋。拳、猎刀、白蜡杆哨棒的距离分别为 1.6、2.3、2.8 米，基础伤害 12、18、22，间隔 21、30、34 帧。护腕加 12 气血。操作沿用虎战，差役举棍末段闪避，收招时还击。
3. 首胜阅历 +100，C / Y 拾棒。漏捡可在整备时用 Enter / Start 从兵架补领，再按切换。三次有效命中后棒折，本场改拳，下一场恢复。E / A 去南街。
4. 100 阅历升一级，当前到 3 级，每级气血上限 +10、伤害 +2。重玩不叠加。PlayerPrefs 单独使用 Xingzhe.Yanggu.v1，记录首通、线索、授职、领取、装备与点卯。区分战斗内重试和跨播放继续。兼容读取旧档的第一回完成标记，不写回快活林。
5. 校场位于县衙和南街之间。场景比例对照另用 **Xingzhe → Inspect Jingyang FBX Layout**，此菜单同时载入地景与比例参照，不包含可玩逻辑。FBX 的 10 米开局与灰盒 6 米开局需分开验收。

## 第三回 · 快活林

从仓库根目录保留 `unity-prototype/` 与 `blender-assets/` 两个同级目录。打开工程只需要 Unity Hub 和编辑器，导入使用已导出的 FBX，无需启动 Blender。没有模型也能搭建灰盒。

## 第一次打开

1. 在 Unity Hub 的 **Installs** 安装 [Unity 6000.7.1f1](https://unity.com/releases/editor/whats-new/6000.7.1f1)。在 **Projects → Add → Add project from disk** 选择本 README 所在的 `unity-prototype/`。首次打开需联网，等 Package Manager 解析和脚本编译完成。
2. 脚本以 Unity 6000.x 为兼容目标。工程锁定 6000.7.1f1 和 [6000.7 配套核心包](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core)。使用其他 6000.x 时请在独立副本中匹配该编辑器的 URP、uGUI、Input System 与 Test Framework 版本，并重新跑 EditMode。战斗命中去重使用会话内整数 ID，避开 6000.7 已移除的 [GetInstanceID](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/object/getinstanceid)。
3. 如提示启用新输入后端，确认后重启编辑器。可在 **Edit → Project Settings → Player → Other Settings → Active Input Handling** 选新版、旧版或 Both。Both 只采样一次，优先旧接口。详见 [Input System](https://docs.unity3d.com/Packages/com.unity.inputsystem@6.7/manual/index.html)。
4. 清单包含 URP。灰盒使用当前渲染管线的基础材质，仓库未预设管线资产。需要 URP 渲染时，先用 **Assets → Create → Rendering → URP Asset (with Universal Renderer)** 创建管线与 Renderer，再将管线资产指定到 **Project Settings → Graphics**，同时检查 **Quality** 没有覆盖该选择。切换管线后再导入和搭建。

## 导入与开局

1. 退出播放模式，执行 **Xingzhe → Import Blender Exports**。菜单读取 `../blender-assets/exports/manifest.json`，逐项核对 FBX 路径和字节数，将匹配项复制到 `Assets/_Project/Models/`。门楼和酒棚会一并导入可用的酒旗和匾额 PNG。重复导入会更新同名副本并保留其 .meta，请将手工修改的模型另存。源文件缺失或大小异常时跳过该项，保留已导入的副本。检查 Console 的导入计数和警告。
2. 执行 **Xingzhe → Build Kuaihuolin Greybox Scene**。按提示保存现有场景。菜单生成新的未保存场景，按对象优先选择 Unity 中可用的模型，缺少网格或必需碰撞体时独立回退灰盒。更换模型后重新执行搭建命令。
3. 用 **File → Save As** 保存到 `Assets/_Project/Scenes/Kuaihuolin.unity`，必要时新建目录。点击 **Play** 并聚焦 Game 视图。按需在 Build Settings 或 Build Profiles 中添加已保存的场景。初始场景列表为空。
4. 使用新菜单重建的场景从「无三不过望」开场。旧场景没有护院绑定，保留直接决战入口。若需减少震屏与呼吸动效，勾选蒋门神根对象上 `KuaihuolinEncounterDriver` 的 **Reduced Motion**。中文显示优先使用系统字体，缺字时请安装思源黑体或 Noto Sans CJK SC 等支持中文的字体。

| 操作 | 键鼠 |
| --- | --- |
| 开场饮一碗、结束饮酒进场 | C 或 1、E |
| 开场选随身兵器 | 2 哨棒、3 戒刀 |
| 战斗中拳脚与随身兵器切换 | Tab |
| 自动面向对手，移动 | W A S D |
| 轻击、重击 | 鼠标左键、右键 |
| 格挡或弹反、闪避 | F、空格 |
| 佯醉 | 按住 Q，诱敌后按闪避、重击或格挡 |
| 饮酒 | 1 或 C |
| 拾取或投掷 | E |
| 鸳鸯脚或红点处决 | R 或鼠标中键 |
| 胜负已定后重开 | Enter |

## 第三回流程与灰盒参数

- 长案上的三碗烈酒可跳过，醉意依次为 0、20、40、56，不扣葫芦。按 E 开战，依次迎战拳手与持凳护院。护院使用平面距离判定，破防后在 2 米内按 R 处决。第二人倒下后原地掉落木凳，自动补满葫芦并进入蒋门神三阶段战。气血、醉意、胆气和临时兵器沿用。
- 开场选择一件兵器。徒手与兵器切换有 12 个非冻结帧冷却，持有临时道具时先投掷。普通轻重击使用哨棒时伤害 ×0.9、破架 ×1.2，戒刀则为 ×1.1、×0.8。断棒回拳脚是后续剧情调用的接口。
- 每次普通轻重击确认命中为对应熟练度加 1 点，每 10 点一级，上限 10 级。胜负结算将三维成长 JSON 写入本机 PlayerPrefs 的 `Xingzhe.Kuaihuolin.Progression.v1`。损坏或不兼容时使用默认值。首通第三回解锁 `wusong_drunken_sidestep` 并升级一次葫芦，重打不会重复发放。五回各预留一个解锁 ID，未加入额外动画。葫芦三档为 4 口 / 35 HP、5 口 / 40 HP、6 口 / 45 HP。
- 计时从开场开始，包含顿帧。喝彩度为弹反 ×6、识破 ×12、破缸 ×8、撞柱 ×14 之和，加上 20 分时间奖励（每满 30 秒减 1，最低 0），总分上限 100。胜利时 80 分起评「打虎英雄」，45 分起评「饮酒豪侠」，其余为「过关行者」。战败为「醉卧沙场」。

## 跑 EditMode 测试

打开 **Window → General → Test Runner → EditMode → Run All**。检查 `Xingzhe.Core.EditModeTests` 中包 1～6 的全部测试类。清单契约测试需要完整的仓库导出目录，可读取早期的 10 个 FBX 或含哨棒、戒刀和酒棚的 13 个 FBX。测试读取源文件，不会执行导入菜单。缺模型时仍能玩灰盒，真实清单测试会报告缺失项。

批处理示例从仓库根目录执行。先关闭正在使用同一工程的编辑器，将 `UNITY_EDITOR` 指向本机 Unity 可执行文件。

```sh
"$UNITY_EDITOR" -batchmode -nographics -projectPath "$PWD/unity-prototype" \
  -runTests -testPlatform EditMode -testResults "$TMPDIR/xingzhe-editmode.xml" \
  -logFile "$TMPDIR/xingzhe-editmode.log"
```

## 美术和表现接线

角色导入缩放为 1，武松与蒋门神请求 Humanoid 并从模型创建 Avatar。检查两个模型的 **Rig → Configure**、骨骼映射、蒙皮与朝向。参考骨架不保证动作可用。给角色子对象的 Animator 指定自己的 Controller 和动画片段，关闭 Root Motion，由战斗驱动控制位移。未提供 Controller 时可直接跑灰盒，桥只写名称和类型匹配的参数。

| 参数 | Animator 类型 | 含义 |
| --- | --- | --- |
| `StateId` | Int | 武松用 PlayerStateType，蒋门神用 BossState 的枚举值 |
| `MoveId` | Int | 对应 PlayerMove 或 BossMove，0 为无招式 |
| `StateFrame`、`StrikeIndex` | Int | 状态帧和 Boss 招式段号从 0 开始，玩家段号为 0 |
| `Phase` | Int | Boss 为 1～3，玩家为 0 |
| `Drunk01` | Float | 玩家醉意除以 100，Boss 为 0 |
| `Hitstop`、`Danger`、`Broken`、`Dead` | Bool | 顿帧、危招预警、破防、死亡 |

战斗按 60 Hz 推进。Unity 的 3D 物理设置使用 [DynamicsManager.asset](https://github.com/Unity-Technologies/InputSystem/blob/develop/ProjectSettings/DynamicsManager.asset)，`PhysicsManager.asset` 保留相同的初始配置。运行时由 UGUI 创建覆盖层，音效由单声道采样生成，镜头脉冲使用非缩放时间。真实显示、音量、碰撞贴合和控制器动作需要在目标编辑器和设备上检查。
