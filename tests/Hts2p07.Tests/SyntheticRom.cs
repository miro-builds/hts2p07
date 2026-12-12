namespace Hts2p07.Tests;

/// <summary>
/// A synthetic ROM with everything the converter checks: the HTS signature, the version digits 1.15, the baserom
/// fragment at 0x0551, and the original bytes of every place of the patch. The rest is 0xFF. No HTS or Honda image is
/// needed, so the tests run anywhere.
/// </summary>
internal static class SyntheticRom
{
    public static byte[] Create(byte o2Input = P07Converter.O2InputEgrD12)
    {
        var rom = new byte[P07Converter.RomSize];
        rom.AsSpan().Fill(0xFF);
        "HONDATUNESUITE"u8.CopyTo(rom.AsSpan(0x7FF2));
        rom[0x7FEF] = 1; rom[0x7FF0] = 1; rom[0x7FF1] = 5;
        Convert.FromHexString("00CA03B53281A2E0").CopyTo(rom, P07Converter.IdentityAddress);
        rom[0x187A] = 0x14; rom[0x187B] = 0x5F;
        rom[P07Converter.CalO2Input] = o2Input;
        rom[0x61F3] = 0x00;   // AutoA

        // The original bytes of every place of layout v3 (the A/T-only path holds layout v2's place at 0x27F7).
        foreach (var site in P07Converter.Plan(new P07Profile(), out _, out _))
            site.Original.CopyTo(rom, site.Address);
        return rom;
    }

    /// <summary>The image an earlier layout made: the plan of that profile applied with its own bytes.</summary>
    public static byte[] Apply(byte[] rom, P07Profile profile)
    {
        var copy = (byte[])rom.Clone();
        foreach (var site in P07Converter.Plan(profile, out _, out _))
            site.Replacement.CopyTo(copy, site.Address);
        return copy;
    }

    /// <summary>The bytes layout v4 wrote at four places of the O2 heater code.</summary>
    public static byte[] AsLayoutV4(byte[] layoutV3)
    {
        var copy = (byte[])layoutV3.Clone();
        Convert.FromHexString("CD1572C22A000000CB0D" + new string('F', 26)).CopyTo(copy, 0x0FEA);
        Convert.FromHexString("CB3F00").CopyTo(copy, 0x2240);
        Convert.FromHexString("000000").CopyTo(copy, 0x411F);
        Convert.FromHexString("000000").CopyTo(copy, 0x42BB);
        return copy;
    }

    /// <summary>The bytes a test build after layout v4 wrote at two places of the O2 heater code.</summary>
    public static byte[] AsA6TestBuild(byte[] layoutV3)
    {
        var copy = (byte[])layoutV3.Clone();
        Convert.FromHexString("CB0A" + new string('F', 20)).CopyTo(copy, 0x0FF5);
        Convert.FromHexString("CB3F00").CopyTo(copy, 0x2240);
        return copy;
    }
}
