# Building XB-HDMI Flasher

A standalone Windows app (not a Toolkit plugin or patch). `sh build.sh` makes `XB-HDMI Flasher 1.1.exe` with Mono's `mcs`.
Everything in this folder is packed inside the exe; "Save source files" in the app writes it all back out.

| File | What it is |
|---|---|
| Flasher.cs | The app |
| job.tcl | What the programmer does to the board (check, back up, write) |
| guide.html | The printable guide |
| xb-hdmi-board.bin | Our firmware 0.3.1. Replace it and change `BuiltIn` in Flasher.cs for a new version |
| openocd.zip | xPack OpenOCD 0.12.0-7 for Windows (GPL, licences inside) |
| debugprobe_on_pico.uf2 | Raspberry Pi debugprobe (MIT), turns an RP2040 board into the programmer |
| zadig.exe | Zadig 2.9 (GPL), only used by Fix driver |
