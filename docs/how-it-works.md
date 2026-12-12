# How it works

## The P07 board versus the P28 code

The P07 (board 02D01560) carries the same OKI MSM66207 main CPU as a P28, an 82C55 port
expander, and a second CPU, the MSM66201. The 66201 is an autonomous controller for the stock
LAF (wide-band) sensor. It does not supervise or reset the 66207 and does not drive injectors.

Lining up the Honda code of both ECUs (P28-230 and the P07-G01 mask 252) on the routine that
builds the switch byte for the Honda diagnostic tool gives the bit-for-bit wiring changes:

| Signal | Where the P28 / HTS code reads it | Where the P07 wires it |
|---|---|---|
| Starter (STS) | buffer at external address 0x4700, bit 0 | 66207 pin P4.0 |
| VTEC pressure switch | 0x4700 bit 1, inverted | 82C55 port A bit 4, inverted |
| A/C request | 0x4700 bit 2 | 82C55 port A bit 3 |
| Input "211.4" | 0x4700 bit 4, inverted | 82C55 port A bit 1, inverted |
| Input "210.3" | 82C55 port A bit 3, inverted | 82C55 port A bit 2, inverted |
| Service check (SCS) | 82C55 port A bit 7 | 82C55 port A bit 7 (same) |
| Crank phase (output) | P4.0 as an output | 82C55 PC7 (same two places in the code) |
| A/T link | port A bits 0-1 in, PC7 / PC3 out | absent |

The P07 code never reads 0x4700, and nothing answers at that address on the P07 board: the
floating bus reads `0xFF`. HTS turns it into RAM `0x211 = 0xE5`, i.e. starter and A/C request
permanently active. HTS also sets P4.0 as an output (P4IO = 0x0D), while the P07 brings the
starter signal there (P07 code: P4IO = 0x0C).

## Accepted ROMs

A ROM is accepted when, in this order:

1. it is 32,768 bytes long;
2. it holds the HTS signature `HONDATUNESUITE` at 0x7FF2;
3. its version digits at 0x7FEF are 1, 1, 5 (baserom v1.15);
4. it holds the program bytes of baserom v1.15 at 0x0551 (`00CA03B53281A2E0`), the same on every
   HTS 2.22 basemap seen so far;
5. every place of the patch holds the exact bytes of baserom v1.15, the bytes the patch writes, or
   the bytes an earlier version of hts2p07 wrote.

Anything else is refused with the reason, and nothing is written. The program of HTS 2.22
basemaps is not the same byte for byte everywhere (a few bytes outside the patched places differ
between builds), so the whole program is not compared: only the places above. One other build of
baserom v1.15 is known (0x187A-0x187B differ); it is accepted and named "alternate build" in the
report.

## The patch (layout v3)

Layout v3 is layout v2 (bench-tested on a P07-G02) plus D10 on ADC channel 5: the same bytes
the last private builds of hts2p07 wrote. One earlier private build (layout v4) also changed the O2
heater code; this version puts that code back as the baserom has it (see the O2 heater section
below). Layouts v1 to v4 all came before this first public version; their images are recognised
and brought up to date.

All places are checked against their exact original bytes before anything is written. A place
that already holds the new bytes is reported as already applied; one that holds the bytes an
earlier layout left is upgraded; any other content aborts the conversion.

### Phase

| Address | Original | New | Purpose |
|---|---|---|---|
| 0x23C9 | `C42D980D` | `C42D980C` | P4IO = 0x0C: P4.0 back to an input |
| 0x3399 | `C52DC00D` | `C52DC00C` | register self-test expects 0x0C |
| 0x02EC, 0x0611, 0x34E8 | `C52C18` | `C5221F` | `SB P1.7` (PC7) instead of P4.0 |
| 0x0648 | `C52C38` | `C5223F` | `MB P1.7, C` |
| 0x0E99, 0x1871 | `C52C28` | `C5222F` | `MB C, P1.7` (read back) |

### Inputs

| Address | Original | New | Purpose |
|---|---|---|---|
| 0x22DB, 0x262E, 0x293A | `620047F2` | `32984800` | `CAL 4898h; NOP`: rebuilt 0x4700 byte |
| 0x2921, 0x4BEA, 0x224D | `62000FF2` | `32AC4800` | `CAL 48ACh; NOP`: rebuilt port A |

Layout v2 also replaced the port A bit 2 read of the A/T-only path (0x27F7, `62000FC22A` ->
`9500000000`). Layout v3 cuts that whole path instead (see D10 below).

### A/T link and routines

The A/T link block `0x4895-0x48C0` is useless on the P07. It becomes `J 48C1h` (the port C
refresh that follows is kept) followed by the two routines:

```
4898  MOV DP, #0F00h      ; rebuilt 0x4700 byte: 0 0 0 PA1 1 PA3 PA4 P4.0
      CLRB A
      MB C, [DP].1        ; PA1
      ROLB A
      SC
      ROLB A
      MB C, [DP].3        ; PA3
      ROLB A
      MB C, [DP].4        ; PA4
      ROLB A
      MB C, P4.0          ; starter
      ROLB A
      RT

48AC  MOV DP, #0F00h      ; rebuilt port A: PA7 P1.2 PA5 1 PA2 0 0 0
      LB A, [DP]
      MB C, P1.2
      MB ACC.6, C
      MB C, [DP].2
      MB ACC.3, C
      ANDB A, #0E8h
      ORB A, #010h
      RT
```

Both end with DP = 0x0F00 and A holding the byte, as the original `MOV DP,#...; LB A,[DP]`
did. Every encoding is one Honda's own code uses, checked against asm662.

