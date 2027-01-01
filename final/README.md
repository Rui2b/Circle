# Circle 最终发行目录

本目录按平台分开保存发行文件。

## Windows x64

`windows/` 包含当前可运行的现代图形安装器：

- `CircleSetup.exe`
- `CircleSetup.dll`
- `CircleSetup.deps.json`
- `CircleSetup.runtimeconfig.json`

安装器使用深色渐变界面，支持 English / 简体中文、安装路径、PATH、进度和完成页。它需要 .NET 10 Desktop Runtime；Circle 编译器负载仍是手写 x86-64 机器码。

## Linux x86-64

`linux/` 当前包含 `CircleSetup-linux-x86_64-bootstrap.hex`。这是 ELF64 机器码引导镜像，只用于验证平台入口和系统调用，尚不是完整编译器或图形安装器。

## macOS x86-64

`macos/` 当前包含 `CircleSetup-macos-x64-bootstrap.hex`。这是 Mach-O x86-64 机器码引导镜像，只用于验证平台入口和系统调用，尚不是完整编译器或图形安装器。
