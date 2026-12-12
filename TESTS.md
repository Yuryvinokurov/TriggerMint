# Release checks · 2.0.1

The results below describe one Windows x64 setup. They do not certify compatibility or security.

## Reproduce

1. Build on Windows with `build.cmd test`. A successful run returns exit code 0. The output covers 1,400 packet combinations, a 100,000-iteration write simulation and additional assertions. Many of the latter check pairs of rectangles on the generated screens. These counts do not represent individual play sessions.
2. Extract into an empty local folder. Start the exe as a standard user. Test one USB controller and keep other trigger tools closed. Check the version and the HID counter.
3. With the window minimized, launch one of the bundled games. Verify the filename and active preset, leave it running, then exit. Repeat for the second game. Only expect one write per effect change for one connected device. The HID counter records successful writes. It cannot measure physical resistance.
4. Verify profiles in a disposable Windows account before changing or removing existing profiles. Test both languages, creating variants, changing the preferred preset, recovery after a malformed settings file, and normal shutdown.

## Observations on the local Windows build

| Area | Observed result |
| --- | --- |
| Compilation | Passed with warnings treated as errors for the app and separate verification executable |
| USB and Bluetooth packets | Passed 1,400 combinations across five report lengths, input parsing, reference CRC, rejected lengths, bounds and untouched fields |
| Repeated command regression | 100,000 simulated iterations yielded three writes across idle, first preset, unchanged preset, second preset and release |
| Additional checks | 5,895 assertions passed on the test machine, including both UI languages, button fit and overlap, persistence, invalid data, maximum list size, mode logic and process enumeration |
| Standard DualSense USB | The installed 2.0.1 app detected the pad, read trigger travel and reported successful writes |
| HITMAN | The launcher did not trigger a preset. With HITMAN3.exe running, the counter went from 0 to 1 and stayed there. After exit it became 2. Repeating mechanical sounds from the earlier test build were no longer heard |
| Red Dead Redemption 2 | RDR2.exe was detected and the counter went from 2 to 3. It stayed at 3 while the game ran |
| Local build review | Reviewed managed dependencies, native imports, source and binary strings for network and process-launch APIs. No such calls were identified in the app. No runtime network trace or antivirus verdict is claimed |

## Remaining coverage

Bluetooth hardware, DualSense Edge, simultaneous physical controllers, long sessions, active unplugging, sleep and resume, every scale factor, actual force measurements and in-game conflicts across different Steam Input configurations remain unverified. A program writing successfully does not guarantee that another tool or the game will preserve the effect.

The binary is unsigned. Rebuilding with the legacy framework compiler may generate different hashes. Use the checksum that corresponds to the specific distribution you downloaded.
