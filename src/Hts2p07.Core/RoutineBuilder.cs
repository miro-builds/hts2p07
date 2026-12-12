namespace Hts2p07;

/// <summary>
/// Generates the small nX-8/500 routines that rebuild, from the P07 wiring, the input byte the
/// HTS / P28 code expects. Both shapes use only A, DP and C and end with DP = 0x0F00 (82C55 port A),
/// byte mode. Every encoding is one Honda's own code uses, checked against asm662; the tests can
/// disassemble the result with dasm662 and compare it with <see cref="Routine.Asm"/>.
/// <list type="bullet">
/// <item><b>Rotate</b>: <c>MOV DP,#0F00h; CLRB A</c>, then per bit MSB first (leading constant zeros
/// skipped) <c>MB C,src [; XORB PSWH,#80h] ; ROLB A</c>, <c>RT</c>. Best when few bits keep their place.</item>
/// <item><b>Direct</b>: <c>MOV DP,#0F00h; LB A,[DP]</c> (bits already in place are kept), each other
/// bit <c>MB C,src [; XORB PSWH,#80h] ; MB ACC.d,C</c> (sources are always re-read from the port
/// or the SFR, never from A, so the order never matters), then <c>ANDB A,#keep</c>,
/// <c>ORB A,#ones</c>, <c>RT</c>. Best when most bits keep their place.</item>
/// </list>
/// </summary>
public static class RoutineBuilder
{
    public sealed record Routine(byte[] Code, IReadOnlyList<string> Asm);

    /// <summary>The shorter of the two shapes (rotate on a tie).</summary>
    public static Routine Best(IReadOnlyList<BitSource> bits7to0)
    {
        var r = Rotate(bits7to0);
        var d = Direct(bits7to0);
        return d.Code.Length < r.Code.Length ? d : r;
    }

    public static Routine Rotate(IReadOnlyList<BitSource> bits7to0)
    {
        Check(bits7to0);
        var code = new List<byte> { 0x62, 0x00, 0x0F, 0xFA };
        var asm = new List<string> { "MOV DP, #00f00h", "CLRB A" };
        var first = 0;
        while (first < 8 && bits7to0[first].Kind == BitSourceKind.Const0) first++;
        for (var i = first; i < 8; i++)
        {
            var src = bits7to0[i];
            switch (src.Kind)
            {
                case BitSourceKind.Const0: code.Add(0x95); asm.Add("RC"); break;
                case BitSourceKind.Const1: code.Add(0x85); asm.Add("SC"); break;
                default: EmitSourceToCarry(src, code, asm); break;
            }
            code.Add(0x33); asm.Add("ROLB A");
        }
        code.Add(0x01); asm.Add("RT");
        return new Routine(code.ToArray(), asm);
    }

    public static Routine Direct(IReadOnlyList<BitSource> bits7to0)
    {
        Check(bits7to0);
        var code = new List<byte> { 0x62, 0x00, 0x0F, 0xF2 };
        var asm = new List<string> { "MOV DP, #00f00h", "LB A, [DP]" };
        byte keep = 0, ones = 0;
        for (var i = 0; i < 8; i++)
        {
            var bit = 7 - i;
            var src = bits7to0[i];
            switch (src.Kind)
            {
                case BitSourceKind.Const0: break;
                case BitSourceKind.Const1: ones |= (byte)(1 << bit); break;
                case BitSourceKind.PortA when src.Bit == bit && !src.Invert: keep |= (byte)(1 << bit); break;
                default:
                    EmitSourceToCarry(src, code, asm);
                    code.AddRange([0xC5, 0x06, (byte)(0x38 + bit)]); asm.Add($"MB ACC.{bit}, C");
                    keep |= (byte)(1 << bit);
                    break;
            }
        }
        if (keep != 0xFF) { code.AddRange([0xD6, keep]); asm.Add($"ANDB A, #{keep:x3}h"); }
        if (ones != 0) { code.AddRange([0xE6, ones]); asm.Add($"ORB A, #{ones:x3}h"); }
        code.Add(0x01); asm.Add("RT");
        return new Routine(code.ToArray(), asm);
    }

    private static void EmitSourceToCarry(BitSource src, List<byte> code, List<string> asm)
    {
        if (src.Kind == BitSourceKind.PortA)
        {
            code.Add(0xC2); code.Add((byte)(0x28 + src.Bit)); asm.Add($"MB C, [DP].{src.Bit}");
        }
        else
        {
            code.Add(0xC5); code.Add(src.Sfr); code.Add((byte)(0x28 + src.Bit)); asm.Add($"MB C, {SfrName(src.Sfr)}.{src.Bit}");
        }
        if (src.Invert) { code.AddRange([0xA2, 0xF0, 0x80]); asm.Add("XORB PSWH, #080h"); }
    }

    private static void Check(IReadOnlyList<BitSource> bits)
    {
        if (bits.Count != 8) throw new ArgumentException("8 sources expected (bit 7 to bit 0).");
    }

    private static string SfrName(byte sfr) => sfr switch
    {
        0x20 => "P0", 0x22 => "P1", 0x24 => "P2", 0x2C => "P4",
        _ => throw new ArgumentOutOfRangeException(nameof(sfr)),
    };
}
