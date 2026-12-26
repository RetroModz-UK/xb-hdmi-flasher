#!/bin/sh
# Builds "XB-HDMI Flasher 1.1.exe" (.NET Framework 4.8, part of Windows 10 and 11). Run from this folder.
set -e
R=""; for f in logo.png guide.html job.tcl openocd.zip debugprobe_on_pico.uf2 xb-hdmi-board.bin zadig.exe Flasher.cs build.sh BUILD.md app.ico; do R="$R -resource:$f,$f"; done
mcs -sdk:4.5 -target:winexe -platform:anycpu -optimize+ -win32icon:app.ico \
  -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Management.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll \
  $R -out:"XB-HDMI Flasher 1.1.exe" Flasher.cs
