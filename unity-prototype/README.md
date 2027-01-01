# 《行者》快活林 · Unity 原型

从仓库根目录保留 `unity-prototype/` 与 `blender-assets/` 两个同级目录。打开工程只需要 Unity Hub 和编辑器，导入使用已导出的 FBX，无需启动 Blender。没有模型也能搭建灰盒。

## 第一次打开

1. 在 Unity Hub 的 **Installs** 安装 [Unity 2022.3.62f3 LTS](https://unity.com/releases/editor/whats-new/2022.3.62f3)。在 **Projects → Add → Add project from disk** 选择本 README 所在的 `unity-prototype/`。等 Package Manager 解析完成和脚本编译结束。首次打开需联网，编辑器会生成其余默认设置与资源元数据。
2. 使用 **Unity 6 LTS** 时，建议在独立检出中打开，让 Hub 用目标编辑器升级工程。清单以 2022.3 为基线，升级后在 **Window → Package Manager** 检查编辑器配套的 URP、Unity UI、Test Framework 和 Input System。Unity 6 使用相应版本的核心包，详见 [Unity 核心包说明](https://docs.unity3d.com/6000.0/Documentation/Manual/pack-core.html)。勿在同一副本来回降级。
3. 若提示启用新输入后端，确认后重启编辑器。可在 **Edit → Project Settings → Player → Other Settings → Active Input Handling** 选择新版、旧版或 Both。Both 只采样一次，优先旧接口。详见 [Input System 安装说明](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/manual/Installation.html)。
4. 清单包含 URP。灰盒使用当前渲染管线的基础材质，仓库未预设管线资产。需要 URP 渲染时，先用 **Assets → Create → Rendering → URP Asset (with Universal Renderer)** 创建管线与 Renderer，再将管线资产指定到 **Project Settings → Graphics**，同时检查 **Quality** 没有覆盖该选择。切换管线后再导入和搭建。

## 导入与开局

1. 退出播放模式，执行 **Xingzhe → Import Blender Exports**。菜单读取 `../blender-assets/exports/manifest.json`，逐项核对 FBX 路径和字节数，将匹配项复制到 `Assets/_Project/Models/`。门楼会一并导入可用的酒旗和匾额 PNG。重复导入会更新同名副本并保留其 .meta，请将手工修改的模型另存。源文件缺失或大小异常时跳过该项，保留已导入的副本。检查 Console 的导入计数和警告。
2. 执行 **Xingzhe → Build Kuaihuolin Greybox Scene**。按提示保存现有场景。菜单生成新的未保存场景，按对象优先选择 Unity 中可用的模型，缺少网格或必需碰撞体时独立回退灰盒。更换模型后重新执行搭建命令。
3. 用 **File → Save As** 保存到 `Assets/_Project/Scenes/Kuaihuolin.unity`，必要时新建目录。点击 **Play** 并聚焦 Game 视图。按需在 Build Settings 或 Build Profiles 中添加已保存的场景。初始场景列表为空。
4. 查看 HUD、听危招梆子、试一次弹反、砸缸和重开。若需减少震屏与呼吸动效，勾选蒋门神根对象上 `KuaihuolinEncounterDriver` 的 **Reduced Motion**。中文显示优先使用系统字体，缺字时请安装思源黑体或 Noto Sans CJK SC 等支持中文的字体。

| 操作 | 键鼠 |
| --- | --- |
| 自动面向对手，移动 | W A S D |
| 轻击、重击 | 鼠标左键、右键 |
| 格挡或弹反、闪避 | F、空格 |
| 佯醉 | 按住 Q，诱敌后按闪避、重击或格挡 |
| 饮酒 | 1 或 C |
| 拾取或投掷 | E |
| 鸳鸯脚或红点处决 | R 或鼠标中键 |
| 胜负已定后重开 | Enter |

## 跑 EditMode 测试

打开 **Window → General → Test Runner → EditMode → Run All**。检查 `Xingzhe.Core.EditModeTests` 中包 1～5 的五个测试类。清单契约测试需要完整的仓库导出目录，包括 10 个源 FBX。测试读取源文件，不会执行导入菜单。缺模型时仍能玩灰盒，真实清单测试会报告缺失项。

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
