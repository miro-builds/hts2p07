using System.Security.Cryptography;
using System.Text;

namespace Hts2p07;

/// <summary>Status of one patch site after a conversion.</summary>
public enum SiteStatus { Applied, Upgraded, AlreadyApplied }

public sealed record SiteResult(int Address, byte[] Before, byte[] After, string Group, string What,
    IReadOnlyList<string> ExpectedAsm, SiteStatus Status)
{
    /// <summary>A place whose bytes the patch keeps as the baserom has them: checked, changed only on an image of an
    /// earlier layout that had changed it.</summary>
    public bool CheckOnly { get; init; }
}

/// <summary>How much a note matters to the user.</summary>
public enum NoteKind { Info, Warning }

public sealed record Note(NoteKind Kind, string Text);

/// <summary>Which earlier hts2p07 layout the input carried, if any.</summary>
public enum EarlierLayout
{
    /// <summary>A plain HTS 2.22 ROM, or one already converted by this version.</summary>
    None,

    /// <summary>Pre-release layout v1: the routines in the free areas at 0x5017 and 0x5F23.</summary>
    V1,

    /// <summary>Layout v2 (an earlier private build): D10 reads 0 V on a P07 / P1G board.</summary>
    V2,

    /// <summary>Layout v4 (an earlier private build, and a test build after it): the O2 heater code changed. On a P07 board the change
    /// made no difference to the pin A6, so the baserom's heater code is put back.</summary>
    V4,
}

public sealed record ConversionResult(byte[] Output, BaseInfo Base, IReadOnlyList<SiteResult> Sites,
    IReadOnlyList<Note> Notes, RoutineBuilder.Routine Buffer4700Routine, RoutineBuilder.Routine PortARoutine,
    EarlierLayout Earlier, byte O2Input)
{
    public bool AlreadyConverted => Sites.All(s => s.Status == SiteStatus.AlreadyApplied);
    public bool Upgraded => Earlier != EarlierLayout.None;
    public int ChangedBytes => Sites.Where(s => s.Status != SiteStatus.AlreadyApplied)
        .Sum(s => s.Before.Zip(s.After).Count(p => p.First != p.Second));
    public string Sha256 => System.Convert.ToHexString(SHA256.HashData(Output)).ToLowerInvariant();
    public bool O2InputIsEgrD12 => O2Input == P07Converter.O2InputEgrD12;
    public string O2InputName => P07Converter.O2InputName(O2Input);
}

public sealed class ConversionException(string message) : Exception(message);

/// <param name="Name">What the image is, for the user.</param>
/// <param name="AlternateBuild">The other known build of baserom v1.15, which differs from the HTS 2.22 basemaps at
/// 0x0057, 0x187A-0x187B and 0x5985 only (none of them touched here).</param>
public sealed record BaseInfo(string Name, bool AlternateBuild);

/// <summary>
/// Turns a ROM made by HTS 2.22 on baserom v1.15 (the "Honda Tuning Suite Main Baserom" the Basemap Creator offers)
/// into a ROM for the P07 / P1G lean-burn boards, still a baserom v1.15 ROM that HTS 2.22 opens and tunes as usual.
/// Older baseroms (v1.10 legacy, eCtune v1.00 / v1.01) are refused.
///
/// <para>Layout v3 = layout v2 (the switches, the crank phase, the A/T link and the 82C55 outputs; bench-tested on a
/// P07-G02) + D10 (ELD) on ADC channel 5, the same bytes as the last private builds. The O2 heater code of the
/// baserom is left as it is: layout v4 changed it to take the pin A6 over, and on a bench P07 neither that change nor
/// the opposite one made any difference to A6, so A6 is not driven by the code HTS runs. An image of layout v4,
/// or of a test build after it, gets the baserom's heater code back.</para>
///
/// <para>Every changed byte lies in 0x0000-0x4FFF, i.e. in the 4 KB blocks 0-4 of a ROM emulator, which hold no HTS
/// calibration (it starts at 0x5F55). A live edit only rewrites calibration blocks, so it can never remove the patch.
/// The two switch routines live in the A/T link code at 0x4895-0x48C0, which the P07 cannot use (no A/T unit): it
/// becomes <c>J 48C1h</c> (the port C refresh is kept) + routines. The D10 scan routine lives in the A/T-only path at
/// 0x27F1, cut with <c>SJ 2816h</c>.</para>
///
/// <para>Every site is checked against its exact original bytes first. A site already holding the new bytes is
/// "already applied"; one holding the bytes of an earlier hts2p07 layout is "upgraded" (layout v1: routines at 0x5017 /
/// 0x5F23, whose areas go back to 0xFF; layout v2: the A/T-only path still there with its port A read replaced, which
/// gets the D10 cut; layout v4: the heater places, put back as the baserom has them). Anything else at a site aborts the whole
/// conversion and nothing is written.</para>
/// </summary>
public static class P07Converter
{
    public const int RomSize = 0x8000;

