# Circle 最终发行目录

本目录按平台分开保存发行文件。

## Windows x64

`windows/` 只包含一个可运行的自包含 UI 文件：`CircleSetup.exe`。

安装器使用深色渐变界面，支持 English / 简体中文、安装路径、PATH、进度和完成页。Circle 编译器负载仍是手写 x86-64 机器码。

## Linux x86-64

`linux/` 包含单个 `CircleSetup-linux-amd64.deb`。包内是自包含的跨平台 UI 安装器，使用 Avalonia 绘制完整的语言、欢迎、路径、PATH、进度和完成页面，并携带 Linux ELF64 Circle 负载。

## macOS x86-64

`macos/` 包含单个 `CircleSetup-macos-x64.pkg`。包内是自包含的跨平台 UI 安装器，使用 Avalonia 绘制完整的语言、欢迎、路径、PATH、进度和完成页面，并携带 macOS Mach-O x86-64 Circle 负载。