### Outputs

| Address | Original | New | Purpose |
|---|---|---|---|
| 0x2364 | `C42098EB` | `C42098FB` | port B initial value 0xFB, as on the P07 |
| 0x236A | `C4229844` | `C42298C8` | port C initial value 0xC8, as on the P07 |
| 0x2733 | `C520F040` | `00000000` | PB6 no longer toggled |
| 0x2744 | `C5200E` | `000000` | PB6 no longer cleared |

### D10 (ELD) on ADC channel 5

The classic boards bring D10 to the analog multiplexer 1, input 0. HTS stores it in RAM 0x3D2
at two places: once a revolution (`MOV DP, #3D2h; LB A, ADCR1H; STB A, [DP]`) and in the
multiplexer scan (`LB A, ADCR1H; STB A, 3D2h[X1]; LB A, ADCR0H; STB A, 3CAh[X1]`). The P07 code
never reads that input and takes its ELD from ADC channel 5, which HTS never reads: on a P07 or
P1G board, D10 read 0 V with layout v2. Everything that reads D10 (flex fuel input D10, O2 Input
ELD, knock input D10, the ELD of the datalog and Honda's own ELD) reads 0x3D2.

| Address | Original | New | Purpose |
|---|---|---|---|
| 0x0AEE | `F563` | `F56B` | once a revolution: `LB A, ADCR5H` instead of `ADCR1H` |
| 0x4CC0 | `F563D0D203F561D0CA03` | `32F32700000000000000` | scan: `CAL 27F3h`, 7 NOPs |
| 0x27F1-0x2815 | A/T-only path | `CB23` + routine + 0xFF | `SJ 2816h`, routine at 0x27F3 |

```
27F1  SJ 2816h            ; the A/T-only path is cut
27F3  CMP A, #0000h       ; A = X1 = the multiplexer input
      JEQ 27FCh
      LB A, ADCR1H        ; inputs 1-7: multiplexer 1, as before
      SJ 27FEh
27FC  LB A, ADCR5H        ; input 0 (D10): ADC channel 5
27FE  STB A, 3D2h[X1]
      LB A, ADCR0H
      STB A, 3CAh[X1]
      RT
```

Checked in the ORSS simulator, then on a bench P07: D10 is read. An image of layout v2
(an earlier private build) is recognised (the A/T-only path with its 0x27F7 place) and gets the D10 places: the
result is the same image as a direct conversion.

### O2 heater code and pin A6

The baserom drives the O2 heater from bit 2 of the P1 image, copied to the 82C55 port C (PC2). On
a P28 that is connector pin A6. On a bench P07-G02, a test light on A6 behaved the
same whether the program held that bit at 0 or at 1: on at key-on, blinking for about 10 s after
the start, then on. The program HTS runs does not drive A6 on this board. A6 is most likely the
heater of the stock LAF sensor, run by the second CPU (not traced on the board yet).

hts2p07 therefore leaves the O2 heater code as baserom v1.15 has it, and checks it at five places:

| Address | Baserom v1.15 | Left by layout v4 | Left by a test build after it |
|---|---|---|---|
| 0x0FEA | `CD0872C22AA2F080CB0D85` | `CD1572C22A000000CB0DFF` | as the baserom |
| 0x0FF5 | `DE1E09DA2106C5B82AA2F080` | 12 x `FF` | `CB0A` + 10 x `FF` |
| 0x2240 | `DB213E` | `CB3F00` | `CB3F00` |
| 0x411F | `C5221A` | `000000` | as the baserom |
| 0x42BB | `A2F080` | `000000` | as the baserom |

Both earlier changes tried to take A6 over as a free output; neither made any difference to A6 on
the bench. An image of layout v4 or of that test build is recognised and gets the baserom's bytes back:
the result is the same image as a direct conversion. Do not count on A6 as an output in HTS 2.22
on a P07 / P1G.

### Why everything sits below 0x5000

The CobraRTP works in 4 KB blocks, and the HTS calibration starts at 0x5F55. With every change
in blocks 0 to 4, a live edit (which rewrites calibration blocks) can never remove the patch,
whichever file HTS has open. The converter refuses to write anything at or above 0x5000.

A pre-release layout (v1) placed the routines in the free areas at 0x5017 and 0x5F23. Images
converted with it are recognised and upgraded; those areas go back to 0xFF. Code that another
modification of the baserom put in these areas is not ours: it is left untouched and the window
and the report say so.

## Wideband input

Baserom v1.15 already lets the closed loop read one of four analog sources (calibration byte
0x5FDE, Close Loop > O2 Input; the selector is annotated in bmgjet's [`HTS115.asm`](https://github.com/bmgjet/ORSS/blob/main/roms/HTS115.asm)):

| Value | HTS label | RAM read | Source on the 66207 |
|---|---|---|---|
| 0 | ELD (d10) | 0x3D2 | analog multiplexer 1, input 0 (ADC channel 5 once converted, see D10 above) |
| 1 | EGR (d12) | 0x67 | ADC channel 3 |
| 2 | B6 | 0x3D5 | analog multiplexer 1, input 3 |
| 3 | O2 (d14) | 0xDA | analog multiplexer 0, input 0, sampled every revolution |

On the P07, D14 belongs to the stock LAF sensor circuit (pump current line) and never reaches
the 66207: multiplexer 0 input 0 reads a constant `0xFF`. D12 reaches ADC channel 3 and reads
an external controller correctly, so the P07 setting is **EGR (d12)**. The HTS datalog already
sends RAM 0x67. The converter does not change any of this; it reports the O2 Input value and
warns when it is not EGR (d12).
