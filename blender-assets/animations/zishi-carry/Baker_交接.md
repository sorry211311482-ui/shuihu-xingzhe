# 一担炊饼 · 武大郎骨骼版
基于接担独立副本，原 20 秒五镜时码不变。打开 unity-prototype，预演批处理入口 Xingzhe.Editor.CarryRender.Capture 加 -allFrames。输出至工程上级 Baker/frames，在 Baker 下运行 captions.py 合成带字幕的无声视频。

## 动作移植
沿用建模师 WuDa、BakerBuilder 和 BakerPose，在 BakerPose 增加 ResetForPass，复位骨骼、行走权重和上一位置。过场进入时只构造一次 BakerHands，逐帧 Sample(t,杆中心世界坐标,理领权重)。武大左肩起担，武松右肩落担，4 秒切换父节点。8–12.68 秒理领，详见 YokePass。BakerHands 记录并暂停原驱动，所有完成、跳过、中断路径均需 Restore。使用本副本 YokePass 时已通过 Release 调用。不要让两个控制器同时更新骨骼或推进剧情。

本包仅用于动作对照，不要整包覆盖可玩分支。面部用基础开合，衣领未做布料变形。编辑器退出模拟不覆盖 Play 的输入和存档。
