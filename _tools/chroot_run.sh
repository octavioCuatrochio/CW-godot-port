#!/bin/bash
# For sessions on the "workpc" machine (Linux Mint, glibc 2.39) with this disk mounted: the disk's toolchain needs glibc 2.44.
# Usage: sudo _tools/chroot_run.sh 'cd ~/Desktop/CW/CW_Godot && dotnet build'   (outputs in the chroot's /tmp = <mount>/tmp)
# (run as root via sudo) run "$1" inside the mounted battlestation root as uid 1000, HOME=/home/battlestation.
# "--umount" removes the bind mounts. The /dev and /sys binds are made rslave (and rprivate before unmounting): with the
# host's shared propagation, unmounting a plain rbind also unmounted the HOST's /dev/pts, /dev/shm, /sys/fs/cgroup, ...
# (happened 2026-11-27: no new terminals, Slack/VS Code wouldn't start).
R=/media/workpc/1f162086-ac53-4c5e-96a2-d1dc72b0fa2d
if [ "$1" = "--umount" ]; then for m in tmp proc sys dev; do mountpoint -q $R/$m && { mount --make-rprivate $R/$m; umount -R $R/$m 2>/dev/null || umount -R -l $R/$m; }; done; exit 0; fi
mountpoint -q $R/dev  || { mount --rbind /dev $R/dev && mount --make-rslave $R/dev; }
mountpoint -q $R/sys  || { mount --rbind /sys $R/sys && mount --make-rslave $R/sys; }
mountpoint -q $R/proc || mount -t proc proc $R/proc
mountpoint -q $R/tmp  || { mount -t tmpfs -o mode=1777 tmpfs $R/tmp; }
exec chroot --userspec=1000:1000 $R /usr/bin/env -i HOME=/home/battlestation USER=battlestation PATH=/usr/local/bin:/usr/bin:/bin \
  LANG=C.UTF-8 TERM=dumb DOTNET_CLI_TELEMETRY_OPTOUT=1 /bin/bash -lc "$1"
