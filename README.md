# FS钣金展开

原 **大肥鱼压筋圆锥展开** 的升级版（同一软件、同一仓库）。现名 **FS钣金展开**，左侧可切换展开模块：

- **压筋圆锥** — 原压筋圆锥台展开（算法与 v4 一致）
- **烧烤炉** — 豆包烧烤炉整套展开（算法与 v1.3 一致）
- **超市购物台** — 带折边的方形 / 矩形 / L 形盖板，连同花孔板、角上小孔板一起下料（5.1.0）
- **普通圆锥** — 外径、外母线的圆锥台，一个圆锥分 2 片，带门洞、门板、弯条和竖条（5.2.0）

绿色免安装：`.NET 3.5` / 32 位单文件 `FsUnfold.exe`，不写注册表。压筋圆锥和烧烤炉仍导出 DXF R12（AC1009，GBK）。超市购物台和普通圆锥导出 AutoCAD 2000（AC1015，GBK）。

> **下载即用：** 请到 [Releases](https://github.com/luofasheng/cone-rib-unfold/releases) 下载免安装压缩包。解压后双击 `FsUnfold.exe`。GitHub 附件若无法保留中文名，请用 `FsUnfold.zip`（内容相同）。

仓库名仍为 `cone-rib-unfold`，未改名。

## 怎么用

1. 解压到任意文件夹，不要直接在压缩包里运行。
2. 双击 `FsUnfold.exe`（无启动图）。需要 Windows 自带的 .NET Framework 2.0/3.5（Win7 自带）。`FsUnfold.exe.config` 与 exe 同目录。
3. 左侧 **展开模块** 点选「压筋圆锥」「烧烤炉」「超市购物台」或「普通圆锥」。
4. 窗口大小/位置、上次模块记在 `FsUnfold.ini`；各模块参数仍分别在 `ConeRibUnfold.ini` / `BbqUnfold.ini` / `CoverHole.ini` / `PlainCone.ini`。
5. 导出 DXF 后拷到激光切割电脑。机床电脑不要安装本软件。

## 源码结构

```
src/FsUnfold/          # 壳（窗口、模块列表、FsUnfold.ini）
src/Sheet/             # 以后各模块共用的图元和 AutoCAD 2000 DXF
src/Modules/ConeRib/   # 压筋圆锥（Geometry / Dxf / 面板）
src/Modules/Bbq/       # 烧烤炉（Model / Dxf / 面板）
src/Modules/CoverHole/ # 超市购物台（Model / 面板）
src/Modules/PlainCone/ # 普通圆锥（Model / 面板）
assets/app.ico         # 方案 A 图标
```

新增展开类型：实现 `IUnfoldModule`，在 `ModuleRegistry` 注册即可。

## 编译

```bash
~/.dotnet/dotnet build -c Release -o bin src/FsUnfold/FsUnfold.csproj
```

目标框架 `net35`、`PlatformTarget=x86`。

## 模块说明摘要

### 压筋圆锥

按板厚中性层展开正圆锥台（可压筋、分片、立边折边），导出一片 DXF。输入与图层含义见历史说明 / 模块内「关于」。

### 烧烤炉

输入炉型与尺寸，导出主体 / 包主体 / 进风门 / 托盘 / 托碳盘。默认合并为一个 DXF。带输入防抖与 DPI 感知（与独立版 v1.3 相同）。

### 超市购物台

输入成品外尺寸（方形 / 矩形，或 L 形外轮廓六边）和螺丝孔类型（腰孔，或圆孔默认 φ4）。导出一块 DXF：盖板展开、L 形凹边的两块边条、每条边一块花孔板、每个角一块中孔板和一块小孔板。重复件逐块画出。两个螺丝孔离花孔板两端各 95；板长 ≤ 400 只开正中 1 个；边长超过 1500 开 3 个（中心 ±550）。这些和 143、25、0.8、标志区 416.84×116.4 都在 F2 里改，默认按样板 26-11-22。

### 普通圆锥

输入小口外径、大口外径，以及母线长或垂直高（填一个，另一个按外径算出）。直径用外径，母线是外表面母线，不扣板厚。一个圆锥分 2 片。两侧折边默认 6 mm，按 6 画，不扣折弯；上下缺口默认宽 6、沿母线长 20。

默认还有门洞（径向 500、宽 400、左边距 120、下边距 72）和控制器口（径向 55、宽 86、离门洞 100）。门比门口小 7 mm。导出 2 片扇形（一片带门洞和控制器口）、门板、4 条弯条、竖条 70×门洞径向（中线分成两个 35）。这些尺寸在输入页或 F2 里改。无界面导出：`FsUnfold.exe --export-plain-cone <文件夹>`。

## 许可证与用途

钣金车间自用绿色工具；可按仓库 License 使用。
