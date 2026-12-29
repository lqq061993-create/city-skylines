# 金秋银杏 · 建筑场景静态摆件

*Ginkgo biloba*　｜　0.1.0　｜　《城市：天际线 II》

适合广场、林荫步道和较开阔的建筑前庭。成组摆放可选 [GinkgoLite](Import/GinkgoLite)，近距离单株观赏可选 [GinkgoGold](Import/GinkgoGold)。两版共用树根处的放置原点和相同外形尺寸，可以在同一位置手动替换。

![金秋银杏的两个版本，同尺度正视与侧上方视角](Preview/Ginkgo.jpg)

## 版本与尺寸

| 版本 | FBX 三角面 | GLB 三角面 | 宽 × 深 × 高（米） |
| --- | ---: | ---: | --- |
| [轻量版 · GinkgoLite](Models/GinkgoLite.glb) | 8,791 | 6,545 | 10.60 × 10.00 × 13.00 |
| [近景版 · GinkgoGold](Models/GinkgoGold.glb) | 16,868 | 13,398 | 10.60 × 10.00 × 13.00 |

这两版根据本项目的整树与局部参考图新建。树干采用纵裂树皮，31 条主枝从下向上逐层收短。下层枝端有下垂的叶簇，上层向树梢收拢。轻量版保留 1,123 组扇叶，近景版增加至 1,735 组，并细化树干起伏、枝条转折和根部。

轻量版 FBX 的三角面比近景版少 47.9%。两个版本分别导入，镜头远近不会触发自动切换。每个版本只有一个网格、一个材质、一套 UV。尺寸包括透明裁切面片的留边。树根与墙体间可先预留约 6.0 米，再按长枝朝向微调。

## 用于建筑布景

1. 解压后保留 [Import](Import) 下的子目录结构。在游戏编辑器打开 **Asset Importer**，将 **Project Root** 指向解压后的 `Ginkgo/Import`。
2. 将 **Assets Folder** 指向 `GinkgoLite` 或 `GinkgoGold` 子目录。所选目录应含一个 FBX 和四张同名前缀的 PNG。需要两版时分两次导入。
3. 在 **Prefab Preset** 中选择 **Static Object**，点击 **Import**。先单独放置一棵，核对根部、尺寸、扇叶与小枝边缘和背面，再按编辑器流程保存。
4. 打开目标建筑，通过 **Asset Browser** 将已导入的树添加为建筑装饰。移动建筑检查树是否跟随，保存后重开确认引用仍在。

本包提供静态摆件的导入源文件。游戏内的预制件仍需在编辑器中保存。树冠保持固定外观，没有原生树木的生长、风动或季节变化。

## 模型与贴图

- [Models](Models) 内的 GLB 已内嵌颜色与法线，适合在 Blender 等软件中直接复用。FBX 依赖同目录 PNG 配套使用，单独打开 FBX 可能显示灰色。
- [Preview](Preview) 内含实际 GLB 的 Blender 渲染图和两张可选的 512 × 512 透明图标。
- FBX 为二进制 7500，Y 向上，顶点以厘米记录，节点无额外旋转或缩放。GLB 以米记录。
- FBX 为裁切面片增加了背面三角形。GLB 用双面材质呈现相同的轮廓。因此两种格式的三角面数不同。贴近单张面片从侧边观察时仍可能见到花叶变薄。

| 文件后缀 | 尺寸 | 通道 |
| --- | --- | --- |
| `_BaseColor.png` | 1024 × 1024 | sRGB 颜色，Alpha 为扇叶与小枝裁切，阈值 0.5 |
| `_Normal.png` | 1024 × 1024 | 切线空间法线，按非颜色数据读取 |
| `_MaskMap.png` | 1024 × 1024 | RGB 为零，Alpha 控制光滑度 |
| `_ControlMask.png` | 1024 × 1024 | 通道均为零，无额外颜色变体 |

## 验证范围

[检查记录](validation.json) 来自 Blender 4.3.2 的空场景回读。检查项包括网格、UV、法线、非退化三角形、落地原点、尺寸、反向面以及贴图通道。脚本还会比较两种格式的对应三角形中心与 UV 中心，并逐字节核对 GLB 内嵌贴图。可在本目录复核。

```sh
blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python Tools/verify.py
```

[SHA256SUMS](SHA256SUMS) 可用于校验文件完整性。尚未在游戏中实测。建议导入后检查远景裁切、逆光、积雪、批量摆放性能和建筑重载。出现方形面片时先检查 BaseColor 的 Alpha，比例异常时检查单位与二次导出缩放。

可参阅 [Paradox 官方编辑器导入说明](https://www.paradoxinteractive.com/zh-CN/games/cities-skylines-ii/news/adding-custom-assets)、[资产制作指南](https://cs2.paradoxwikis.com/Asset_Creation_Guide) 和 [贴图通道说明](https://blog.kaminogi.jp/archives/1747)。
