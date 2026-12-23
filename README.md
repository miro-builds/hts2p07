# hts2p07

Run Honda Tuning Suite (HTS) 2.22 tunes on the stock **P07 / P1G** ECU of the Civic VEi
(EG4, D15Z1 VTEC-E lean burn), instead of swapping to a P28.

`hts2p07` converts a ROM made by **HTS 2.22 on baserom v1.15** (the P28 base) into a ROM that runs
on the P07 / P1G board. After that one conversion you keep working in HTS 2.22 exactly as on a P28:
save, upload to a CobraRTP, tune live with the engine running.

![hts2p07](docs/images/hts2p07.png)

## Use

1. Download `hts2p07.exe` from the [Releases](https://github.com/miro-builds/hts2p07/releases): it is
   the whole program, one file, nothing to install. (`hts2p07-<version>-win-x64.zip` holds the same
   exe with this README, the licence and the notices.)
2. Start `hts2p07.exe` and drop your `.bin` on the window (or click **Choose a file**, or drop the
   `.bin` on `hts2p07.exe` itself).
3. Click **Convert for P07 / P1G**.

The new ROM is written next to the original as `<name>_P07.bin`, with `<name>_P07.bin.report.txt`
(every change and every check). The original file is never modified. Open the `_P07.bin` in HTS 2.22
and tune as usual.

A file that is already converted is recognised and left alone. A file that is not an HTS 2.22
baserom v1.15 ROM, or whose program was changed by another tool, is refused and nothing is written.

## Requirements

- **HTS 2.22**, with a basemap created from **baserom v1.15** ("Honda Tuning Suite Main Baserom"
  in the Basemap Creator). Older baseroms (v1.10 Legacy, eCtune v1.00 / v1.01) are not supported:
  their program does not match and the conversion is refused.
- A **P07 board 02D01560 with the M66201 second CPU** next to the 66207. P07 variants without the
  M66201 run P28-style code: they do not need this conversion.
- Windows 11, or Windows 10 version 1803 or later, 64-bit. hts2p07 uses the .NET Framework that is
  part of Windows (4.7.2 or later).

## The problem

The P07 board is very close to a P28: same OKI 66207 main CPU, plus a second CPU (M66201) that
runs the stock wide-band (LAF) sensor. Chipped with P28 or HTS code, it has shown the same
symptoms on PGMFI for years: the fuel pump never stops priming, the A/C compressor engages by
itself, the engine feels flat, VTEC misbehaves.

The second CPU is not the cause. The inputs are. A P28 reads its switches (starter, A/C request,
VTEC pressure switch...) from a buffer that does not exist on the P07 board. On a P07 that read
returns "all ones", so HTS sees the starter and the A/C request permanently active. Measured on
the bench with an unconverted image: switch buffer read as `0xFF`, HTS switch byte `0xE5`
(starter + A/C active), fuel pump primed continuously.

## What hts2p07 changes

- Rebuilds the switch and port A bytes that the HTS program expects, from the real P07 inputs.
- Makes the starter pin an input again and moves the crank phase output to the 82C55 pin Honda
  uses on the P07.
- Reads D10 (ELD) from ADC channel 5, where the P07 / P1G boards wire it. Without this, D10 reads
  0 V on these boards, so a flex fuel, O2 or knock input on D10 sees nothing.

138 bytes of program change, at 22 places, all below `0x5000` (CobraRTP blocks 0 to 4). The
calibration and the HTS signature are never touched, so a live edit cannot remove the patch.
Before changing anything, every place is checked against the exact bytes of baserom v1.15.
Details: [docs/how-it-works.md](docs/how-it-works.md).

## External wideband on D12, not D14

On the P07, pin D14 is the pump line of the stock LAF sensor, driven by the second CPU. It does
not reach the 66207, so HTS cannot read it. Wire the controller's 0-5 V analog output to **D12** and
its analog ground to **D21 or D22** (ECU sensor grounds), then set **O2 Input** to **EGR (d12)** in
HTS 2.22. hts2p07 warns when O2 Input is set to anything else.

## Setup guide

Board preparation, HTS settings, wiring, first checks and troubleshooting are in the
[wiki](https://github.com/miro-builds/hts2p07/wiki):
[setup guide](https://github.com/miro-builds/hts2p07/wiki/Setup-guide),
[troubleshooting](https://github.com/miro-builds/hts2p07/wiki/Troubleshooting).

## Status

Bench-validated on a P07-G02 (66207 mask 316, 66201 mask 218, engine simulator),
HTS 2.22 basemap on baserom v1.15, live tuning through a CobraRTP:

| Function | Unconverted image | Converted image |
|---|---|---|
| Fuel pump | primed continuously | primes, then stops |
| Switches seen by HTS at rest | starter + A/C active | none |
| A/C request | always seen active | seen; compressor engages at idle |
| Service check (SCS) | seen | seen, MIL flashes |
| VTEC solenoid + pressure switch | not tested | 2 correct cycles, engine running |
| Live edit from HTS | not tested | patch kept, no fault code |
| Wideband on D12 | not tested | read by HTS |

- **D10 on ADC channel 5:** checked in the ORSS simulator, then on a bench P07: D10 is read.
- **Pin A6 (the O2 heater output of a P28):** on the bench P07, A6 behaved the same whatever the
  HTS program did with its O2 heater output. A6 is most likely the heater of the
  stock LAF sensor, run by the second CPU. hts2p07 leaves the O2 heater code as it is; do not count
  on A6 as an output in HTS 2.22.
- Not tested yet: a road test (including the real starter signal), two inputs the bench simulator
  does not provide, P1G boards, and 66207 masks other than 252 and 316.

## Building from source

Needs the .NET 10 SDK on Windows. The program itself runs on .NET Framework 4.7.2.

```
dotnet test hts2p07.sln -c Release
powershell -File tools/publish.ps1
```

`tools/publish.ps1` runs the tests, then writes the portable `dist/hts2p07/hts2p07.exe` and the
release zip. The tests build their own synthetic ROMs: no HTS or Honda image is needed. Optional
checks on real ROMs (none are in this repository) are described in
[tests/Hts2p07.Tests/RealImageTests.cs](tests/Hts2p07.Tests/RealImageTests.cs).

## Contributing

Bug reports and pull requests are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) first; it has a
section for AI agents and the people who use them ([AGENTS.md](AGENTS.md) is the short version
for the agents).

## Credits

- The PGMFI community, for twenty years of P07 reports and chipping notes (thread
  "In search of a fully tunable P07").
- bmgjet (Mark): his annotated source of baserom v1.15
  ([`HTS115.asm`](https://github.com/bmgjet/ORSS/blob/main/roms/HTS115.asm)) and his 66207 simulator
  [ORSS](https://github.com/bmgjet/ORSS) (Oki Rom Sim Studio) were used to study the baserom and to simulate the patch
  before the bench tests. Neither is included in this repository.
- `dasm662` by Andy Sloane (BSD licence), used by the optional tests to disassemble the output.
- [MaterialDesignInXamlToolkit](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit) (MIT)
  for the window. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## License

hts2p07 is free software, released under the GNU General Public License v3.0: you may use, study,
modify and share it, and any modified version you distribute must stay under the same licence,
with its source. See [LICENSE](LICENSE).

## Disclaimer

HTS and the CobraRTP are third-party products. This project is not affiliated with Honda or with
the HTS authors, and contains no HTS or Honda ROM image. Use at your own risk: always keep the
original file, and load a new image with the ignition off.
