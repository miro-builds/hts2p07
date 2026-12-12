using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Hts2p07.Tests;

/// <summary>
/// Checks on real ROMs, which this repository does not hold. Set <c>HTS2P07_IMAGES</c> to a folder of ROMs: every
/// <c>name.bin</c> with a <c>name.expected.bin</c> beside it must convert to exactly that file, and every other ROM must
/// convert or be refused cleanly. Set <c>HTS2P07_DASM662</c> to dasm662.exe to also disassemble every output and compare
/// the instructions at each place with the ones the converter meant to write. Without the variables these tests do nothing.
/// </summary>
public partial class RealImageTests
{
    private static string? Images => Environment.GetEnvironmentVariable("HTS2P07_IMAGES");

    private static string? Dasm => Environment.GetEnvironmentVariable("HTS2P07_DASM662");

    [Fact]
    public void Real_roms_convert_to_their_expected_images()
    {
        if (Images is not { } folder) return;
        var checkedCount = 0;
        foreach (var path in Directory.GetFiles(folder, "*.bin"))
        {
            if (path.EndsWith(".expected.bin", StringComparison.OrdinalIgnoreCase)) continue;
            var expected = Path.ChangeExtension(path, ".expected.bin");
            var analysis = FileConversion.Analyze(path);
            if (!File.Exists(expected)) continue;
            Assert.True(analysis.Result is not null, $"{Path.GetFileName(path)}: refused: {analysis.Error}");
            Assert.True(File.ReadAllBytes(expected).AsSpan().SequenceEqual(analysis.Result!.Output),
                $"{Path.GetFileName(path)}: the output differs from {Path.GetFileName(expected)}");
            checkedCount++;
        }
        Assert.True(checkedCount > 0, $"No name.bin + name.expected.bin pair in {folder}");
    }

    [Fact]
    public void Every_output_disassembles_as_intended()
    {
        if (Images is not { } folder || Dasm is not { } dasm) return;
        foreach (var path in Directory.GetFiles(folder, "*.bin"))
        {
            if (path.EndsWith(".expected.bin", StringComparison.OrdinalIgnoreCase)) continue;
            var analysis = FileConversion.Analyze(path);
            if (analysis.Result is not { } result) continue;
            var problems = Dasm662(dasm, result.Output, result.Sites);
            Assert.True(problems.Count == 0, $"{Path.GetFileName(path)}:\n  " + string.Join("\n  ", problems));
        }
    }

    [GeneratedRegex(@"^(?:[A-Za-z_][\w]*:)?\s*(?<ins>[A-Z][^;]*?)\s*;\s*(?<addr>[0-9A-F]{4})\s")]
    private static partial Regex LineRx();

    /// <summary>
    /// Disassembles the image with dasm662 (Andy Sloane, BSD licence; code walk from the real vectors) and compares, at
    /// every place, the instructions the disassembler sees with the ones the converter meant to write. Catches a wrong
    /// encoding, a place that is not on an instruction boundary, or a routine the code walk cannot reach.
    /// </summary>
    private static List<string> Dasm662(string dasm662Path, byte[] image, IEnumerable<SiteResult> sites)
    {
        var tmp = Directory.CreateTempSubdirectory("hts2p07-dasm-");
        try
        {
            var bin = Path.Combine(tmp.FullName, "img.bin");
            var asmPath = Path.Combine(tmp.FullName, "img.asm");
            File.WriteAllBytes(bin, image);
            var psi = new ProcessStartInfo(dasm662Path, $"\"{bin}\" \"{asmPath}\"")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            using (var p = Process.Start(psi)!)
            {
                p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd();
                if (!p.WaitForExit(60_000)) { p.Kill(); return ["dasm662: timed out"]; }
            }
            var byAddr = new Dictionary<int, string>();
            foreach (var line in File.ReadLines(asmPath))
            {
                var m = LineRx().Match(line);
                if (!m.Success) continue;
                var ins = Regex.Replace(m.Groups["ins"].Value.Trim(), @"\s+", " ");
                if (ins.StartsWith("DB ") || ins.StartsWith("DW ")) continue;
                byAddr[Convert.ToInt32(m.Groups["addr"].Value, 16)] = ins;
            }
            var problems = new List<string>();
            foreach (var s in sites)
            {
                var addr = s.Address;
                foreach (var expected in s.ExpectedAsm)
                {
                    if (!byAddr.TryGetValue(addr, out var got))
                    {
                        problems.Add($"0x{addr:X4}: no disassembled instruction (expected \"{expected}\")");
                        break;
                    }
                    if (!Same(got, expected))
                        problems.Add($"0x{addr:X4}: dasm662 reads \"{got}\", expected \"{expected}\"");
                    addr = byAddr.Keys.Where(k => k > addr).DefaultIfEmpty(int.MaxValue).Min();
                }
            }
            return problems;
        }
        finally { try { tmp.Delete(true); } catch (IOException) { } }
    }

    private static bool Same(string a, string b) => string.Equals(Norm(a), Norm(b), StringComparison.OrdinalIgnoreCase);

    private static string Norm(string s) => Regex.Replace(s, @"\s+", " ").Replace(" ,", ",").Trim();
}
