# 红梅 · 建筑场景静态摆件

**Red Plum 0.1.0** 适用于《城市：天际线 II》的建筑庭院、入口和步道布景。两版都以树根为放置原点，保持盛花外观。成组摆放优先选 [RedPlumLite](Import/RedPlumLite)，门前单株可选 [RedPlumBloom](Import/RedPlumBloom)。

![原模型、轻量版和近景版的同机位对比及侧面视图](Preview/RedPlum.jpg)

## 选择版本

| 资产 | FBX 三角面 | 相对原模型减少 | GLB 三角面 | 宽 × 深 × 高 |
| --- | ---: | ---: | ---: | --- |
| [轻量版](Models/RedPlumLite.glb) | 8,424 | 96.7% | 6,132 | 5.67 × 4.75 × 4.46 米 |
| [近景版](Models/RedPlumBloom.glb) | 17,120 | 93.3% | 13,888 | 5.68 × 4.64 × 4.46 米 |

两个版本可分别导入和摆放。它们不会随镜头自动切换。每版一个网格、一个材质、一套 UV。原始 GLB 共 255,064 个三角面。表中减面比例按包含花枝背面的 FBX 计算，不能用来推算帧率提升。

## 导入建筑场景

1. 把 [Import](Import) 文件夹复制到本地可写目录。在游戏编辑器打开 **Asset Importer**，把 **Project Root** 设为这个 `Import` 目录。
2. 在 **Assets Folder** 里选择 `RedPlumLite` 或 `RedPlumBloom` 子目录。所选目录应只有一个 FBX 和四张同名 PNG。保留文件名、大小写和相对位置。
3. 在 **Prefab Preset** 选择 **Static Object** 静态摆件预设，执行 **Import**。先放置单株检查尺寸、树根高度和花瓣边缘。确认后按编辑器流程保存该资产。
4. 打开目标建筑，在 **Asset Browser** 中选择已导入的红梅，放到院内或入口。选中建筑移动一次，确认树与建筑一起移动。保存建筑后重新打开，检查引用是否保留。

这是编辑器导入源包，尚未在游戏内生成和验证成品预制件。请勿把整个目录放进代码模组文件夹。红梅采用静态摆件方案，不包含原生树木的生长阶段、风动或季节切换。

## 文件与外观

- [Models](Models) 中的 GLB 内嵌颜色和法线贴图，可直接在 Blender 等软件中复用。FBX 由编辑器按文件名匹配同目录贴图，在其他软件中单独打开可能显示为灰色。
- [Preview](Preview) 包含同尺度对比图和两张 512 × 512 透明图标，供设置展示图时选用。对比图使用实际 GLB 在 Blender 渲染。
- 基于原树的树干和粗枝重建实体网格，沿原木质分枝提取细枝走向，重新投射树皮颜色和法线。近景版按原模型的花位分布重新连接 2,180 朵花和 1,052 个花苞。轻量版将小花枝合并到共享贴图中。
- 花冠使用带透明裁切的面片。FBX 额外保留反向面，GLB 使用双面材质。贴近单朵花从侧面观察时，可以看到面片变薄。使用近景版可减小整串花同时变薄的影响。
- FBX 为二进制 7500、Y 轴向上，顶点以厘米记录，节点无额外缩放或旋转。GLB 以米记录。树冠外缘含少量透明留边，建筑边缘建议预留约 3.2 米，并按长枝方向调整。

| 贴图 | 尺寸 | 使用方式 |
| --- | --- | --- |
| `_BaseColor.png` | 1024 × 1024 | sRGB 颜色，Alpha 为花瓣与细枝裁切，阈值 0.5 |
| `_Normal.png` | 1024 × 1024 | 切线空间法线，按非颜色数据读取 |
| `_MaskMap.png` | 1024 × 1024 | RGB 为零，Alpha 区分树皮和花瓣的光滑度 |
| `_ControlMask.png` | 1024 × 1024 | 通道为零，无额外颜色变体 |

## 验证

[离线检查记录](validation.json) 来自 Blender 4.3.2 的空场景回读。已核对模型尺寸、原点、法线、非退化三角面、UV、贴图通道和网格数量，并比对 FBX 与 GLB 的对应三角面中心、UV 中心和贴图文件。可在本目录运行以下命令复核。

```sh
blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python Tools/verify.py
```

[SHA256SUMS](SHA256SUMS) 可用于校验文件完整性。实机仍需检查导入日志、侧逆光下的花枝背面、远景透明裁切、雪天显示和建筑保存重载。若出现矩形花片，先检查 BaseColor 的 Alpha 是否保留。若尺寸相差 100 倍，检查二次导出时的单位和节点缩放。

制作参考包括 [Paradox 的自定义资产导入说明](https://www.paradoxinteractive.com/zh-CN/games/cities-skylines-ii/news/adding-custom-assets)、[资产制作指南](https://cs2.paradoxwikis.com/Asset_Creation_Guide) 和 [贴图通道说明](https://blog.kaminogi.jp/archives/1747)。
