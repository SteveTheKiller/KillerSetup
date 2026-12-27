#!/bin/bash
# Check the killersetup packages without installing anything.
#   Linux/Package/test-packages.sh <folder build-packages.sh wrote to> <version>
set -euo pipefail
folder=$(realpath "$1") version=$2
here=$(cd "$(dirname "$0")" && pwd)
deb=$folder/killersetup_${version}_amd64.deb rpmfile=$folder/killersetup-${version}-1.x86_64.rpm appimage=$folder/killersetup-${version}-x86_64.AppImage
fail() { echo "FAIL: $1" >&2; exit 1; }
for f in "$deb" "$rpmfile" "$appimage"; do [ -f "$f" ] || fail "$f was not built"; done
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# The .deb: all of it root's, nothing others can change, no scripts.
dpkg-deb --contents "$deb" > "$work/contents"
if awk '$2 != "root/root"' "$work/contents" | grep -q .; then fail "a packaged file does not belong to root"; fi
if awk '$1 !~ /^l/ && (substr($1, 6, 1) == "w" || substr($1, 9, 1) == "w")' "$work/contents" | grep -q .; then fail "another account can change a packaged file"; fi
if grep -qE '\.(dbg|pdb|xml)$' "$work/contents"; then fail "the package carries debug files"; fi
[ -z "$(dpkg-deb --ctrl-tarfile "$deb" | tar -t | grep -E '/(pre|post)(inst|rm)$')" ] || fail "the .deb runs scripts as root"
[ "$(dpkg-deb --field "$deb" Version)" = "$version" ] || fail "the .deb is not version $version"
depends=$(dpkg-deb --field "$deb" Depends)
# Ubuntu 22.04 has glibc 2.35 and ICU 70, and Debian 12 has glibc 2.36 and ICU 72.
needs=$(sed -n 's/.*libc6 (>= \([0-9.]*\)).*/\1/p' <<< "$depends")
[ -n "$needs" ] && dpkg --compare-versions "$needs" le 2.35 || fail "the app needs glibc ${needs:-of an unknown version}, and Ubuntu 22.04 has 2.35"
for part in 'libicu70\b' 'libicu72\b' 'pkexec | policykit-1'; do grep -q "$part" <<< "$depends" || fail "the .deb does not name $part"; done

root=$work/deb
dpkg-deb --extract "$deb" "$root"
dpkg-deb --control "$deb" "$work/control"
[ "$(readlink "$root/usr/bin/killersetup")" = /opt/KillerSetup/KillerSetup ] || fail "killersetup is not on the PATH"
[ -x "$root$(sed -n 's/^Exec=//p' "$root/usr/share/applications/KillerSetup.desktop")" ] || fail "the menu entry starts nothing"
for size in 16 24 32 48 64 128 256; do
    icon=$root/usr/share/icons/hicolor/${size}x$size/apps/killersetup.png
    # A PNG says its width and height behind sixteen bytes.
    [ -f "$icon" ] && [ "$(od -An -tx1 -N24 "$icon" | tr -d ' \n')" = "89504e470d0a1a0a0000000d49484452$(printf '%08x%08x' "$size" "$size")" ] || fail "the $size pixel icon is missing"
done
for part in copyright avalonia-LICENSE.txt; do [ -s "$root/usr/share/doc/killersetup/$part" ] || fail "$part is missing"; done

# The helper is where polkit's rule and the app say, and is a plain Unix file. A carriage return would break it.
helper=$(sed -n 's|.*policykit.exec.path">\(.*\)</annotate>.*|\1|p' "$root/usr/share/polkit-1/actions/net.killertools.killersetup.policy")
[ -x "$root$helper" ] || fail "polkit's rule names $helper, which is not in the package"
grep -q "\"$helper\"" "$here/../PackageWork.cs" || fail "the app starts another helper than $helper"
if grep -q $'\r' "$root$helper"; then fail "the helper has Windows line ends"; fi
sh -n "$root$helper" || fail "the helper is not a script"

# apt takes the repository as the package sets it up: the list, and the key where the list says.
key=$(sed -n 's/^Signed-By: //p' "$root/etc/apt/sources.list.d/killertools.sources")
[ -s "$root$key" ] || fail "the list names the key $key, which is not in the package"
printf '%s\n' /etc/apt/sources.list.d/killertools.sources "$key" | cmp -s - "$work/control/conffiles" || fail "the list and its key do not stay together when the package is removed"
if command -v gpg > /dev/null; then
    [ "$(gpg --batch --with-colons --show-keys "$root$key" 2> /dev/null | awk -F: '$1 == "fpr" { print $10; exit }')" = 4E56189FB92F45E209477D2434EB09426BAF83A0 ] || fail "the key is not the Killer Tools package key"
