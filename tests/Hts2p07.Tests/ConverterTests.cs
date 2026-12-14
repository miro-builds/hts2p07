namespace Hts2p07.Tests;

public class ConverterTests
{
    /// <summary>
    /// The bytes layout v3 leaves at its places, written out here as an independent reference: the switches, the crank
    /// phase, the routines and the 82C55 outputs of layout v2 (bench-tested on a P07-G02), then the three
    /// places of D10. The O2 heater code is checked at the baserom's bytes.
    /// </summary>
    private static readonly (int Address, string Bytes)[] Reference =
    [
        (0x23C9, "C42D980C"), (0x3399, "C52DC00C"), (0x02EC, "C5221F"), (0x0611, "C5221F"), (0x0648, "C5223F"),
        (0x34E8, "C5221F"), (0x0E99, "C5222F"), (0x1871, "C5222F"), (0x22DB, "32984800"), (0x262E, "32984800"),
        (0x293A, "32984800"), (0x2921, "32AC4800"), (0x4BEA, "32AC4800"), (0x224D, "32AC4800"),
        (0x4895, "03C14862000FFAC229338533C22B33C22C33C52C28330162000FF2C5222AC5063EC22AC5063BD6E8E6100100"),
        (0x2364, "C42098FB"), (0x236A, "C42298C8"), (0x2733, "00000000"), (0x2744, "000000"),
        (0x0AEE, "F56B"), (0x4CC0, "32F32700000000000000"),
        (0x27F1, "CB23" + "C60000C904F563CB02F56BD0D203F561D0CA0301" + "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFF"),
        // The O2 heater code, kept as the baserom has it (checked).
        (0x0FEA, "CD0872C22AA2F080CB0D85"), (0x0FF5, "DE1E09DA2106C5B82AA2F080"), (0x2240, "DB213E"),
        (0x411F, "C5221A"), (0x42BB, "A2F080"),
    ];

    [Fact]
    public void Every_place_holds_the_reference_bytes()
    {
        var output = P07Converter.Convert(SyntheticRom.Create()).Output;
        foreach (var (address, hex) in Reference)
        {
            var expected = Convert.FromHexString(hex);
            Assert.True(output.AsSpan(address, expected.Length).SequenceEqual(expected),
                $"0x{address:X4}: {Convert.ToHexString(output, address, expected.Length)} instead of {hex}");
        }
    }

    [Fact]
    public void Only_the_places_of_the_patch_change_all_below_0x5000()
    {
        var input = SyntheticRom.Create();
        var result = P07Converter.Convert(input);
        var allowed = new HashSet<int>();
        foreach (var (address, hex) in Reference)
            for (var i = 0; i < hex.Length / 2; i++) allowed.Add(address + i);
        for (var i = 0; i < input.Length; i++)
        {
            if (input[i] == result.Output[i]) continue;
            Assert.True(i < P07Converter.PatchLimit, $"0x{i:X4} changed, above the patch limit");
            Assert.Contains(i, allowed);
        }
        Assert.Equal(EarlierLayout.None, result.Earlier);
        Assert.False(result.AlreadyConverted);
    }

    [Fact]
    public void The_patch_changes_the_bytes_of_layout_v3()
    {
        // 138 code bytes, as the last private builds wrote them; the same count on every v1.15 ROM.
        var result = P07Converter.Convert(SyntheticRom.Create());
        Assert.Equal(138, result.ChangedBytes);
        Assert.DoesNotContain(result.Sites, s => s.Group == "heater" && s.Status != SiteStatus.AlreadyApplied);
    }

    [Fact]
    public void A_converted_rom_converts_to_itself()
    {
        var once = P07Converter.Convert(SyntheticRom.Create());
        var twice = P07Converter.Convert(once.Output);
        Assert.True(twice.AlreadyConverted);
        Assert.Equal(once.Output, twice.Output);
        Assert.Equal(EarlierLayout.None, twice.Earlier);
    }

    [Fact]
    public void A_rom_of_layout_v2_is_brought_up_to_date()
    {
        var input = SyntheticRom.Create();
        var v2 = SyntheticRom.Apply(input, new P07Profile { D10 = false });
        var result = P07Converter.Convert(v2);
        Assert.Equal(EarlierLayout.V2, result.Earlier);
        Assert.Equal(P07Converter.Convert(input).Output, result.Output);
    }

    [Fact]
    public void A_rom_of_layout_v3_is_already_up_to_date()
    {
        var input = SyntheticRom.Create();
        var v3 = SyntheticRom.Apply(input, new P07Profile());
        var result = P07Converter.Convert(v3);
        Assert.True(result.AlreadyConverted);
        Assert.Equal(EarlierLayout.None, result.Earlier);
        Assert.Equal(P07Converter.Convert(input).Output, result.Output);
    }

    [Fact]
    public void A_rom_of_layout_v4_gets_the_baserom_heater_code_back()
    {
        var input = SyntheticRom.Create();
        var v4 = SyntheticRom.AsLayoutV4(SyntheticRom.Apply(input, new P07Profile()));
        var result = P07Converter.Convert(v4);
        Assert.Equal(EarlierLayout.V4, result.Earlier);
        Assert.Equal(P07Converter.Convert(input).Output, result.Output);
        Assert.Contains(result.Notes, n => n.Text.StartsWith("This ROM was converted by an earlier private build of hts2p07 (layout v4)", StringComparison.Ordinal));
    }

