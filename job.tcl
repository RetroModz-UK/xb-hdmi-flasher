# XB-HDMI Flasher jobs. Only the chip's 64 KB of program memory is ever written: never the option bytes, never an unlock.
source [find interface/cmsis-dap.cfg]
transport select swd
source [find target/stm32f0x.cfg]
adapter speed 500
gdb_port disabled
tcl_port disabled
telnet_port disabled

proc rd {a} { return [lindex [read_memory $a 32 1] 0] }
proc app {s} { echo "APP:$s" }
# version of the XB-HDMI copy in a slot, or 0
proc slotver {a} { if {[rd $a] != 0x31484258} { return 0 }; return [expr {[rd [expr {$a + 4}]] + 0}] }
proc look {} {
    set id [expr {[rd 0x40015800] & 0xFFF}]
    set kb [expr {[rd 0x1FFFF7CC] & 0xFFFF}]
    set lock [expr {([rd 0x4002201C] >> 1) & 3}]
    app "BOARD [format 0x%03X $id] $kb $lock"
    if {$id != 0x440 || $kb != 64} { app "STOP notboard"; return 0 }
    if {$lock != 0} { app "STOP locked"; return 0 }
    set a [slotver 0x08001000]; set b [slotver 0x08008000]
    app "VER [expr {$a > $b ? $a : $b}]"
    return 1
}
# reads without stopping the chip, so a running Xbox picture is left alone
proc job_check {} { init; look; app "DONE" }
proc save_copy {file} {
    app "STEP 20 Making a backup"
    dump_image $file 0x08000000 0x10000
    if {[file size $file] != 65536} { error "backup is the wrong size" }
    verify_image $file 0x08000000 bin
    app "SAVED"
}
proc job_backup {file} { init; if {![look]} { return }; halt; save_copy $file; resume; app "DONE" }
# write a file, check it, and put the backup back if anything goes wrong
proc job_write {image backup} {
    init
    reset halt
    if {![look]} { reset run; return }
    if {[catch { save_copy $backup } why]} { app "STOP nobackup"; reset run; return }
    app "STEP 45 Erasing and writing"
    if {[catch {
        flash write_image erase $image 0x08000000 bin
        app "STEP 80 Checking byte for byte"
        verify_image $image 0x08000000 bin
    } why]} {
        app "STEP 85 That went wrong, putting the old contents back"
        if {[catch { reset halt; flash write_image erase $backup 0x08000000 bin; verify_image $backup 0x08000000 bin }]} {
            app "STOP broken"
        } else { app "STOP restored" }
        reset run
        return
    }
    reset halt
    look
    reset run
    app "DONE"
}
