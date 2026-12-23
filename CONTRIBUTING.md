# Contributing to hts2p07

Thank you for helping. hts2p07 writes code into an engine ECU, so a wrong byte can stop an engine
or damage a board. The rules below exist for that reason: please read them before you open a pull
request. They apply to everyone. People who use AI agents, and the agents themselves, must also
follow the [AI agents](#ai-agents) section.

## Scope

hts2p07 does one thing: it converts a ROM made by **HTS 2.22 on baserom v1.15** (P28) so that it
runs on the **P07 / P1G** board, for use in HTS 2.22. Support for other editors, other base ROMs or
other boards is out of scope. If you think it should not be, open an issue first and explain why.

## Issues

- **Bug reports:** give the hts2p07 version (in the window title), the board code (for example
  P07-G02) and the 66207 mask if you know it. Attach the `<name>_P07.bin.report.txt` file that
  hts2p07 wrote next to the ROM, or, if the ROM was refused, copy the message the window shows.
  Say what you expected and what happened.
- **Do not post a ROM that is not yours.** A tune belongs to whoever made it. The report file is
  usually enough. If a ROM is needed, the maintainer will ask for it privately.
- **The setup guide** is in the [wiki](https://github.com/miro-builds/hts2p07/wiki), which does not
  take pull requests: open an issue to correct or complete it.
- **Anything beyond a small fix** (a typo, a broken link): open an issue before you write code, so
  that nobody works on a change that cannot be merged.

## Ground rules

1. **No ROM images in the repository.** Do not commit an HTS or Honda image or a tune, or a part
   of one. The tests build their own synthetic ROMs. Checks on real ROMs read them from a folder
   outside the repository (see [Build and test](#build-and-test)).
2. **No third-party sources in the repository.** bmgjet's `HTS115.asm` and ORSS are credited and
   linked in the README. Do not copy them or long excerpts of them here.
3. **Every byte of the patch needs evidence.** For each address: the baserom v1.15 bytes found
   there, the instructions that replace them, and why. For behaviour: where it was checked (a
   disassembler, a simulator, a bench board, a car) and with what result.
4. **Patch changes follow the existing design.** All writes stay below `0x5000`. The calibration
   and the HTS signature are never touched. Every place is checked against the exact baserom
   bytes before anything is written, and a ROM that does not match is refused as a whole. A change
   to the bytes written means a new layout number. ROMs converted by earlier layouts must still be
   recognised and brought up to date. Update in the same pull request: the `Reference` table and
   the byte count in `tests/Hts2p07.Tests/ConverterTests.cs`, the section "The patch" in
   [docs/how-it-works.md](docs/how-it-works.md), and the list "What hts2p07 changes" in the
   [README](README.md).
5. **Say exactly what was tested.** Name the board code, the masks, and whether it was a
   simulator, a bench or a car. Write "bench-tested" only if it ran on a real board. If something
   was not tested, say so: the README keeps a list of what is not tested yet.
6. **Words.** Everything in the repository is in English: code, comments, documents, window
   texts, reports. "HTS 2.22" is the software and "baserom v1.15" is the ROM. Never write
   "HTS 1.15".
7. **No dates in documents or comments.** The history is in git and in the
   [Releases](https://github.com/miro-builds/hts2p07/releases).
8. **Small pull requests.** One subject per pull request. Do not reformat, rename or move code
   that your change does not need. Do not add a dependency without discussing it first: hts2p07
   must stay one portable exe.

## Build and test

You need the .NET 10 SDK on Windows. The code targets .NET Framework 4.7.2, which is part of Windows:
that keeps the exe small, but library calls that only newer .NET versions have are not available.

```
dotnet test hts2p07.sln -c Release
```

Every test must pass. Do not change or delete a test to make it pass: if a test is wrong, say why
in the pull request.

Optional checks, which do nothing unless their variable is set:

| Variable | What it checks |
|---|---|
| `HTS2P07_IMAGES` | A folder of real ROMs, outside the repository. Each `name.bin` with a `name.expected.bin` beside it must convert to exactly that file; every other ROM must convert or be refused cleanly. |
| `HTS2P07_DASM662` | The path of `dasm662.exe`. With `HTS2P07_IMAGES`, every output is disassembled and the instructions at each place are compared with the ones the converter meant to write. |
| `HTS2P07_RENDER` | A folder where the window is drawn in each of its states, light and dark, as PNG files. |

If you change the patch and have real ROMs, run the first two and say so in the pull request.

`tools/publish.ps1` builds the portable exe and the release zip. Only the maintainer publishes
releases.

## Pull requests

- Explain what changes and why, and link the issue.
- Paste the summary line of the test run.
- For a patch or hardware change, give the evidence of rule 3 and the test details of rule 5.
  The maintainer may ask for a bench test before merging.
- Fill in the checklist of the pull request template.

## Hardware safety

Load a new image with the ignition off, and always keep the original file. Try a patch change on a
bench first, never on the road first.

## AI agents

AI coding agents are welcome as tools. The rules below are for them and for the people who use
them. An agent working in this repository should also read [AGENTS.md](AGENTS.md).

- **A person is responsible.** The person who opens the pull request must have read and
  understood every changed line, and answers the review questions themselves.
- **Say it in the pull request.** Tick the AI box of the template and say what the agent did (for
  example "wrote the tests" or "drafted the documentation"). Do not add lines that credit an AI
  tool to commits, code or documents: the pull request description is the place for it.
- **Never invent a fact.** Addresses, bytes, instructions, pin numbers, masks and test results
  come from the baserom bytes, a disassembler output or a measurement, and the pull request says
  which. A value that could not be checked is marked "not verified".
- **No test that did not happen.** An agent does not run a P07. A hardware result can only be
  reported by the person who ran the test, with the details of rule 5.
- **Tests stay strict.** Run the tests and paste the result. Do not loosen a check to make a
  change pass: the reference bytes, the check before writing, and the refusal of unknown ROMs
  stay as they are.
- **Stay in scope.** Change only what the task needs. No cleanup, reformatting or rewording of
  files the task does not touch.
- **Nothing private in the repository.** No ROM, no third-party source, no key or token, no
  personal file path or e-mail address.

Pull requests that look generated and unchecked (unrelated changes, invented values, failing
tests, nobody answering questions) are closed without a detailed review.

## Licence

hts2p07 is under the GNU General Public License v3.0. By contributing, you agree that your
contribution is released under the same licence.
