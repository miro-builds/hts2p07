namespace Hts2p07;

public enum BitSourceKind { Const0, Const1, PortA, Sfr }

/// <summary>
/// Where one bit of a rebuilt input byte comes from on the P07 board:
/// "0" / "1" (constant), "PAn" (82C55 port A bit n, read on the bus at 0x0F00),
/// "P4.0" / "P1.2" (66207 SFR bit). A leading "!" inverts the bit.
/// </summary>
public readonly record struct BitSource(BitSourceKind Kind, int Bit = 0, byte Sfr = 0, bool Invert = false)
{
    private static readonly Dictionary<string, byte> SfrByName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["P0"] = 0x20, ["P1"] = 0x22, ["P2"] = 0x24, ["P4"] = 0x2C,
    };

    public static BitSource Parse(string text)
    {
        var s = text.Trim();
        var invert = s.StartsWith("!", StringComparison.Ordinal);
        if (invert) s = s.Substring(1).Trim();
        if (s == "0") return new(invert ? BitSourceKind.Const1 : BitSourceKind.Const0);
        if (s == "1") return new(invert ? BitSourceKind.Const0 : BitSourceKind.Const1);
        if (s.Length == 3 && s.StartsWith("PA", StringComparison.OrdinalIgnoreCase) && s[2] is >= '0' and <= '7')
            return new(BitSourceKind.PortA, s[2] - '0', 0, invert);
        var dot = s.IndexOf('.');
        if (dot > 0 && SfrByName.TryGetValue(s.Substring(0, dot), out var sfr)
            && int.TryParse(s.Substring(dot + 1), out var bit) && bit is >= 0 and <= 7)
            return new(BitSourceKind.Sfr, bit, sfr, invert);
        throw new FormatException($"Unknown bit source: \"{text}\" (expected 0, 1, PA0..PA7, P4.0, P1.2..., prefix ! to invert)");
    }

    public override string ToString()
    {
        var sfr = Sfr;
        return (Invert ? "!" : "") + Kind switch
        {
            BitSourceKind.Const0 => "0",
            BitSourceKind.Const1 => "1",
            BitSourceKind.PortA => $"PA{Bit}",
            _ => $"{SfrByName.First(kv => kv.Value == sfr).Key}.{Bit}",
        };
    }
}
