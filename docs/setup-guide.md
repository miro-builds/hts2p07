# Setup guide

The steps are in the order they are done in the workshop.

## 1. Check the board

- P07 board "1560" (02D01560) **with** the M66201 second CPU next to the 66207. This is the
  board hts2p07 is made for.
- P07 variants without the M66201 run P28-style code and do not need this conversion.
- Bench-validated on a P07-G02 (66207 marked 316). The G01 (marked 252) was used for the code
  analysis. The P1G belongs to the same family but has not been tested yet.

## 2. Chip the board

As for a P28, plus the points the PGMFI community found on the P07:

- 28-pin socket in IC3, 74HC373 in IC4, jumper J1;
- solder side: C51 and C52 (0.1 µF), R57 (1 kΩ);
- **Q37**, the alternator control transistor (2SC2240 according to the forum). It is missing
  on some boards and is the known cause of a solid check engine light;
- a 27C256 EPROM of **150 ns or faster**: P07s have been reported going into limp mode with
  200 ns parts. An emulator works as well.

## 3. Prepare the tune in HTS 2.22

- Basemap created from **baserom v1.15** ("Honda Tuning Suite Main Baserom"), P28 base.
- Automatic transmission: disabled.
- O2 heater: disabled. The wideband controller heats its own sensor.
- Do not set any output list (General Purpose Output, Fan Control...) to the O2 Heater output
  (A6): on a P07 / P1G the HTS program does not drive that pin.
- Closed loop: disabled to begin with (see step 6).
- Save the `.bin`.

## 4. Convert with hts2p07

- Start `hts2p07.exe`, drop the `.bin` on the window, check what it says, click
  **Convert for P07 / P1G**.
- It writes `my-tune_P07.bin` and its `.report.txt` next to the original.
- The window warns about anything to check, such as an O2 Input other than EGR (d12). If it
  refuses the file, the file is not an HTS 2.22 baserom v1.15 ROM, or its program was changed by
  another tool: nothing is written.
- A tune converted with an earlier version of hts2p07 is recognised: the button reads
  **Bring up to date**, and the result is the same as a direct conversion.

## 5. Wire the wideband controller to D12

- Controller 0-5 V analog output to **D12** on the ECU's D connector.
- Controller analog ground to **D21 or D22**, the ECU sensor grounds, not an engine ground.
- Controller power and power ground: as its manual says.
- Unplug the stock LAF sensor. The controller's sensor takes its place.
- If the D12 cavity of the harness is empty, add a terminal.

**Do not connect anything to D14.** On the P07, D14 is the pump line of the LAF sensor, driven
by the second CPU. It does not reach the main CPU: HTS would not see it, and the controller
output would be tied to that circuit.

## 6. Set HTS up for the wideband

- **Close Loop > O2 Input > EGR (d12)**. This choice is built into HTS.
- Set the voltage-to-AFR conversion to the controller's output scale.
- Closed loop: wideband mode only, with a target voltage that matches the controller's scale.
  It has not been validated on the P07 yet: enable it after the first runs.

## 7. Load the image, ignition off

- EPROM: burn the `_P07.bin` file.
- Emulator: open the `_P07.bin` in HTS and upload it.
- Never upload the original, unconverted file. When in doubt, drop it on hts2p07 again: an
  already converted file is reported as "Already converted".

## 8. First checks

- Ignition on: the fuel pump primes, then stops. The check engine light comes on.
- Start: the light goes out and the idle is normal.
- A/C: the compressor engages only on request.
- VTEC: engages at the conditions set in HTS.
- Datalog: the wideband value follows the controller.

## 9. Tune live

Once the tune is converted, work in HTS 2.22 as on a P28: edits with the engine running, saves,
uploads. HTS keeps the patch on every save and every upload. Go through hts2p07 again only for a
new tune started from an unconverted file.

## Troubleshooting

| Symptom | Likely cause | What to do |
|---|---|---|
| Pump runs all the time, A/C engages at start, flat engine | Unconverted image, or the original file uploaded from HTS | Convert with hts2p07 and open only the `_P07.bin` in HTS |
| Solid check engine light from start | Q37 missing, or incomplete chipping | Fit Q37; check J1, the socket, the 74HC373, C51/C52/R57 |
| Hard start, limp mode | EPROM too slow | 27C256 at 150 ns or faster |
| Wideband value frozen in the datalog | Wrong input selected, or no analog ground | O2 Input = EGR (d12); controller ground on D21 or D22 |
| hts2p07 refuses the file | Not an HTS 2.22 baserom v1.15 ROM, or program changed by another tool | Start again from a clean v1.15 basemap and carry the tune over |
| D10 (ELD) reads 0 V; flex fuel or knock input on D10 dead | Tune converted with an earlier private build of hts2p07 (layout v2) | Drop it on this version: it is brought up to date |
| Pin A6 on at key-on, blinking for about 10 s after the start, then on, whatever the O2 heater setting | On a P07 the HTS program does not drive A6 (most likely the stock LAF heater, run by the second CPU) | Nothing to change in the tune; do not use A6 as an output |
| hts2p07 says "Converted by an earlier hts2p07" | Tune converted with an earlier private build of hts2p07 | Click "Bring up to date", then reload the file in HTS 2.22 |
