# FanQieZhong（番茄钟）V2.0

基于 WPF（.NET 9）的桌面番茄钟应用，内置本地 BGM 播放器。

## 功能

- **先选任务，再选模式**：每个任务独立保存自己的模式和自定义时长列表，切换任务自动切换
  - **专注模式**：标准番茄学习法，专注 / 短休息 / 长休息自动流转，每完成指定数量（默认 4 个）番茄后进入长休息，时长可在设置中调整
  - **自定义模式**：为当前任务自己添加“专注 / 休息 + 分钟数”列表，按列表顺序依次计时，全部完成后停止并提醒
- **计时控制**：支持开始 / 暂停 / 继续
- **任务列表**：添加 / 完成 / 删除任务，选中任务作为当前任务；每完成一个专注番茄会记录到当前任务上
- **顶部今日统计框**：位于时间显示正上方，展示今日累计专注时长和今日已完成任务，随专注开始/暂停与左右面板一起自动滑出/滑入
- **结束提醒**：每个阶段结束播放系统提示音并弹窗提醒
- **专注模式**：计时进行时左右面板及顶部统计框自动滑出隐藏，暂停或结束时滑回
- **数据持久化**：设置、任务、统计数据自动保存到 `%LocalAppData%\FanQieZhong\`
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
    ├── MainWindow.xaml             # 主界面布局：左侧任务/统计/设置 / 中间番茄钟 / 右侧 BGM 播放器
    ├── MainWindow.xaml.cs          # 计时与阶段逻辑、任务/统计/设置、面板动画、BGM 播放控制
    ├── Models.cs                   # 设置、任务、每日统计数据模型
    ├── AppStorage.cs               # 本地 JSON 读写（%LocalAppData%\FanQieZhong）
    ├── AssemblyInfo.cs             # 程序集主题信息
    └── Font/
        ├── 29616063e670251971617159792.otf  # 倒计时数字字体（Zero G Regular）
        └── siyuan.otf                       # 按钮字体（思源黑体 CN）
```

## 使用说明

- 先在左侧任务列表中添加并**选择一个任务**，再在“模式”中为该任务选择“专注模式”或“自定义模式”（未选任务时模式不可选）
- 专注模式：使用标准番茄学习法时长，可在“设置”中调整专注/短休息/长休息时长与长休息间隔
- 自定义模式：在“自定义时长列表”中选择“专注/休息”、输入分钟数后点击“添加”，可添加多项并删除；计时按列表顺序依次执行，全部完成后停止并提醒
- 顶部“今日统计”框显示今日专注总分钟数与今日已勾选完成的任务，专注计时时自动向上滑出隐藏、暂停/结束时滑回
- 点击“开始专注”开始当前阶段倒计时；计时中按钮变为“暂停”，暂停后变为“继续”
- 阶段结束后自动切换到下一阶段（专注 → 短休息 / 长休息 → 专注），并提示是否开始
- 左侧面板可添加任务并选中“当前任务”，点击任务前的复选框标记完成，点击 ✕ 删除
- 左侧“设置”可修改各阶段时长与长休息间隔，修改后自动保存
- 右侧面板点击“＋ 添加本地音乐”可多选音频文件加入播放列表
- 点击“🔁”在“列表循环”与“单曲循环”之间切换
- 拖动右侧滑块可调整 BGM 音量与播放进度

## 本地数据

应用运行后会在 `%LocalAppData%\FanQieZhong\` 生成以下文件：

- `settings.json`：时长与自动开始设置
- `tasks.json`：任务列表（含每个任务的模式、自定义时长列表、完成日期）
- `stats.json`：每日番茄数与专注时长统计

## 已知注意事项

- 字体 `siyuan.otf` 的字体族名为“思源黑体 CN”，`MainWindow.xaml` 中按钮的 `FontFamily` 写法为 `./Font/#思源黑体 CN ExtraLight`，可能无法命中而回退默认字体，建议改为 `FontFamily="./Font/#思源黑体 CN"` 配合 `FontWeight="ExtraLight"`
- 番茄钟结束后 BGM 不会自动停止
- 添加的 BGM 播放列表仅保存在内存中，重启应用后需重新添加
