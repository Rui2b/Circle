# Circle bootstrap compiler

This is the first executable compiler slice for the Python-style, statically typed Circle syntax. The parser is a temporary .NET 10 bootstrap; its backend writes an x86-64 Windows PE using the project's machine-code PE template. Circle output does not need the .NET runtime. The checked-in `circle-bootstrap.exe` is a single-file, framework-dependent Windows launcher and requires .NET 10 Runtime.

Supported source shape:

```text
def main() -> i32:
    return 42
```

The bootstrap currently accepts exactly one `main` function, no parameters, return type `i32` or `u32`, and one decimal integer return statement indented by four spaces. Signed `i32` values and the full `u32` range are checked. This is a real native-code output slice, not yet the complete Circle compiler; parameters, calls, locals, expressions, pointers, structs, and other target platforms remain to implement.

```powershell
.\circle-bootstrap.exe build examples\return.cir -o return.exe
.\circle-bootstrap.exe run examples\negative-return.cir
```

`run` compiles to a temporary native PE and returns the program's process exit code. `build` writes a standalone PE executable.
