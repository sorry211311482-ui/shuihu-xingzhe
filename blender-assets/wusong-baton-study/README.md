# 武松 · 持棍动作版

依据用户选定的武松 QA 五视图，在 70e313e 的 MPFB 武松上继续编辑。保留交领、头巾、腰挂葫芦与布鞋。新增短木棍与铜箍，用于握持测试。未使用外部预训练权重、第三方手部动作或重建视频。七仓调研见 seven-projects.md。

## 编辑和播放

Blender 5.1.2 打开 blend/WuSong.blend，24 张母图已打包，另附 textures/characters 原图。选中 wusong_Rig 后在动作编辑器切换动作，30 fps，重复末帧仅用于衔接。

| Action | 源工程帧 | 时长 | 说明 |
|---|---|---|---|
| Breathe | 1–121 | 4 秒 | 持棍呼吸 |
| Idle | 1–181 | 6 秒 | 观察、轻微重心转移 |
| Walk | 1–33 | 约 1.07 秒 | 原地行走，引擎沿前向约 0.81 m/s 平移 |

四个 IK 空物体用于编辑。默认约束影响为 0，以播放骨骼动作。在 Idle 第 1 帧进入姿态模式，选择 ForeArm 或 Leg 对应骨骼，将 IK 影响调到 1，在物体模式移动对应 IK_ 目标。其他帧先把目标对齐当帧腕踝。无独立极向控制器。导出前需要将修改烘焙到骨骼。
右手 Socket_RightGrip 下的 Baton 与铜箍可整体替换。其他尺寸道具需重新调指节。腰挂点为 Socket_HipGourd。Flutter 驱动鬓发、头巾尾、腰带尾及下摆，属于预设形变。源工程保留 102 条额外细发曲线，实时版只保留发束网格。

## 验证与复现

renders/game_*.png 和 Walk.mp4 来自游戏 GLB 的 Blender 回导。qa/metrics.json 记录三个动作逐帧挂点偏移、形变范围和行走时鞋底最低点，单位毫米。挂点偏移是相对手骨的变动，不能排除所有手指与道具表面的微小穿插。没有进行 Unity 或 WebGL 运行时验收。

如需按脚本重新生成，请在副本中于本目录运行以下命令，会覆盖相应的输出。pack.py 复用 qa/base.glb 的同名材质与压缩图，仅适用于本套资产，手工更换贴图时应重新打包。

```sh
blender -b blend/wusong_mpfb.blend --python-exit-code 1 -P scripts/make.py -- export
python3 scripts/pack.py
python3 scripts/verify.py WuSong.glb
blender -b blend/wusong_mpfb.blend --python-exit-code 1 -P scripts/check.py -- high
mkdir -p qa/frames
blender -b blend/wusong_mpfb.blend --python-exit-code 1 -P scripts/preview.py -- low
ffmpeg -framerate 30 -i qa/frames/%03d.png -vf 'loop=loop=3:size=32:start=0,setpts=N/(30*TB)' -pix_fmt yuv420p -c:v libx264 -crf 16 Walk.mp4
```
