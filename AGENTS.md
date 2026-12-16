# Instructions for AI coding agents

This file is for AI agents that work in this repository. The full rules are in
[CONTRIBUTING.md](CONTRIBUTING.md); its section "AI agents" applies to you.

## The project

hts2p07 converts a ROM made by HTS 2.22 on baserom v1.15 (P28) so that it runs on the Honda
P07 / P1G ECU (OKI 66207 main CPU, M66201 second CPU), for use in HTS 2.22. It is a WPF app on
.NET Framework 4.7.2 (`src/Hts2p07`), a converter library (`src/Hts2p07.Core`) and xunit tests
(`tests/Hts2p07.Tests`). The patch is described in [docs/how-it-works.md](docs/how-it-works.md).

## Commands

```
dotnet build hts2p07.sln -c Release
dotnet test hts2p07.sln -c Release
```

Run the tests after every change. Every test must pass.

## Hard rules

- The code you change runs in an engine ECU. Never invent an address, a byte, an instruction, a
  pin or a test result. Every value comes from the baserom v1.15 bytes, a disassembler output or
  a measurement given to you. If you cannot check a value, say "not verified".
- Never report a hardware test that you did not see. Only the person you work with can run the
  ECU.
- The patch writes only below `0x5000`, never touches the calibration or the HTS signature, and
  checks every place against the exact baserom bytes before writing. Keep all three.
- Never change or delete a test, or loosen a check (the `Reference` table, the check before
  writing, the refusal of unknown ROMs), to make a change pass.
- A change to the bytes the patch writes needs a new layout number, and updates to the
  `Reference` table and byte count in `tests/Hts2p07.Tests/ConverterTests.cs`,
  `docs/how-it-works.md` and the README, in the same change.
- Never add a ROM image, a part of one, or third-party sources (`HTS115.asm`, ORSS) to the
  repository.
- Everything you write is in English. "HTS 2.22" is the software, "baserom v1.15" is the ROM; never
  write "HTS 1.15". No dates in documents or comments.
- Change only what the task needs: no reformatting, renaming or rewording elsewhere. No new
  dependency.
- Do not add lines that credit an AI tool to commits, code or documents. The person who opens the
  pull request says in its description that an agent was used.
- Do not push, open pull requests or post on GitHub on your own: the person you work with reviews
  your work and does that.
