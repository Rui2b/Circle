# Circle 跨平台发行设计

这份文档把 `Circle_Windows_Installer_UIUX.zip` 中的界面参考转换成三平台共同的安装协议。压缩包只包含 10 张 PNG，没有可执行程序或文字安装说明；因此图片是视觉与流程参考，不能直接作为安装器实现。

## 统一用户体验

三个系统的安装器 UI 都必须按同一状态机运行：

1. 语言选择：English / 简体中文。
2. 欢迎页：显示 Circle logo、版本和目标平台。
3. 安装位置：显示默认路径，并允许用户更改。
4. PATH 选项：默认勾选，把 `circle` 命令加入当前用户的 PATH。
5. 安装进度：复制编译器、安装器资源和示例，然后验证文件完整性。
6. 完成页：显示安装目录、`circle --help` 示例和关闭按钮。

窗口使用图片中的深色蓝紫渐变、白色圆角按钮和清晰的双语文案。语言选择后，继续、取消、安装进度和完成页不能混用两种语言。取消或关闭窗口不得留下半安装目录；复制失败必须回滚临时文件。

## 平台产物矩阵

| 平台 | 原生格式 | 发行入口 | 默认用户安装位置 | 命令入口 | 当前状态 |
| --- | --- | --- | --- | --- | --- |
| Windows x86-64 | PE32+ | `CircleSetup.exe` | `%LOCALAPPDATA%\\Circle` | `circle ...` | 已有可运行机器码实现 |
| Linux x86-64 | ELF64 | `CircleSetup-linux-x86_64` | `$HOME/.local/share/circle`，命令链接到 `$HOME/.local/bin/circle` | `circle ...` | 已交付机器码引导程序；完整编译器/安装器仍在实现 |
| macOS x86-64/arm64 | Mach-O（分别签名，或 universal 2） | `CircleSetup-macos-universal` | `$HOME/Library/Application Support/Circle`，命令链接到 `$HOME/.local/bin/circle` | `circle ...` | 已交付 x86-64 机器码引导程序；arm64 和完整安装器仍在实现 |

PE、ELF 和 Mach-O 不是可互换的文件格式。每个平台必须有自己的手写机器码镜像；Windows 的 `circle.exe` 不能在 Linux 或 macOS 上伪装成支持版本。当前仓库把 Windows 目标标记为可运行；Linux 和 macOS x86-64 现有机器码文件是启动验证程序，只输出平台引导信息，不能冒充完整编译器或安装器支持。

## PATH 与权限

- Windows 只修改当前用户的 `HKCU\\Environment\Path`，不要求管理员权限。
- Linux 只创建当前用户的 `$HOME/.local/bin/circle`，不写 `/usr/bin`，不修改系统范围配置。
- macOS 只创建当前用户的 `$HOME/.local/bin/circle`，不写 `/usr/local/bin`，也不修改系统范围配置。
- 如果用户取消 PATH 选项，安装仍可完成，完成页必须给出绝对路径和手动配置提示。
- 卸载只删除 Circle 自己创建的文件和精确匹配的 PATH 项，保留用户的其他文件与 PATH 内容。

## 原生机器码交付顺序

1. 保持现有 Windows PE 编译器和安装器作为回归基线。
2. 用同一套 `.cir` 语义手写 Linux ELF64 编译器入口、最小运行时和图形安装器。
3. 在 x86-64 macOS 上完成 Mach-O 版本，再补 arm64 指令镜像并做 universal 发行包。
4. 三平台都通过同一组 `.cir` 示例、错误码、PATH、取消、重复安装和卸载测试后，才把平台状态改为“已支持”。

## 完成标准

平台支持不是“能启动安装窗口”就算完成。每个平台至少要有：

- 原生格式可被系统加载器接受的 `circle` 可执行文件；
- UI 安装器，包含上述六个页面和中英文切换；
- `circle --help`、`circle run`、`circle build` 的真实运行测试；
- 干净用户、重复安装、取消、PATH 保留和卸载测试；
- 对应机器码十六进制源文件，以及从十六进制重建并逐字节核对的记录。