    [Fact]
    public void A_rom_of_the_test_build_after_layout_v4_gets_the_baserom_heater_code_back()
    {
        var input = SyntheticRom.Create();
        var test = SyntheticRom.AsA6TestBuild(SyntheticRom.Apply(input, new P07Profile()));
        var result = P07Converter.Convert(test);
        Assert.Equal(EarlierLayout.V4, result.Earlier);
        Assert.Equal(P07Converter.Convert(input).Output, result.Output);
    }

    [Fact]
    public void A_rom_of_layout_v1_is_upgraded_and_its_areas_freed()
    {
        var input = SyntheticRom.Create();
        var v1 = (byte[])input.Clone();
        var profile = new P07Profile();
        var r4700 = RoutineBuilder.Rotate(profile.Buffer4700.Select(BitSource.Parse).ToList()).Code;
        var rPortA = RoutineBuilder.Rotate(profile.PortA.Select(BitSource.Parse).ToList()).Code;
        r4700.CopyTo(v1, P07Converter.V1Buffer4700RoutineAddress);
        rPortA.CopyTo(v1, P07Converter.V1PortARoutineAddress);
        foreach (var a in new[] { 0x22DB, 0x262E, 0x293A }) Convert.FromHexString("32175000").CopyTo(v1, a);
        foreach (var a in new[] { 0x2921, 0x4BEA, 0x224D }) Convert.FromHexString("32235F00").CopyTo(v1, a);
        var result = P07Converter.Convert(v1);
        Assert.Equal(EarlierLayout.V1, result.Earlier);
        Assert.Equal(P07Converter.Convert(input).Output, result.Output);
    }

    [Fact]
    public void Foreign_code_in_a_free_area_is_kept_and_reported()
    {
        var input = SyntheticRom.Create();
        Convert.FromHexString("623412F201").CopyTo(input, 0x5017);
        var result = P07Converter.Convert(input);
        Assert.True(result.Output.AsSpan(0x5017, 5).SequenceEqual(Convert.FromHexString("623412F201")));
        Assert.Contains(result.Notes, n => n.Kind == NoteKind.Warning && n.Text.StartsWith("0x5017-0x5039", StringComparison.Ordinal));
    }

    [Fact]
    public void A_modified_place_refuses_the_whole_rom()
    {
        var input = SyntheticRom.Create();
        input[0x2921] = 0x00;
        var ex = Assert.Throws<ConversionException>(() => P07Converter.Convert(input));
        Assert.Contains("0x2921", ex.Message);
    }

    [Theory]
    [InlineData(1, 1, 6)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 2, 0)]
    public void Another_baserom_version_is_refused(byte a, byte b, byte c)
    {
        var input = SyntheticRom.Create();
        input[0x7FEF] = a; input[0x7FF0] = b; input[0x7FF1] = c;
        var ex = Assert.Throws<ConversionException>(() => P07Converter.Convert(input));
        Assert.Contains("baserom v1.15 only", ex.Message);
    }

    [Fact]
    public void Another_program_with_the_digits_1_15_is_refused()
    {
        var input = SyntheticRom.Create();
        "ABCDEFGH"u8.CopyTo(input.AsSpan(P07Converter.IdentityAddress));
        var ex = Assert.Throws<ConversionException>(() => P07Converter.Convert(input));
        Assert.Contains("0x0551", ex.Message);
    }

    [Fact]
    public void A_file_without_the_signature_or_of_another_size_is_refused()
    {
        var input = SyntheticRom.Create();
        input[0x7FF2] = (byte)'X';
        Assert.Throws<ConversionException>(() => P07Converter.Convert(input));
        Assert.Throws<ConversionException>(() => P07Converter.Convert(new byte[0x4000]));
    }

    [Fact]
    public void The_alternate_build_is_named()
    {
        var input = SyntheticRom.Create();
        input[0x187A] = 0x45; input[0x187B] = 0x5B;
        Assert.True(P07Converter.Convert(input).Base.AlternateBuild);
        Assert.False(P07Converter.Convert(SyntheticRom.Create()).Base.AlternateBuild);
    }

    [Fact]
    public void O2_Input_other_than_EGR_d12_gives_a_warning_and_is_not_changed()
    {
        var input = SyntheticRom.Create(o2Input: 3);
        var result = P07Converter.Convert(input);
        Assert.Equal(3, result.Output[P07Converter.CalO2Input]);
        Assert.False(result.O2InputIsEgrD12);
        Assert.Contains(result.Notes, n => n.Kind == NoteKind.Warning && n.Text.Contains("O2 (d14)"));
        Assert.DoesNotContain(P07Converter.Convert(SyntheticRom.Create()).Notes,
            n => n.Kind == NoteKind.Warning && n.Text.StartsWith("O2 Input is", StringComparison.Ordinal));
    }

    [Fact]
    public void The_file_conversion_writes_the_rom_and_its_report()
    {
        var dir = Directory.CreateTempSubdirectory("hts2p07-test-");
        try
        {
            var input = Path.Combine(dir.FullName, "tune.bin");
            File.WriteAllBytes(input, SyntheticRom.Create());
            var outcome = FileConversion.Run(input, null, "test");
            Assert.True(outcome.Written);
            Assert.Equal(Path.Combine(dir.FullName, "tune_P07.bin"), outcome.Output);
            Assert.Equal(P07Converter.Convert(SyntheticRom.Create()).Output, File.ReadAllBytes(outcome.Output));
            Assert.StartsWith("hts2p07 test - HTS 2.22 baserom v1.15", File.ReadAllText(FileConversion.ReportPath(outcome.Output)));
            Assert.True(FileConversion.Analyze(outcome.Output).Result!.AlreadyConverted);
        }
        finally { dir.Delete(true); }
    }
}
