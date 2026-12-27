#!/bin/bash
# Tests install-packages with made-up package managers. It needs no root and installs nothing.
#   Linux/Package/test-install-packages.sh
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
failed=0

# computer <os-release ID line> <manager>...: a folder with those managers, each of which writes down how it was called.
computer() {
    root=$work/$RANDOM; mkdir -p "$root/bin" "$root/etc"
    printf '%s\n' "$1" > "$root/etc/os-release"; shift
    for name in "$@"; do
        cat > "$root/bin/$name" <<EOF
#!/bin/sh
# Whatever it could read here would be the next package's name.
cat > /dev/null
echo "$name \$*" >> "$root/did"
[ "\$1" != --eval ] || { echo "$root/rpm.lock"; exit 0; }
echo "noise that nobody reads"
[ ! -e "$root/$name-fails" ] || { rm -f "$root/$name-fails"; exit 100; }
case "$name \$*" in
    "dpkg-query "*) for last; do :; done; [ ! -e "$root/has-\$last" ] || printf installed ;;
    "rpm -q "*) [ -e "$root/has-\$2" ] ;;esac
EOF
        chmod +x "$root/bin/$name"
    done
    : > "$root/did"; : > "$root/rpm.lock"; : > "$root/locks"
    case $(cat "$root/etc/os-release") in *debian*|*ubuntu*) : > "$root/dpkg.list" ;; esac
    # The same script, looking for its programs in that folder.
    tr -d '\r' < "$here/install-packages" | sed -e "s#/usr/bin/#$root/bin/#g" -e "s#/etc/os-release#$root/etc/os-release#g" \
        -e "s#/proc/locks#$root/locks#g" -e "s#/var/lib/dpkg/info/dpkg.list#$root/dpkg.list#g" > "$root/run"
}
# Another program installs something for a second, the way the kernel lists its lock.
busy() {
    echo "1: POSIX  ADVISORY  WRITE 5456 00:21:$(stat -c %i "$root/rpm.lock") 0 EOF" > "$root/locks"
    { sleep 1; echo "the other one is done" >> "$root/did"; : > "$root/locks"; } > /dev/null 2>&1 &
}
answers() { printf '%s\n' "$@" | sh "$root/run" | tr '\n' ' '; }
check() { if [ "$2" = "$3" ]; then echo "ok    $1"; else echo "FAIL  $1"; echo "      expected: $2"; echo "      got:      $3"; failed=1; fi; }
did() { grep -v '^dpkg-query\|^rpm -q\|^rpm --eval' "$root/did" | sed "s#$root##g" | tr '\n' '|'; }
apt='apt-get -y --no-remove -o DPkg::Lock::Timeout=120 -o Dpkg::Options::=--force-confdef -o Dpkg::Options::=--force-confold install'
ours='apt-get -o DPkg::Lock::Timeout=120 -o Dir::Etc::sourcelist=/etc/apt/sources.list.d/killertools.sources -o Dir::Etc::sourceparts=- -o APT::Get::List-Cleanup=0 update'

computer ID=debian apt-get dpkg-query rpm dnf
check "every name is answered, and the lists are read once" "ready killerpdf 0 killernotes 0 " "$(answers killerpdf killernotes)"
check "on Debian apt does it, even with rpm tools there" "$ours|$apt killerpdf|$apt killernotes|" "$(did)"

# Which of them has a Linux version is the repository's to say, so the helper knows them all.
every=$(grep -oP '^\s*new\("\K\w+' "$here/../../Features/Catalog/KillerApps.cs" | tr '[:upper:]' '[:lower:]')
computer ID=debian apt-get dpkg-query
check "every app in the list gets through" "ready $(printf '%s 0 ' $every)" "$(answers $every)"

computer ID=ubuntu apt-get dpkg-query
check "no other name gets through" "ready refused 64 refused 64 refused 64 refused 64 killerscan 0 " \
    "$(answers 'bash' 'killerpdf; id' '--allow-downgrades' 'killerpdf bash' 'killerscan')"