    /// <summary>The highest address the patch may write, plus one: the 4 KB blocks 0 to 4.</summary>
    public const int PatchLimit = 0x5000;

    /// <summary>A/T link block of HTS (0x4895 up to, not including, the port C refresh at 0x48C1).</summary>
    public const int AtBlockStart = 0x4895, AtBlockEnd = 0x48C1;
    public const int Buffer4700RoutineAddress = AtBlockStart + 3;
    private const string AtBlockOriginal =
        "62000FF2" + "63B4AAC7" + "63B4AAC7" + "F5A2CE06" + "F9B4AA10" + "D5EC" + "F5A2" + "C601" + "CE04" +
        "E5EA" + "D4A8" + "E4A8" + "63" + "C5223F" + "63" + "C5223B" + "D4A8";

    /// <summary>A/T-only path (0x27F1 up to, not including, 0x2816), cut for the D10 scan routine.</summary>
    public const int AtPathStart = 0x27F1, AtPathEnd = 0x2816, D10ScanRoutineAddress = AtPathStart + 2;
    private const string AtPathOriginal = "DE2722EF141F62000FC22AC4320EC4323EC903A2F080CD10C5C5C00DC803EF3307C4FC980A";

    /// <summary>Layout v2's site inside the A/T-only path (port A bit 2 read replaced by a constant).</summary>
    private const int AtPathPa2Site = 0x27F7;

    /// <summary>Drive of the O2 heater output bit (P1.2, copied to the 82C55 PC2), 0x0FEA-0x1000: the part for an output
    /// list (0x0FEA-0x0FF4), then the heater state (0x0FF5-0x1000).</summary>
    public const int HeaterDriveAddress = 0x0FEA, HeaterStateAddress = 0x0FF5;
    private const string HeaterSelectorDrive = "CD0872C22AA2F080CB0D85";
    private const string HeaterStateOriginal = "DE1E09DA2106C5B82AA2F080";

    /// <summary>What layout v4 left at 0x0FEA-0x0FF4.</summary>
    private const string Hts2p07V13SelectorDrive = "CD1572C22A000000CB0DFF";

    /// <summary>What a test build after layout v4 left at 0x0FF5-0x1000: SJ 1001h, then 0xFF.</summary>
    private const string TestBuildHeaterState = "CB0AFFFFFFFFFFFFFFFFFFFF";

    /// <summary>A2F080 (complement the carry), as dasm662 writes it.</summary>
    private const string HeaterInvertAsm = "XORB PSWH, #080h";

    /// <summary>Pre-release v1 layout: routines in the 0xFF padding at 0x5017 and 0x5F23.</summary>
    public const int V1Buffer4700RoutineAddress = 0x5017, V1PortARoutineAddress = 0x5F23, V1FreeBlockLength = 35;