fi

# The .rpm: the same files, apart from the repository.
rpm -qp --qf '[%{FILEMODES:perms} %{FILEUSERNAME} %{FILEGROUPNAME} %{FILENAMES}\n]' "$rpmfile" > "$work/rpm-files" 2> /dev/null
if awk '$2 != "root" || $3 != "root"' "$work/rpm-files" | grep -q .; then fail "a file in the .rpm does not belong to root"; fi
if awk '$1 !~ /^l/ && (substr($1, 6, 1) == "w" || substr($1, 9, 1) == "w")' "$work/rpm-files" | grep -q .; then fail "another account can change a file in the .rpm"; fi
[ "$(rpm -qp --qf '%{BUILDHOST}' "$rpmfile" 2> /dev/null)" = localhost ] || fail "the .rpm names the computer it was built on"
rpm -qp --requires "$rpmfile" 2> /dev/null | grep -qx /usr/bin/pkexec || fail "the .rpm does not ask for pkexec"
if rpm -qp --requires "$rpmfile" 2> /dev/null | grep -qE 'libSkiaSharp|libHarfBuzzSharp'; then fail "the .rpm asks the system for its own libraries"; fi
mkdir "$work/rpm"
rpm2cpio "$rpmfile" | (cd "$work/rpm" && cpio -idm --quiet 2> /dev/null)
for part in opt usr/bin usr/share/applications usr/share/icons usr/share/polkit-1 usr/share/doc; do
    diff -r --no-dereference "$root/$part" "$work/rpm/$part" > /dev/null || fail "the .rpm and the .deb differ in $part"
done

# What the .rpm's only script leaves in the system, tried in a folder of its own. rpm never removes what no package brought.
if grep -q ' /etc/' "$work/rpm-files"; then fail "removing the .rpm would take the repository with it"; fi
rpm -qp --scripts "$rpmfile" 2> /dev/null > "$work/scripts"
[ "$(grep -c 'scriptlet' "$work/scripts")" = 1 ] && grep -q '^postinstall scriptlet (using /bin/sh)' "$work/scripts" || fail "the .rpm runs another script than the one after installing"
sed -e 1d -e "s|/etc/|$work/rpm/etc/|g" -e "s|/usr/share/|$work/rpm/usr/share/|g" "$work/scripts" > "$work/set-up"
mkdir -p "$work/rpm/etc/yum.repos.d"
sh -eu "$work/set-up" 1 || fail "the script after installing breaks off"
repo=$work/rpm/etc/yum.repos.d/killertools.repo
[ -s "$repo" ] && [ ! -e "$work/rpm/etc/zypp" ] || fail "the repository is not exactly where this system looks"
key=$(sed -n 's|^gpgkey=file://||p' "$repo")
[ -s "$work/rpm$key" ] || fail "the repository names the key $key, which is not there"
echo changed >> "$repo"; sh -eu "$work/set-up" 1
grep -qx changed "$repo" || fail "installing again overwrites a changed repository file"
rm "$repo"; sh -eu "$work/set-up" 2
[ ! -e "$repo" ] || fail "an update brings back a repository that was taken away"

# The AppImage has the app and nothing that needs root.
(cd "$work" && "$appimage" --appimage-extract > /dev/null)
image=$work/squashfs-root
[ -x "$image/AppRun" ] && [ -x "$image/usr/lib/killersetup/KillerSetup" ] || fail "the AppImage would start nothing"
cmp -s "$image/usr/lib/killersetup/KillerSetup" "$root/opt/KillerSetup/KillerSetup" || fail "the AppImage has another program than the .deb"
[ -z "$(find "$image" -name install-packages -o -name '*.policy')" ] || fail "the AppImage carries the helper"
grep -qx "X-AppImage-Version=$version" "$image/KillerSetup.desktop" || fail "the AppImage does not say its version"
grep -qx 'Exec=KillerSetup' "$image/KillerSetup.desktop" || fail "the AppImage's menu entry starts another program"

# Everything the program is linked with, and nothing the packages don't name.
other=$(objdump -p "$root"/opt/KillerSetup/KillerSetup "$root"/opt/KillerSetup/*.so | sed -n 's/^ *NEEDED *//p' | sort -u \
    | grep -vE '^(libc|libm|libdl|libpthread|librt|libgcc_s|libstdc\+\+|libfontconfig|ld-linux-x86-64)\.so' || true)
[ -z "$other" ] || fail "the program is linked with $other, which no package names"
echo "The packages are fine. The app needs glibc $needs."
