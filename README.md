# FanQieZhong（番茄钟）

基于 WPF（.NET 9）的桌面番茄钟应用，内置本地 BGM 播放器。

## 功能

- **番茄钟**：25 分钟倒计时，圆环进度条 + 线性进度条；支持开始 / 暂停 / 继续 / 重新开始
- **专注模式**：计时进行时左右面板自动滑出隐藏，暂停或结束时滑回
- **BGM 播放器**：添加本地音乐（mp3 / wav / flac / m4a / aac / wma），支持播放列表、上一首 / 下一首、列表循环 / 单曲循环、进度拖动、音量调节
- **界面主题**：MaterialDesignThemes 5.4.0（MD2、Dark 主题、Green 主色）

## 运行环境

| 项目 | 要求 |
| --- | --- |
| 操作系统 | Windows 10 / 11（WPF 仅支持 Windows） |
| 目标框架 | `net9.0-windows` |
| SDK | .NET 9 SDK（含 Windows Desktop 运行时） |
| 开发工具 | Visual Studio 2022 17.14+（安装“.NET 桌面开发”工作负载）或 .NET 9 CLI |
| NuGet 依赖 | `MaterialDesignThemes` 5.4.0（构建时自动还原） |
| 其他 | 无需额外安装；字体已内嵌为资源 |

> 说明：项目使用 `net9.0-windows` 目标框架，可直接用 Visual Studio 2022 打开构建，无需 .NET 10 SDK。

## 运行方式

使用 Visual Studio：

1. 打开 `FanQieZhong.slnx`
2. 还原 NuGet 包并选择 `Debug` 配置
3. 按 `F5` 启动

使用命令行：

```bash
dotnet run --project FanQieZhong/FanQieZhong.csproj
```

## 项目结构

```
FanQieZhong/
├── FanQieZhong.slnx                # 解决方案文件
├── .gitignore                      # Git 忽略规则
├── README.md                       # 项目说明
└── FanQieZhong/
    ├── FanQieZhong.csproj          # 项目配置（WPF、net9.0-windows、MaterialDesignThemes）
    ├── App.xaml / App.xaml.cs      # 应用入口与 MaterialDesign 主题资源
    ├── MainWindow.xaml             # 主界面布局：左侧面板 / 中间番茄钟 / 右侧 BGM 播放器
    ├── MainWindow.xaml.cs          # 计时逻辑、面板动画、BGM 播放控制
    ├── AssemblyInfo.cs             # 程序集主题信息
    └── Font/
        ├── 29616063e670251971617159792.otf  # 倒计时数字字体（Zero G Regular）
        └── siyuan.otf                       # 按钮字体（思源黑体 CN）
```

## 使用说明

- 点击“开始专注”开始 25 分钟倒计时；计时中按钮变为“暂停”，结束后变为“重新开始”
- 右侧面板点击“＋ 添加本地音乐”可多选音频文件加入播放列表
- 点击“🔁”在“列表循环”与“单曲循环”之间切换
- 拖动右侧滑块可调整 BGM 音量与播放进度

## 已知注意事项

- 字体 `siyuan.otf` 的字体族名为“思源黑体 CN”，`MainWindow.xaml` 中按钮的 `FontFamily` 写法为 `./Font/#思源黑体 CN ExtraLight`，可能无法命中而回退默认字体，建议改为 `FontFamily="./Font/#思源黑体 CN"` 配合 `FontWeight="ExtraLight"`
- 番茄钟结束后 BGM 不会自动停止
- 添加的播放列表仅保存在内存中，重启应用后需重新添加
