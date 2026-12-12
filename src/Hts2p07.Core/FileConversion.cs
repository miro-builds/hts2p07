using System.Text;

namespace Hts2p07;

/// <summary>What a ROM file holds, before anything is written: the conversion done in memory, or why it is refused.</summary>
public sealed record Analysis(string Input, ConversionResult? Result, string? Error)
{
    public bool CanConvert => Result is { AlreadyConverted: false };
}

/// <summary>Outcome of writing one conversion: the output and its report, or why nothing was written.</summary>
public sealed record FileConversionOutcome(string Input, string Output, bool Written, string Report, string? Error,
    ConversionResult? Result);

/// <summary>One file in, one <c>_P07.bin</c> and its report out.</summary>
public static class FileConversion
{
    public const string OutputSuffix = "_P07";

    /// <summary>The default output next to the input: <c>&lt;input&gt;_P07.bin</c>.</summary>
    public static string DefaultOutput(string input) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(input))!, Path.GetFileNameWithoutExtension(input) + OutputSuffix + ".bin");

    /// <summary>The report written next to an output.</summary>
    public static string ReportPath(string output) => output + ".report.txt";

    /// <summary>Reads a file and converts it in memory, without writing anything. I/O errors are reported, not thrown.</summary>
    public static Analysis Analyze(string input)
    {
        byte[] bytes;
        try { bytes = File.ReadAllBytes(input); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Analysis(input, null, $"The file cannot be read: {ex.Message}");
        }
        try { return new Analysis(input, P07Converter.Convert(bytes), null); }
        catch (ConversionException ex) { return new Analysis(input, null, ex.Message); }
    }

    /// <summary>Converts <paramref name="input"/> into <paramref name="output"/> (default: next to the input) and writes the
    /// report next to the output. Nothing is written when the conversion is refused. I/O errors are thrown.</summary>
    public static FileConversionOutcome Run(string input, string? output, string toolVersion)
    {
        var bytes = File.ReadAllBytes(input);
        output ??= DefaultOutput(input);
        if (Path.GetFullPath(output).Equals(Path.GetFullPath(input), StringComparison.OrdinalIgnoreCase))
            return new(input, output, false, "", "The output must be a different file from the input.", null);

        ConversionResult result;
        try { result = P07Converter.Convert(bytes); }
        catch (ConversionException ex)
        {
            return new(input, output, false, "", ex.Message, null);
        }

        var report = ConversionReport.Build(toolVersion, input, output, result);
        File.WriteAllBytes(output, result.Output);
        File.WriteAllText(ReportPath(output), report, Encoding.UTF8);
        return new(input, output, true, report, null, result);
    }
}

public static class ConversionReport
{
    /// <summary>The report of a conversion; <paramref name="output"/> is null for a conversion done in memory only. The
    /// calibration line reads the output, whose calibration is the input's (the patch stays below 0x5000).</summary>
    public static string Build(string toolVersion, string input, string? output, ConversionResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"hts2p07 {toolVersion} - HTS 2.22 baserom v1.15 (P28) -> P07 / P1G, patch layout v3");
        sb.AppendLine($"Input:   {input}");
        sb.AppendLine($"Baserom: {r.Base.Name}");
        if (output is not null) sb.AppendLine($"Output:  {output}");
        sb.AppendLine($"Calibration (read only): {P07Converter.CalibrationLine(r.Output)}");
        sb.AppendLine();
        if (r.AlreadyConverted) sb.AppendLine("This ROM is already converted: nothing to change.").AppendLine();
        foreach (var g in r.Sites.GroupBy(s => s.Group))
        {
            sb.AppendLine($"[{g.Key}]");
            foreach (var s in g)
            {
                var st = s.Status switch
                {
                    SiteStatus.AlreadyApplied when s.CheckOnly => "  (checked)",
                    SiteStatus.AlreadyApplied => "  (already applied)",
                    SiteStatus.Upgraded => "  (upgraded from an earlier layout)",
                    _ => "",
                };
                sb.AppendLine($"  0x{s.Address:X4}  {System.Convert.ToHexString(s.Before),-12} -> {System.Convert.ToHexString(s.After),-12}  {s.What}{st}");
                if (s.Address is P07Converter.AtBlockStart or P07Converter.AtPathStart)
                    foreach (var a in s.ExpectedAsm) sb.AppendLine($"              {a}");
            }
        }
        sb.AppendLine();
        sb.AppendLine($"Code bytes changed: {r.ChangedBytes}   Output SHA-256: {r.Sha256}");
        sb.AppendLine();
        foreach (var n in r.Notes) sb.AppendLine((n.Kind == NoteKind.Warning ? "! " : "* ") + n.Text);
        return sb.ToString();
    }
}