check "and nothing was run for them" "$ours|$apt killerscan|" "$(did)"

computer ID=ubuntu apt-get dpkg-query
printf '%s\n' '#!/bin/sh' "echo \"\$*\" >> '$root/did'" "case \"\$*\" in *install*) [ -e '$root/second' ] || { : > '$root/second'; exit 100; } ;; esac" > "$root/bin/apt-get"
check "old system lists are read again when an install fails" "ready killershot 0 " "$(answers killershot)"
check "after one more reading" "1" "$(grep -c '^-o DPkg::Lock::Timeout=120 update$' "$root/did")"

computer ID=fedora apt-get dpkg-query dnf rpm
check "a Fedora with Debian's tools on it" "ready killerscan 0 " "$(answers killerscan)"
check "is still a Fedora" "0" "$(grep -c '^apt-get' "$root/did" || true)"

computer ID=fedora dnf rpm; : > "$root/has-killerpdf"
check "Fedora" "ready killerpdf 0 killermcp 0 " "$(answers killerpdf killermcp)"
check "what is there is upgraded, the rest is installed" "dnf -y --refresh --repo=killertools makecache|dnf -y upgrade killerpdf|dnf -y install killermcp|" "$(did)"

computer 'ID="opensuse-leap"' zypper rpm dnf; : > "$root/has-killendar"
check "openSUSE" "ready killendar 0 killerpdf 0 " "$(answers killendar killerpdf)"
check "with zypper, and the key that came with the package" \
    "rpm --import /usr/share/killersetup/killertools.asc|zypper --non-interactive refresh killertools|zypper --non-interactive update killendar|zypper --non-interactive install killerpdf|" "$(did)"

computer ID=opensuse-tumbleweed zypper rpm
printf '%s\n' '#!/bin/sh' "echo \"waits \$ZYPP_LOCK_TIMEOUT\" >> '$root/did'" > "$root/bin/zypper"
answers killerpdf > /dev/null
check "zypper waits for another installation, as apt does" 2 "$(grep -cx 'waits 120' "$root/did")"

computer ID=fedora dnf rpm; busy
answers killerpdf > /dev/null
check "dnf, which doesn't wait by itself, starts when the other one is done" \
    "the other one is done|dnf -y --refresh --repo=killertools makecache|dnf -y install killerpdf|" "$(did)"

computer 'ID="opensuse-leap"' zypper rpm; busy
answers killerpdf > /dev/null
check "the key is taken in when the other one is done" "the other one is done" "$(grep -v '^rpm --eval' "$root/did" | head -1)"

computer ID=fedora dnf rpm
printf '%s\n' '#!/bin/sh' "echo \"dnf \$*\" >> '$root/did'" "case \"\$*\" in *install*) [ -e '$root/second' ] || { : > '$root/second'; exit 1; } ;; esac" > "$root/bin/dnf"
check "dnf gets a second try, for the other one may have begun in between" "ready killershot 0 " "$(answers killershot)"

computer ID=fedora dnf rpm
touch "$root/dnf-fails"  # the first call, which is the refresh
check "a refresh that fails is no reason not to try" "ready killerpdf 0 " "$(answers killerpdf)"

computer ID=arch pacman
check "another system is told so" "unsupported " "$(answers killerpdf)"

computer ID=fedora dnf rpm
printf '%s\n' '#!/bin/sh' "case \"\$*\" in *install*) sleep 1; : > '$root/finished' ;; esac" > "$root/bin/dnf"
{ printf 'killerpdf\n'; sleep 0.2; } | sh "$root/run" | head -1 > /dev/null || true
for _ in 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20; do [ -e "$root/finished" ] && break; sleep 0.1; done
check "a window that is gone doesn't cut an install short" yes "$([ -e "$root/finished" ] && echo yes)"

[ $failed = 0 ] && echo "All passed."
exit $failed
