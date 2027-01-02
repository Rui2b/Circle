# Circle

Circle 是一个面向系统编程的语言原型。编译器和安装器的新版实现直接维护 x86-64 十六进制机器码。当前可运行目标是 Windows x64；Linux x86-64 和 macOS（x86-64/arm64）已经定义了原生发行契约，但尚未伪称为可运行支持。详见 [跨平台发行设计](docs/platform-support.md)。

## 安装与运行（Windows x64）

双击 [CircleSetup.exe](CircleSetup.exe)，在深色渐变 UI 中选择中文或 English，然后确认安装。安装器将内置的机器码 `circle.exe` 安装到当前用户的 `%LOCALAPPDATA%\Circle`，无需管理员权限。Windows UI 源码位于 [installer](installer)，Linux/macOS UI 源码位于 [installer-crossplatform](installer-crossplatform)。

安装器会将安装目录加入当前用户的 PATH。安装完成后打开一个新终端，即可运行：

```powershell
circle --help
circle run examples\assignment-input.cir
circle build examples\repeat.cir -o repeat.exe
.\repeat.exe
```

如果安装器报告 PATH 更新失败，可用完整路径 `%LOCALAPPDATA%\Circle\circle.exe`，也可手动把安装目录加入用户 PATH。编译产物在启动时检查安装目录，找不到 `circle.exe` 会返回 126。

要卸载，在安装器所在的目录运行 `.\CircleSetup.exe --uninstall`，选择语言并确认。卸载只移除安装的 `circle.exe` 和匹配的用户 PATH 项。

## 语言目标与当前能力

Circle 的目标是 C 级底层控制能力和 Python 风格的易读语法。设计原则与目标语法见 [语言设计目标](docs/language-design.md)。当前编译器仍是早期整数原型，尚不具备指针、函数、模块或内核目标。

新语法的首个可执行切片位于 [compiler-bootstrap](compiler-bootstrap)：它识别带静态返回类型的缩进式 `main`、局部赋值和整数表达式，并生成独立 x86-64 PE。该引导前端暂由 .NET 编写；生成的 Circle 程序是原生机器码。它尚未替换现有 `circle.exe`，参数、函数调用、运行期变量、指针和内核目标仍待实现。

支持 `.cir` 源码、`u8`、`u16`、`u32`、局部变量和赋值、整数算术与位运算、单数字输入、标准输出、条件表达式及固定步长的计数循环。整数支持十进制、二进制、八进制和十六进制，可用 `_` 分组，例如 `1_000` 或 `0B1111_1111`。源码支持以 `#` 或 `//` 开始的行注释。当前语法和限制见 [机器码说明](machine/README.md)，后续工作见 [开发任务清单](ROADMAP.md)。

`cc.exe`、`cc.hex` 和栈语言示例来自早期原型。新版入口为 `circle.exe`。

## 其他平台

Linux 和 macOS 不能直接运行 `CircleSetup.exe` 或 `machine/circle.exe`：它们是 Windows PE 文件。对应平台必须提供 ELF64 或 Mach-O 原生机器码镜像及图形安装器；在这些镜像完成并通过实机测试前，仓库不会把它们标为已支持。三平台的命令和 `.cir` 源文件格式保持一致，发行计划见 [跨平台发行设计](docs/platform-support.md)。