    // Signature, version digits, and a fragment of the baserom's program that identifies it.
    private const int DigitsAddress = 0x7FEF, SignatureAddress = 0x7FF2;
    private const string Signature = "HONDATUNESUITE";
    public const int IdentityAddress = 0x0551;
    private const string IdentityBytes = "00CA03B53281A2E0";

    // Calibration bytes, read only for the report and the notes.
    private const int CalCloseloopO2 = 0x6111, CalVtecEnable = 0x61F2, CalAutoA = 0x61F3, CalO2Heater = 0x61F4;

    /// <summary>Close Loop > O2 Input: 0 = ELD (d10), 1 = EGR (d12), 2 = B6, 3 = O2 (d14).</summary>
    public const int CalO2Input = 0x5FDE;
    public const byte O2InputEgrD12 = 1;
    private static readonly string[] O2InputNames = ["ELD (d10)", "EGR (d12)", "B6", "O2 (d14)"];

    public static string O2InputName(byte value) => value < O2InputNames.Length ? O2InputNames[value] : $"0x{value:X2}";

    internal sealed record Site(int Address, byte[] Original, byte[] Replacement, string Group, string What,
        string[] Asm, IReadOnlyList<byte[]> Legacy);

    /// <summary>Checks the size, the HTS signature, the version digits 1.15 and a fragment of the baserom's program, and
    /// names the baserom. The site checks in <see cref="Convert"/> are what reject any other code.</summary>
    public static BaseInfo DetectBaserom(byte[] rom)
    {
        if (rom.Length != RomSize)
            throw new ConversionException($"The file has {rom.Length:N0} bytes; a ROM of the MSM66207 has 32,768 bytes.");
        if (Encoding.ASCII.GetString(rom, SignatureAddress, Signature.Length) != Signature)
            throw new ConversionException($"No HTS signature (\"{Signature}\" at 0x{SignatureAddress:X4}): this is not a ROM made by HTS.");
        var version = $"{rom[DigitsAddress]}.{rom[DigitsAddress + 1]}{rom[DigitsAddress + 2]}";
        if (rom[DigitsAddress] != 1 || rom[DigitsAddress + 1] != 1 || rom[DigitsAddress + 2] != 5)
            throw new ConversionException(
                $"This ROM is on baserom v{version}. hts2p07 converts ROMs made by HTS 2.22 on baserom v1.15 only.");
        if (!rom.AsSpan(IdentityAddress, IdentityBytes.Length / 2).SequenceEqual(Hex(IdentityBytes)))
            throw new ConversionException(
                $"The program at 0x{IdentityAddress:X4} is not the one of HTS 2.22 baserom v1.15, although the ROM carries its " +
                "version digits. hts2p07 converts ROMs made by HTS 2.22 on baserom v1.15 only.");
        var alternate = !(rom[0x187A] == 0x14 && rom[0x187B] == 0x5F);
        return new BaseInfo(alternate ? "HTS 2.22 baserom v1.15 (alternate build)" : "HTS 2.22 baserom v1.15", alternate);
    }

    /// <summary>Converts with the default profile.</summary>
    public static ConversionResult Convert(byte[] input) => Convert(input, new P07Profile());

