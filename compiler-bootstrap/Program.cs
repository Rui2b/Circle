using System.Buffers.Binary;
using System.Globalization;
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
                string temp = Path.Combine(Path.GetTempPath(), $"circle-bootstrap-{Guid.NewGuid():N}.exe");
                try
                {
                    CompileFile(args[1], temp);
                    using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(temp) { UseShellExecute = false });
                    process!.WaitForExit();
                    return process.ExitCode;
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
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

            if (i == headerIndex + 1)
            {
                int indent = FirstNonSpace(lines[i]);
                if (indent != 4)
                    throw new SourceError(i + 1, indent + 1, "expected an indented function body (four spaces)");
                string body = line.Trim();
                if (!body.StartsWith("return ", StringComparison.Ordinal))
                    throw new SourceError(i + 1, indent + 1, "expected a return statement");
                returnExpression = body[7..].Trim();
                if (returnExpression.Length == 0)
                    throw new SourceError(i + 1, indent + 8, "expected an integer return value");
                returnIndex = i;
                continue;
            }

            throw new SourceError(i + 1, FirstNonSpace(lines[i]) + 1, "this bootstrap compiler accepts one main function and one return statement");
        }

        if (headerIndex < 0) throw new SourceError(1, 1, "missing main function");
        if (returnIndex < 0) throw new SourceError(headerIndex + 2, 5, "missing return statement");

        string expression = returnExpression;
        int comment = expression.IndexOf('#');
        if (comment >= 0) expression = expression[..comment].Trim();
        if (expression.StartsWith("-", StringComparison.Ordinal))
        {
            if (returnType != "i32" || !uint.TryParse(expression[1..], NumberStyles.None, CultureInfo.InvariantCulture, out uint magnitude) || magnitude > 2147483648u)
                throw new SourceError(returnIndex + 1, FirstNonSpace(lines[returnIndex]) + 8, "signed i32 return value is out of range");
            return unchecked(0u - magnitude);
        }

        if (!uint.TryParse(expression, NumberStyles.None, CultureInfo.InvariantCulture, out uint value))
            throw new SourceError(returnIndex + 1, FirstNonSpace(lines[returnIndex]) + 8, "expected a decimal integer literal");
        if (returnType == "i32" && value > int.MaxValue)
            throw new SourceError(returnIndex + 1, FirstNonSpace(lines[returnIndex]) + 8, "i32 return value is out of range");
        return value;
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
