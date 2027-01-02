# 七个角色制作项目的选型核对

**Mac 上优先试 MPFB 做人体、GBH Tool 做发片、Handcraft 做抓握。** 先用同一个角色做一次握刀动作，检查手指穿模、刀柄接触、头发透明排序和肩肘变形。已有合用骨架时，优先保留原绑定。

以下依据作者仓库和许可文件判断，未在本机安装或验证 Blender、游戏引擎往返。各节标题链接到原仓库。商用判断限于所列版本与材料，外加资产需按各自许可核对。

## 1. [MPFB](https://github.com/makehumancommunity/mpfb2) · 人体底模

- [扩展清单](https://github.com/makehumancommunity/mpfb2/blob/master/src/mpfb/blender_manifest.toml)要求 Blender 4.2 起。调节体型参数、选择服装与骨架，生成可编辑角色，能经 Blender 导出 FBX、OBJ 等。适合 Mac 本地起模，游戏使用前检查面数和骨架映射。
- [许可](https://github.com/makehumancommunity/mpfb2/blob/master/LICENSE.md)将程序列为 GPL-3.0-or-later，随附人体等资产为 CC0 1.0。作者明确允许自由使用基于这些资产的导出结果。另下的社区服饰、贴图须单查。无需训练权重。

## 2. [Gaussian Haircut](https://github.com/eth-ait/GaussianHaircut) · 单目视频重建发丝

- 输入环绕拍摄的单目视频，重建发丝并用 Blender 3.6 可视化。官方只测试 CUDA 11.8。Apple Silicon 无法照原流程运行，发丝若用于实时游戏还要另做发片、贴图和简化。
- 作者将其余代码列为 [CC BY-NC-SA 4.0](https://github.com/eth-ait/GaussianHaircut/blob/main/LICENSE.md)，[上游 3DGS](https://github.com/graphdeco-inria/gaussian-splatting/blob/main/LICENSE.md)也限制商业使用。未核实所有外部模型另有商用授权。建议仅按许可做非商业研究。

## 3. [GBH Tool](https://github.com/GixoXYZ/BlenderGBHTool) · 游戏发片

- 2.2.x 要求 Blender 4.2 起。可从曲线或网格生成发片、发束和辫子，控制 UV，制作发片贴图并转为网格。无训练权重。适合 Mac 本地试做，导出前把程序化效果转换成引擎可读取的网格与贴图。
- 仓库标 GPL-2.0-or-later，同时把 GitHub 下载定位为教学或购买前测试，并提供[作者商店](https://gixo.gumroad.com/l/GBHTool)。未核实示例材质、节点库的独立授权，商用时可先用自制贴图与材质。

## 4. [HaMeR](https://github.com/geopavlakos/hamer) · 从图像恢复手部

- 官方示例用 Python 3.10、PyTorch、ViTPose、CUDA 11.7 和预训练模型，另需注册取得 MANO_RIGHT.pkl。输入图像，可保存手部网格与渲染结果。未核实 Mac MPS 全流程。用于连续动作还要处理时序抖动与骨架重定向。
- [代码为 MIT](https://github.com/geopavlakos/hamer/blob/main/LICENSE.md)，未单独确认下载权重的商用范围。[MANO 默认许可](https://mano.is.tue.mpg.de/license.html)限非商业科研、教育和艺术项目，商业用途须另洽授权。商业游戏暂不接入。

## 5. [GarmentCode](https://github.com/maria-korosteleva/GarmentCode) · 参数化服装纸样

- 服装程序、量体数据与款式参数生成二维裁片、缝合关系及 JSON 纸样。按[安装说明](https://github.com/maria-korosteleva/GarmentCode/blob/main/docs/Installation.md)，核心库 PyGarment 可独立安装，手动环境列 Python 3.9、NumPy < 2 等。三维仿真需另装作者修改的 NVIDIA Warp。Mac 可先试纸样，未确认该仿真分支在 Apple Silicon 可用。游戏成衣还需适配拓扑、权重与碰撞。
- [仓库 MIT](https://github.com/maria-korosteleva/GarmentCode/blob/main/LICENSE)。核心制版无需神经网络权重。外部人体、GarmentCodeData 数据集和仿真器的授权需分别核对。

## 6. [UniRig](https://github.com/VAST-AI-Research/UniRig) · 自动骨架与蒙皮

- 由三维网格预测骨架和逐顶点权重，可输出 FBX。官方列 Python 3.11、PyTorch、spconv，生成至少需要 8 GB 显存的 CUDA GPU。适合在 NVIDIA 工作站处理，再回 Mac Blender 修权重和骨骼朝向。自动结果仍需核对引擎人形映射。
- [代码](https://github.com/VAST-AI-Research/UniRig/blob/main/LICENSE)和[官方权重](https://huggingface.co/VAST-AI/UniRig)均标 MIT。分发相应材料时保留版权和许可声明。输入模型、训练数据集各自授权。

## 7. [Handcraft](https://github.com/kevintngo/handcraft) · 手部动作库

- 64 组动作，每组有左右手版本，共 128 条分侧动作，60 fps。无需推理权重。作者列 Blender 5.2 的 Interactions.blend，也可从[浏览器预览](https://kevintngo.github.io/handcraft/)导出完整交互 GLB，或只取手指层。Mac 上若 Blender 版本不同，优先试 GLB。按目标角色指骨和道具尺寸重新校准接触。
- 仓库采用 [MIT](https://github.com/kevintngo/handcraft/blob/main/LICENSE)，未见动作文件另列许可。分发库或实质部分时保留版权与许可声明，若一并分发网页查看器还应核对 [Three.js 声明](https://github.com/kevintngo/handcraft/blob/main/NOTICE)。