    public static ConversionResult Convert(byte[] input, P07Profile profile)
    {
        profile.Validate();
        var baseInfo = DetectBaserom(input);
        var rom = (byte[])input.Clone();
        var plan = Plan(profile, out var r4700, out var rPortA);

        // Check everything first, write nothing on any mismatch.
        var results = new List<SiteResult>();
        foreach (var site in plan)
        {
            var current = rom.AsSpan(site.Address, site.Original.Length).ToArray();
            SiteStatus status;
            if (current.AsSpan().SequenceEqual(site.Replacement)) status = SiteStatus.AlreadyApplied;
            else if (current.AsSpan().SequenceEqual(site.Original)) status = SiteStatus.Applied;
            else if (site.Legacy.Any(l => current.AsSpan().SequenceEqual(l))) status = SiteStatus.Upgraded;
            else throw new ConversionException(
                $"At 0x{site.Address:X4} the ROM holds {System.Convert.ToHexString(current)} where HTS 2.22 baserom v1.15 has " +
                $"{System.Convert.ToHexString(site.Original)} ({site.What}). The program of this ROM was modified, so hts2p07 " +
                "cannot convert it safely. Nothing was written.");
            results.Add(new SiteResult(site.Address, current, site.Replacement, site.Group, site.What, site.Asm, status)
                { CheckOnly = site.Original.AsSpan().SequenceEqual(site.Replacement) });
        }

        // v1 routine areas: free them again (the call sites written above no longer use them). Only our own v1 routines
        // are erased. Anything else found there belongs to another modification of the baserom: it is left untouched
        // and reported.
        var v1Routine4700 = RoutineBuilder.Rotate(profile.Buffer4700.Select(BitSource.Parse).ToList()).Code;
        var v1RoutinePortA = RoutineBuilder.Rotate(profile.PortA.Select(BitSource.Parse).ToList()).Code;
        var foreignAreas = new List<int>();
        var v1Erased = false;
        foreach (var (addr, v1) in new[] { (V1Buffer4700RoutineAddress, v1Routine4700), (V1PortARoutineAddress, v1RoutinePortA) })
        {
            var area = rom.AsSpan(addr, V1FreeBlockLength);
            if (area.IndexOfAnyExcept((byte)0xFF) < 0) continue;              // already free
            var looksV1 = area[..v1.Length].SequenceEqual(v1) && area[v1.Length..].IndexOfAnyExcept((byte)0xFF) < 0;
            if (!looksV1)
            {
                foreignAreas.Add(addr);
                continue;
            }
            if (!profile.Inputs)
                throw new ConversionException("Image converted with layout v1: the upgrade needs the \"inputs\" group. Nothing was written.");
            results.Add(new SiteResult(addr, area.ToArray(), Ff(V1FreeBlockLength), "v1 upgrade",
                "Old v1 routine erased (area given back to HTS)", [], SiteStatus.Upgraded));
            v1Erased = true;
        }

        foreach (var r in results)
            r.After.CopyTo(rom, r.Address);
        for (var i = PatchLimit; i < RomSize; i++)
            if (rom[i] != input[i] && !IsV1Area(i))
                throw new InvalidOperationException($"Write at 0x{i:X4}, outside blocks 0-4: refused.");

        var earlier = Earlier(results, v1Erased);
        var notes = Notes(rom, profile, results, earlier, foreignAreas);
        return new ConversionResult(rom, baseInfo, results, notes, r4700, rPortA, earlier, rom[CalO2Input]);

        static bool IsV1Area(int i) =>
            i >= V1Buffer4700RoutineAddress && i < V1Buffer4700RoutineAddress + V1FreeBlockLength ||
            i >= V1PortARoutineAddress && i < V1PortARoutineAddress + V1FreeBlockLength;
    }

    /// <summary>The calibration values the report shows (read only).</summary>
    public static string CalibrationLine(byte[] rom) =>
        $"AutoA 0x61F3 = 0x{rom[CalAutoA]:X2}, CloseloopO2 0x6111 = 0x{rom[CalCloseloopO2]:X2}, O2Heater 0x61F4 = 0x{rom[CalO2Heater]:X2}, " +
        $"VtecEnable 0x61F2 = 0x{rom[CalVtecEnable]:X2}, O2Input 0x5FDE = 0x{rom[CalO2Input]:X2} ({O2InputName(rom[CalO2Input])})";

