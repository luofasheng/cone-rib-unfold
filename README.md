# FS钣金展开

原 **大肥鱼压筋圆锥展开** 的升级版（同一软件、同一仓库）。现名 **FS钣金展开**，左侧可切换展开模块：

- **压筋圆锥** — 原压筋圆锥台展开（算法与 v4 一致）
- **烧烤炉** — 豆包烧烤炉整套展开（算法与 v1.3 一致）
- **超市购物台** — 带折边的方形 / 矩形 / L 形盖板，连同花孔板、角上小孔板一起下料（5.1.0）

绿色免安装：`.NET 3.5` / 32 位单文件 `FsUnfold.exe`，不写注册表。压筋圆锥和烧烤炉仍导出 DXF R12（AC1009，GBK）。超市购物台导出 AutoCAD 2000（AC1015，GBK）。

> **下载即用：** 请到 [Releases](https://github.com/luofasheng/cone-rib-unfold/releases) 下载免安装压缩包。解压后双击 `FsUnfold.exe`。GitHub 附件若无法保留中文名，请用 `FsUnfold.zip`（内容相同）。

仓库名仍为 `cone-rib-unfold`，未改名。

## 怎么用

1. 解压到任意文件夹，不要直接在压缩包里运行。
2. 双击 `FsUnfold.exe`（无启动图）。需要 Windows 自带的 .NET Framework 2.0/3.5（Win7 自带）。`FsUnfold.exe.config` 与 exe 同目录。
3. 左侧 **展开模块** 点选「压筋圆锥」「烧烤炉」或「超市购物台」。
4. 窗口大小/位置、上次模块记在 `FsUnfold.ini`；各模块参数仍分别在 `ConeRibUnfold.ini` / `BbqUnfold.ini` / `CoverHole.ini`。
5. 导出 DXF 后拷到激光切割电脑。机床电脑不要安装本软件。

## 源码结构

```
src/FsUnfold/          # 壳（窗口、模块列表、FsUnfold.ini）
src/Sheet/             # 以后各模块共用的图元和 AutoCAD 2000 DXF
src/Modules/ConeRib/   # 压筋圆锥（Geometry / Dxf / 面板）
src/Modules/Bbq/       # 烧烤炉（Model / Dxf / 面板）
src/Modules/CoverHole/ # 超市购物台（Model / 面板）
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

## 许可证与用途

钣金车间自用绿色工具；可按仓库 License 使用。
