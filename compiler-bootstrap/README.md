# Circle bootstrap compiler

This is the first executable compiler slice for the Python-style, statically typed Circle syntax. The parser is a temporary .NET 10 bootstrap; its backend writes an x86-64 Windows PE using the project's machine-code PE template. Circle output does not need the .NET runtime. The checked-in `circle-bootstrap.exe` is a single-file, framework-dependent Windows launcher and requires .NET 10 Runtime.

Supported source shape:

```text
def main() -> i32:
    return 42
```

The bootstrap currently accepts exactly one `main` function with no parameters, return type `i32` or `u32`, indented local assignments, and one final return statement. It checks signed `i32` and unsigned `u32` ranges and supports decimal literals, local names, parentheses, unary signs, addition, subtraction, and multiplication with normal precedence. This is a real native-code output slice, not yet the complete Circle compiler; parameters, function calls, runtime variables, control flow, pointers, structs, and other target platforms remain to implement.

```powershell
.\circle-bootstrap.exe build examples\return.cir -o return.exe
.\circle-bootstrap.exe run examples\negative-return.cir
.\circle-bootstrap.exe build examples\locals.cir -o locals.exe
.\circle-bootstrap.exe build examples\precedence.cir -o precedence.exe
```

`run` evaluates the supported static-return program and returns its process exit code. `build` writes a standalone native PE executable.