    /// <summary>Every place of the patch for a profile, with its original bytes, its new bytes and the bytes earlier
    /// layouts left there.</summary>
    internal static List<Site> Plan(P07Profile profile, out RoutineBuilder.Routine r4700, out RoutineBuilder.Routine rPortA)
    {
        var b4700 = profile.Buffer4700.Select(BitSource.Parse).ToList();
        var portA = profile.PortA.Select(BitSource.Parse).ToList();
        r4700 = RoutineBuilder.Best(b4700);
        rPortA = RoutineBuilder.Best(portA);
        var portARoutineAddress = Buffer4700RoutineAddress + r4700.Code.Length;
        if (3 + r4700.Code.Length + rPortA.Code.Length > AtBlockEnd - AtBlockStart)
            throw new ConversionException($"Routines too long ({r4700.Code.Length} + {rPortA.Code.Length} bytes) for the free space ({AtBlockEnd - AtBlockStart - 3} bytes).");

        // v1 bytes, accepted for an upgrade.
        var v1Cal4700 = Cal(V1Buffer4700RoutineAddress);
        var v1CalPortA = Cal(V1PortARoutineAddress);

        var atPa2 = BitSource.Parse(profile.AtPathPa2).Kind == BitSourceKind.Const1 ? (byte)0x85 : (byte)0x95;
        var plan = new List<Site>();
        void Add(string group, int addr, string original, byte[] replacement, string what, string[] asm, params byte[][] legacy) =>
            plan.Add(new Site(addr, Hex(original), replacement, group, what, asm, legacy));

        if (profile.Phase)
        {
            Add("phase", 0x23C9, "C42D980D", Hex("C42D980C"), "P4IO = 0x0C: P4.0 is an input again (the P07 starter signal)", ["MOVB off(P4IO), #00ch"]);
            Add("phase", 0x3399, "C52DC00D", Hex("C52DC00C"), "Register self-test expects the same value 0x0C", ["CMPB P4IO, #00ch"]);
            Add("phase", 0x02EC, "C52C18", Hex("C5221F"), "Crank phase bit written to P1.7 (82C55 output PC7) instead of P4.0", ["SB P1.7"]);
            Add("phase", 0x0611, "C52C18", Hex("C5221F"), "Same (second write)", ["SB P1.7"]);
            Add("phase", 0x0648, "C52C38", Hex("C5223F"), "Same (value computed every cycle)", ["MB P1.7, C"]);
            Add("phase", 0x34E8, "C52C18", Hex("C5221F"), "Same (initialisation)", ["SB P1.7"]);
            Add("phase", 0x0E99, "C52C28", Hex("C5222F"), "Phase bit read back from P1.7 (ignition)", ["MB C, P1.7"]);
            Add("phase", 0x1871, "C52C28", Hex("C5222F"), "Phase bit read back from P1.7 (rev limiter)", ["MB C, P1.7"]);
        }
        if (profile.Inputs)
        {
            byte[] c4700 = [.. Cal(Buffer4700RoutineAddress), 0x00], cPortA = [.. Cal(portARoutineAddress), 0x00];
            byte[] l4700 = [.. v1Cal4700, 0x00], lPortA = [.. v1CalPortA, 0x00];
            var a4700 = new[] { $"CAL label_{Buffer4700RoutineAddress:x4}", "NOP" };
            var aPortA = new[] { $"CAL label_{portARoutineAddress:x4}", "NOP" };
            Add("inputs", 0x22DB, "620047F2", c4700, "Starter read at reset: rebuilt switch byte (0x4700 no longer read)", a4700, l4700);
            Add("inputs", 0x262E, "620047F2", c4700, "Switches at initialisation (-> RAM 0x211)", a4700, l4700);
            Add("inputs", 0x293A, "620047F2", c4700, "Switches, periodic read (-> RAM 0x211)", a4700, l4700);
            Add("inputs", 0x2921, "62000FF2", cPortA, "Rebuilt port A, periodic read (-> RAM 0x210)", aPortA, lPortA);
            Add("inputs", 0x4BEA, "62000FF2", cPortA, "Rebuilt port A at the 82C55 refresh (-> RAM 0x210)", aPortA, lPortA);
            Add("inputs", 0x224D, "62000FF2", cPortA, "Rebuilt port A for the O2 heater check", aPortA, lPortA);
            // With D10, the whole A/T-only path is cut (d10 group), which removes this read too.
            if (!profile.D10)
                Add("inputs", AtPathPa2Site, "62000FC22A", [atPa2, 0, 0, 0, 0], "Port A bit 2 (A/T-only path): fixed idle value",
                    [atPa2 == 0x85 ? "SC" : "RC", "NOP", "NOP", "NOP", "NOP"]);
        }
        if (profile.AtLink)
        {
            var block = new byte[AtBlockEnd - AtBlockStart];
            block[0] = 0x03; block[1] = AtBlockEnd & 0xFF; block[2] = AtBlockEnd >> 8;   // J 48C1h
            var asm = new List<string> { $"J label_{AtBlockEnd:x4}" };
            var what = "A/T link removed (jump to the port C refresh)";
            if (profile.Inputs)
            {
                r4700.Code.CopyTo(block, 3);
                rPortA.Code.CopyTo(block, 3 + r4700.Code.Length);
                asm.AddRange(r4700.Asm);
                asm.AddRange(rPortA.Asm);
                what += $" + routines: rebuilt 0x4700 byte ({string.Join(" ", profile.Buffer4700)}) at 0x{Buffer4700RoutineAddress:X4}, " +
                        $"rebuilt port A ({string.Join(" ", profile.PortA)}) at 0x{portARoutineAddress:X4}";
            }
            Add("A/T link", AtBlockStart, AtBlockOriginal, block, what, asm.ToArray(), [.. V1AtBlocks()]);
        }
        if (profile.Outputs)
        {
            Add("outputs", 0x2364, "C42098EB", [0xC4, 0x20, 0x98, (byte)profile.InitPortB], $"Port B (82C55) initial value: 0x{profile.InitPortB:X2}, as on the P07", [$"MOVB off(P0), #{profile.InitPortB:x3}h"]);
            Add("outputs", 0x236A, "C4229844", [0xC4, 0x22, 0x98, (byte)profile.InitPortC], $"Port C (82C55) initial value: 0x{profile.InitPortC:X2}, as on the P07", [$"MOVB off(P1), #{profile.InitPortC:x3}h"]);
            Add("outputs", 0x2733, "C520F040", Hex("00000000"), "PB6 no longer toggled (the P07 does not drive it)", ["NOP", "NOP", "NOP", "NOP"]);
            Add("outputs", 0x2744, "C5200E", Hex("000000"), "PB6 no longer cleared", ["NOP", "NOP", "NOP"]);
        }
        if (profile.D10)
        {
            // The classic boards bring D10 to the analog multiplexer 1, input 0 (RAM 0x3D2); the P07 / P1G bring it
            // to ADC channel 5, which HTS never reads. ADCR5H goes to 0x3D2 at both places that fill it.
            Add("d10", 0x0AEE, "F563", Hex("F56B"), "D10 once a revolution: LB A, ADCR5H (ADC channel 5) instead of ADCR1H into 0x3D2", ["LB A, ADCR5H"]);
            Add("d10", 0x4CC0, "F563D0D203F561D0CA03", [.. Cal(D10ScanRoutineAddress), 0, 0, 0, 0, 0, 0, 0],
                $"Multiplexer scan: CAL {D10ScanRoutineAddress:X4}h (input 0 takes ADCR5H), NOP x7",
                [$"CAL label_{D10ScanRoutineAddress:x4}", "NOP", "NOP", "NOP", "NOP", "NOP", "NOP", "NOP"]);
            byte[] scan = Hex("C60000C904F563CB02F56BD0D203F561D0CA0301");
            byte[] cutPath = [0xCB, (byte)(AtPathEnd - AtPathStart - 2), .. scan, .. Ff(AtPathEnd - AtPathStart - 2 - scan.Length)];
            Add("d10", AtPathStart, AtPathOriginal, cutPath,
                $"A/T-only path cut (SJ {AtPathEnd:X4}h) + scan routine at 0x{D10ScanRoutineAddress:X4}: " +
                "input 0 of multiplexer 1 (D10) read from ADCR5H, the others from ADCR1H",
                [$"SJ label_{AtPathEnd:x4}", "CMP A, #00000h", $"JEQ label_{D10ScanRoutineAddress + 9:x4}", "LB A, ADCR1H",
                 $"SJ label_{D10ScanRoutineAddress + 11:x4}", "LB A, ADCR5H", "STB A, 003d2h[X1]", "LB A, ADCR0H", "STB A, 003cah[X1]", "RT"],
                [.. Layout2AtPaths()]);
        }
        // The O2 heater code is kept as the baserom has it (checked). Layout v4, and a test build after it, changed it to
        // take the pin A6 over; on a bench P07 that made no difference to A6. An image of either gets these bytes back.
        Add("heater", HeaterDriveAddress, HeaterSelectorDrive, Hex(HeaterSelectorDrive),
            "O2 heater bit with an output list on output 2, as the baserom has it (checked; put back on an image of layout v4)",
            ["JGE label_0ff4", "INC DP", "MB C, [DP].2", HeaterInvertAsm, "SJ label_1001"], Hex(Hts2p07V13SelectorDrive));
        Add("heater", HeaterStateAddress, HeaterStateOriginal, Hex(HeaterStateOriginal),
            "O2 heater state to the heater bit, as the baserom has it (checked; put back on an image of layout v4 or of a test build after it)",
            ["JBR off(0011eh).6, label_1001", "JBR off(00121h).2, label_1001", "MB C, 0b8h.2", HeaterInvertAsm],
            Ff(HeaterStateOriginal.Length / 2), Hex(TestBuildHeaterState));
        Add("heater", 0x2240, "DB213E", Hex("DB213E"),
            "O2 heater check (code 41), as the baserom has it (checked; put back on an image of layout v4 or of a test build after it)",
            ["JBR off(00121h).3, label_2281"], Hex("CB3F00"));
        Add("heater", 0x411F, "C5221A", Hex("C5221A"),
            "Main loop: SB P1.2 while no output list owns output 2, as the baserom has it (checked; put back on an image of layout v4)",
            ["SB P1.2"], Hex("000000"));
        Add("heater", 0x42BB, "A2F080", Hex("A2F080"),
            "Datalog bit O2 Heater, as the baserom has it (checked; put back on an image of layout v4)",
            [HeaterInvertAsm], Hex("000000"));
        return plan;
    }

