# 官道遇袭 · 建模交付
本包是项目增量资产，非独立游戏。基于阳谷县含步态和地面资源的工程。使用 Unity 6000.7.1f1，解压到工程父目录。已有文件请保留原 .meta。验收场景菜单 Xingzhe → Inspect Guandao Models，打开后用 Scene 或 Game 检查。开发的可玩入口另由 HighwayBuilder 提供。
- GuandaoArt.cs 调用 RoadScenery(root) 一次，局部 X 为横向，Z 从 0 到 78。两场遭遇中心 18/56，驿站桌 -5.39/36.7，倒车 5.72/14，牌 5.21/10。Toll 子节点 Fare 为双面立体字，Ink 给出口牌另题字时关闭。车轮 Wheel 为独立旋转轴，绳索 Cord 为静态。围栏 Fence、木箱 Crate、酒坛 Jar 可按对象切换，破碎物理和交互由玩法决定。
- RoadFighter(root,kind) 依次 0 刀客、1 棍手、2 头目，保留 64 骨 mixamorig。Raider 只保留五个蒙皮网格，Hat、Mask、Mantle 独立切换。持械原点在握把，+Y 沿兵器。左右握点请按实际手掌和出招动作微调。三种造型共用人体，非独立骨架。
- Road/actors.py 依赖项目 WuSong.fbx；land.py 需要 macOS 华文黑体；soil.py 需要 numpy/scipy/Pillow。可在项目父目录用 Blender 5.1.2 后台运行 actors.py、land.py，再用 python3 运行 soil.py，最后 Blender 运行 check.py。Props.blend 以原点重叠存放分件，按 FBX 文件使用。GuandaoCheck 的静态摆拍和 Play 抽样各自独立。
