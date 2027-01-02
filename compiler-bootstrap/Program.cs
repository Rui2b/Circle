using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace CircleBootstrap;

internal static class Program
{
    private const int FileAlignment = 0x200;
    private const int SectionAlignment = 0x1000;
    private const ulong ImageBase = 0x140000000;
    private const uint TextRva = 0x1000;
    private const uint ImportRva = 0x2000;

    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] is "--help" or "help")
        {
            Console.WriteLine("circle-bootstrap build FILE.cir -o FILE.exe | run FILE.cir");
            return 0;
        }

        try
        {
            if (args.Length == 2 && args[0] == "run")
            {
                string source = File.ReadAllText(args[1], Encoding.UTF8);
                return unchecked((int)ParseMainReturn(source));
            }

            if (args.Length == 4 && args[0] == "build" && args[2] == "-o")
            {
                CompileFile(args[1], args[3]);
                return 0;
            }

            Console.Error.WriteLine("Usage: circle-bootstrap build FILE.cir -o FILE.exe | run FILE.cir");
            return 1;
        }
        catch (SourceError error)
        {
            Console.Error.WriteLine($"{error.Line}:{error.Column}: {error.Message}");
            return 1;
        }
        catch (IOException error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static void CompileFile(string sourcePath, string outputPath)
    {
        string source = File.ReadAllText(sourcePath, Encoding.UTF8);
        uint result = ParseMainReturn(source);
        byte[] image = BuildPe(result);
        string fullOutput = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullOutput)!);
        string temporary = fullOutput + ".circle-tmp";
        File.WriteAllBytes(temporary, image);
        File.Move(temporary, fullOutput, true);
    }

    private static uint ParseMainReturn(string source)
    {
        string[] lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        int headerIndex = -1;
        int returnIndex = -1;
        string returnExpression = "";
        string returnType = "";
        var locals = new Dictionary<string, BigInteger>(StringComparer.Ordinal);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = StripComment(lines[i]);
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (headerIndex < 0)
            {
                if (!line.StartsWith("def main() -> ", StringComparison.Ordinal) || !line.EndsWith(':'))
                    throw new SourceError(i + 1, FirstNonSpace(lines[i]) + 1, "expected 'def main() -> i32:'");

                returnType = line[14..^1].Trim();
                if (returnType is not "i32" and not "u32")
                    throw new SourceError(i + 1, FirstNonSpace(lines[i]) + 15, "main return type must be i32 or u32");
                headerIndex = i;
                continue;
            }

            int indent = FirstNonSpace(lines[i]);
            if (indent != 4)
                throw new SourceError(i + 1, indent + 1, "expected an indented function body (four spaces)");
            string body = line.Trim();
            if (returnIndex >= 0)
                throw new SourceError(i + 1, indent + 1, "return must be the last statement in main");
            if (body.StartsWith("return ", StringComparison.Ordinal))
            {
                returnExpression = body[7..].Trim();
                if (returnExpression.Length == 0)
                    throw new SourceError(i + 1, indent + 8, "expected an integer return value");
                returnIndex = i;
                continue;
            }

            int equals = body.IndexOf('=');
            if (equals < 0)
                throw new SourceError(i + 1, indent + 1, "expected a variable assignment or return statement");
            string left = body[..equals].Trim();
            string expression = body[(equals + 1)..].Trim();
            if (expression.Length == 0)
                throw new SourceError(i + 1, indent + equals + 2, "expected an integer expression");

            string name;
            string? declaredType = null;
            int colon = left.IndexOf(':');
            if (colon >= 0)
            {
                name = left[..colon].Trim();
                declaredType = left[(colon + 1)..].Trim();
                if (declaredType is not "i32" and not "u32")
                    throw new SourceError(i + 1, indent + colon + 2, "local type must be i32 or u32");
            }
            else name = left;
            if (!IsIdentifier(name))
                throw new SourceError(i + 1, indent + 1, "invalid local variable name");
            if (locals.ContainsKey(name))
                throw new SourceError(i + 1, indent + 1, "duplicate local variable");

            var parser = new ExpressionParser(expression, locals, i + 1, indent + equals + 2);
            BigInteger value = parser.Parse();
            string type = declaredType ?? (value < 0 || value <= int.MaxValue ? "i32" : "u32");
            if (!Fits(value, type))
                throw new SourceError(i + 1, indent + equals + 2, $"value is out of range for {type}");
            locals.Add(name, value);
        }

        if (headerIndex < 0) throw new SourceError(1, 1, "missing main function");
        if (returnIndex < 0) throw new SourceError(headerIndex + 2, 5, "missing return statement");

        int returnColumn = FirstNonSpace(lines[returnIndex]) + 8;
        var returnParser = new ExpressionParser(returnExpression, locals, returnIndex + 1, returnColumn);
        BigInteger result = returnParser.Parse();
        if (!Fits(result, returnType))
            throw new SourceError(returnIndex + 1, returnColumn, $"return value is out of range for {returnType}");
        return unchecked((uint)(long)result);
    }

    private static bool Fits(BigInteger value, string type) => type == "i32"
        ? value >= int.MinValue && value <= int.MaxValue
        : value >= BigInteger.Zero && value <= uint.MaxValue;

    private static bool IsIdentifier(string name)
    {
        if (name.Length is < 1 or > 32 || !(name[0] is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '_')) return false;
        return name.Skip(1).All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_');
    }

    private sealed class ExpressionParser(string text, IReadOnlyDictionary<string, BigInteger> locals, int line, int baseColumn)
    {
        private int position;

        public BigInteger Parse()
        {
            BigInteger value = ParseAddSub();
            SkipSpaces();
            if (position != text.Length) Fail("unexpected character in expression");
            if (value < int.MinValue || value > uint.MaxValue) Fail("integer expression is out of range");
            return value;
        }

        private BigInteger ParseAddSub()
        {
            BigInteger value = ParseMultiply();
            while (true)
            {
                SkipSpaces();
                if (Take('+')) value += ParseMultiply();
                else if (Take('-')) value -= ParseMultiply();
                else return value;
                CheckIntermediate(value);
            }
        }

        private BigInteger ParseMultiply()
        {
            BigInteger value = ParseUnary();
            while (true)
            {
                SkipSpaces();
                if (!Take('*')) return value;
                value *= ParseUnary();
                CheckIntermediate(value);
            }
        }

        private BigInteger ParseUnary()
        {
            SkipSpaces();
            if (Take('+')) return ParseUnary();
            if (Take('-'))
            {
                BigInteger value = -ParseUnary();
                CheckIntermediate(value);
                return value;
            }
            return ParsePrimary();
        }

        private BigInteger ParsePrimary()
        {
            SkipSpaces();
            if (Take('('))
            {
                BigInteger nested = ParseAddSub();
                SkipSpaces();
                if (!Take(')')) Fail("expected ')'");
                return nested;
            }
            if (position >= text.Length) Fail("expected an integer expression");
            if (char.IsAsciiDigit(text[position]))
            {
                int start = position;
                while (position < text.Length && char.IsAsciiDigit(text[position])) position++;
                if (!BigInteger.TryParse(text.AsSpan(start, position - start), NumberStyles.None, CultureInfo.InvariantCulture, out BigInteger number))
                    Fail("invalid integer literal");
                if (number > uint.MaxValue) Fail("integer literal is out of range");
                return number;
            }
            if (text[position] is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '_')
            {
                int start = position++;
                while (position < text.Length && (char.IsAsciiLetterOrDigit(text[position]) || text[position] == '_')) position++;
                string name = text[start..position];
                if (!locals.TryGetValue(name, out BigInteger value)) Fail($"unknown local '{name}'");
                return value;
            }
            Fail("expected an integer expression");
            return BigInteger.Zero;
        }

        private void CheckIntermediate(BigInteger value)
        {
            if (value < int.MinValue || value > uint.MaxValue) Fail("integer expression is out of range");
        }

        private bool Take(char expected)
        {
            if (position < text.Length && text[position] == expected) { position++; return true; }
            return false;
        }

        private void SkipSpaces() { while (position < text.Length && text[position] == ' ') position++; }
        private void Fail(string message) => throw new SourceError(line, baseColumn + position, message);
    }

    private static string StripComment(string line)
    {
        int hash = line.IndexOf('#');
        int slash = line.IndexOf("//", StringComparison.Ordinal);
        int end = hash < 0 ? slash : slash < 0 ? hash : Math.Min(hash, slash);
        return (end < 0 ? line : line[..end]).TrimEnd();
    }

    private static int FirstNonSpace(string line)
    {
        int i = 0;
        while (i < line.Length && line[i] == ' ') i++;
        return i;
    }

    private static byte[] BuildPe(uint exitCode)
    {
        using Stream resource = typeof(Program).Assembly.GetManifestResourceStream("CircleBootstrap.exit-template.hex")
            ?? throw new IOException("PE template is missing.");
        using var reader = new StreamReader(resource, Encoding.ASCII);
        string hex = string.Concat(reader.ReadToEnd().Where(Uri.IsHexDigit));
        byte[] image = new byte[hex.Length / 2];
        for (int i = 0; i < image.Length; i++)
            image[i] = byte.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        // Keep the validated PE headers/import table, and replace the entry with
        // `sub rsp, 0x428; mov ecx, imm32; call [ExitProcess]`.
        image[0x200] = 0x48; image[0x201] = 0x81; image[0x202] = 0xEC;
        image[0x203] = 0x28; image[0x204] = 0x04; image[0x205] = 0; image[0x206] = 0;
        image[0x207] = 0xB9;
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x208, 4), exitCode);
        image[0x20C] = 0xFF; image[0x20D] = 0x15;
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x20E, 4), 0x14E);
        image[0x212] = 0xCC;
        return image;
    }

    private sealed class SourceError(int line, int column, string message) : Exception(message)
    {
        public int Line { get; } = line;
        public int Column { get; } = column;
    }
}