    private static EarlierLayout Earlier(List<SiteResult> results, bool v1Erased)
    {
        if (v1Erased) return EarlierLayout.V1;
        if (results.Any(r => r is { Status: SiteStatus.Upgraded, Address: AtPathStart })) return EarlierLayout.V2;
        if (results.Any(r => r is { Status: SiteStatus.Upgraded, Group: "heater" })) return EarlierLayout.V4;
        return EarlierLayout.None;
    }

    private static List<Note> Notes(byte[] rom, P07Profile profile, List<SiteResult> results, EarlierLayout earlier, List<int> foreignAreas)
    {
        var notes = new List<Note>();
        void Info(string text) => notes.Add(new Note(NoteKind.Info, text));
        void Warn(string text) => notes.Add(new Note(NoteKind.Warning, text));

        if (rom[CalO2Input] != O2InputEgrD12)
            Warn($"Close Loop > O2 Input is {O2InputName(rom[CalO2Input])}. On a P07 / P1G only EGR (d12) can read a wideband " +
                 "controller (D14 is the pump line of the stock LAF sensor and never reaches the main CPU). Set O2 Input to " +
                 "EGR (d12) in HTS 2.22 before you use closed loop or the wideband display.");
        if (rom[CalAutoA] != 0)
            Warn("AutoA is not zero (automatic transmission): the conversion removes the A/T link, so this setting cannot work on a P07 / P1G.");
        foreach (var addr in foreignAreas)
            Warn($"0x{addr:X4}-0x{addr + V1FreeBlockLength - 1:X4}: this free area of the baserom holds code that hts2p07 did not " +
                 "write (another modification of the baserom). It was left untouched; check that this code does not depend on the " +
                 "places hts2p07 changes (switch reads, port A reads, P4.0, the A/T link block 0x4895-0x48C0, the A/T-only path 0x27F1-0x2815).");

        switch (earlier)
        {
            case EarlierLayout.V1:
                Info("This ROM was converted by a pre-release build of hts2p07 (layout v1, routines at 0x5017 / 0x5F23): it is brought up to date. Reload it in HTS 2.22 before tuning further.");
                break;
            case EarlierLayout.V2:
                Info("This ROM was converted by an earlier private build of hts2p07 (layout v2): D10 (ELD) read 0 V on a P07 / P1G board. The D10 fix is added; reload the file in HTS 2.22 before tuning further.");
                break;
            case EarlierLayout.V4:
                Info("This ROM was converted by an earlier private build of hts2p07 (layout v4), which changed the O2 heater code to take " +
                     "the pin A6 over. On a P07 board that change made no difference to A6, so the baserom's O2 heater code is put " +
                     "back. Reload the file in HTS 2.22 before tuning further.");
                break;
        }

        Info("External wideband: controller 0-5 V output to D12, its analog ground to D21 or D22, and in HTS 2.22 " +
             "Close Loop > O2 Input = EGR (d12). Nothing on D14.");
        Info("A6 (O2 heater pin): on a bench P07 the code HTS runs made no difference to this pin, which is most likely the " +
             "heater of the stock LAF sensor, run by the board's second CPU. hts2p07 leaves the O2 heater code as the baserom " +
             "has it; an output list set to the O2 Heater output (A6) in HTS 2.22 is not expected to work on a P07 / P1G.");
        if (!profile.D10)
            Warn("Group d10 is off: on a P07 / P1G board D10 (ELD) reads 0 V.");
        Info("Every change is in 0x0000-0x4FFF, outside the HTS calibration (it starts at 0x5F55): a live edit through a ROM " +
             "emulator cannot remove it.");
        Info("Open the converted file in HTS 2.22 and tune it as usual. If HTS 2.22 saves it again, hts2p07 still recognises the patch.");
        return notes;
    }

