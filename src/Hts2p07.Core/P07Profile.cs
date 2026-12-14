namespace Hts2p07;

/// <summary>
/// Board description: how the P07 wiring maps onto the inputs the HTS / P28 code reads, and which groups of the patch
/// are laid. The values come from the Honda code of the P07-G01 (66207 mask 252); every input tested on a P07-G02
/// (66207 mask 316) on the bench behaved the same. The program always uses the defaults; the groups can be switched off
/// one by one in the tests, for diagnosis.
/// </summary>
public sealed class P07Profile
{
    /// <summary>Byte the P28 board reads at 0x4700 (before XOR 0x1A), bit 7 first.
    /// bit0 starter (STS), bit1 VTEC pressure switch, bit2 A/C request, bit4 input "211.4",
    /// bits 3/5/6/7 idle.</summary>
    public string[] Buffer4700 { get; init; } = ["0", "0", "0", "PA1", "1", "PA3", "PA4", "P4.0"];

    /// <summary>Byte the P28 board reads on 82C55 port A (before XOR 0x38), bit 7 first.
    /// bit7 service check, bit6 heater feedback (mirrors the P1.2 command), bit5 same as P28,
    /// bit3 input "210.3" (PA2 on the P07), bits 4/2/1/0 idle.</summary>
    public string[] PortA { get; init; } = ["PA7", "P1.2", "PA5", "1", "PA2", "0", "0", "0"];

    /// <summary>Carry value read for port A bit 2 on the path at 0x27F1 (0x27F7). Used only with <see cref="D10"/> off:
    /// the D10 group cuts the whole path.</summary>
    public string AtPathPa2 { get; init; } = "0";

    /// <summary>Initial port B / port C values (82C55), as the P07-G01 code sets them.</summary>
    public int InitPortB { get; init; } = 0xFB;
    public int InitPortC { get; init; } = 0xC8;

    /// <summary>The switches are read where the P07 wires them.</summary>
    public bool Inputs { get; init; } = true;

    /// <summary>P4.0 is an input again (the starter), and the crank phase bit moves to PC7.</summary>
    public bool Phase { get; init; } = true;

    /// <summary>The HTS block at 0x4895-0x48C0, useless on the P07, is skipped (it holds the two switch routines).</summary>
    public bool AtLink { get; init; } = true;

    /// <summary>The 82C55 initial values of the P07, and the output bit the P07 does not drive left alone.</summary>
    public bool Outputs { get; init; } = true;

    /// <summary>D10 (ELD) is read from ADC channel 5, where the P07 / P1G boards wire it. Off = layout v2 (an earlier private build),
    /// where D10 reads 0 V.</summary>
    public bool D10 { get; init; } = true;

    public void Validate()
    {
        if (Buffer4700.Length != 8 || PortA.Length != 8)
            throw new InvalidDataException("buffer4700 and portA must have 8 entries (bit 7 to bit 0).");
        foreach (var s in Buffer4700.Concat(PortA)) BitSource.Parse(s);
        var pa2 = BitSource.Parse(AtPathPa2);
        if (pa2.Kind is not (BitSourceKind.Const0 or BitSourceKind.Const1))
            throw new InvalidDataException("atPathPa2 must be 0 or 1.");
        if (InitPortB is < 0 or > 255 || InitPortC is < 0 or > 255)
            throw new InvalidDataException("initPortB / initPortC: one byte (0-255).");
        if (Inputs && !Phase)
            throw new InvalidDataException("inputs requires phase: without it P4.0 stays an output and the starter cannot be read.");
        if (Phase && !AtLink)
            throw new InvalidDataException("phase requires atLink: otherwise the block at 0x4895 overwrites PC7, which carries the phase bit.");
        if (Phase && Buffer4700.Concat(PortA).Any(s => BitSource.Parse(s) is { Kind: BitSourceKind.Sfr, Sfr: 0x22, Bit: 7 }))
            throw new InvalidDataException("P1.7 carries the phase bit: it cannot be an input source.");
    }
}