    /// <summary>The A/T block as the v1 layout left it: RX constant (LB A,#00h or #0FFh), TX to
    /// PC7 and PC3 replaced by NOPs.</summary>
    private static IReadOnlyList<byte[]> V1AtBlocks()
    {
        var list = new List<byte[]>();
        foreach (var idle in new byte[] { 0x00, 0xFF })
        {
            var b = Hex(AtBlockOriginal);
            b[0] = 0x77; b[1] = idle; b[2] = 0x00; b[3] = 0x00;          // 0x4895 LB A,#idle ; NOP ; NOP
            b[0x48B8 - AtBlockStart] = 0; b[0x48B9 - AtBlockStart] = 0; b[0x48BA - AtBlockStart] = 0;
            b[0x48BC - AtBlockStart] = 0; b[0x48BD - AtBlockStart] = 0; b[0x48BE - AtBlockStart] = 0;
            list.Add(b);
        }
        return list;
    }

    /// <summary>The A/T-only path as layout v2 left it: the port A read at 0x27F7
    /// replaced by RC or SC and four NOPs.</summary>
    private static IEnumerable<byte[]> Layout2AtPaths()
    {
        foreach (var carry in new byte[] { 0x95, 0x85 })
        {
            var b = Hex(AtPathOriginal);
            byte[] site = [carry, 0, 0, 0, 0];
            site.CopyTo(b, AtPathPa2Site - AtPathStart);
            yield return b;
        }
    }

    private static byte[] Cal(int addr) => [0x32, (byte)(addr & 0xFF), (byte)(addr >> 8)];
    private static byte[] Ff(int length) => Enumerable.Repeat((byte)0xFF, length).ToArray();
    internal static byte[] Hex(string s) => System.Convert.FromHexString(s);
}
