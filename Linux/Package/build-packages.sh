#!/bin/bash
# Build KillerSetup natively and pack the same files three ways:
#   killersetup_<version>_amd64.deb         for Debian and Ubuntu, installs in /opt/KillerSetup
#   killersetup-<version>-1.x86_64.rpm      for Fedora and openSUSE, installs in /opt/KillerSetup
#   killersetup-<version>-x86_64.AppImage   one file for systems without apt, dnf or zypper
#   Linux/Package/build-packages.sh <output folder>
# Run it on 64-bit Linux with the .NET 10 SDK, clang, binutils, python3, dpkg-deb, rpmbuild, curl and mksquashfs.
# Both packages set up the Killer Tools package repository with its key, and carry the helper that installs the apps from
# it as root. The AppImage has neither. Only the .rpm runs a script, set-up-repository, and only when it is installed.
# APPIMAGE_STARTER can name an already downloaded AppImage starter. It is checked like a fresh one.
set -euo pipefail
output=$(realpath -m "${1:?Give the folder for the packages.}")
source=$(realpath "$(dirname "$0")/../..")
here=$source/Linux/Package
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
version=$(grep -oP '(?<=<Version>)\d+\.\d+\.\d+(?=</Version>)' "$source/KillerSetup.csproj")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
umask 022

python3 "$source/Linux/translate.py" > "$work/translate.log" || { cat "$work/translate.log" >&2; exit 1; }
"$dotnet" publish "$source/Linux/KillerSetup.Linux.csproj" -c Release -r linux-x64 -p:KsNative=true -o "$work/published" > "$work/publish.log" 2>&1 \
    || { grep -E 'error|rror\(s\)' "$work/publish.log" >&2 || tail -20 "$work/publish.log" >&2; exit 1; }

# What every package has.
root=$work/package
app=$root/opt/KillerSetup
doc=$root/usr/share/doc/killersetup
mkdir -p "$app" "$doc" "$root/usr/bin"
install -m 755 "$work/published/KillerSetup" "$app/KillerSetup"
install -m 644 "$work"/published/*.so "$app/"
ln -s /opt/KillerSetup/KillerSetup "$root/usr/bin/killersetup"
# The window tells the desktop it is "KillerSetup", and the menu entry is found by that name.
install -D -m 644 "$here/KillerSetup.desktop" "$root/usr/share/applications/KillerSetup.desktop"
python3 - "$source/Assets/Apps/KillerSetup.ico" "$root/usr/share/icons/hicolor" 16 24 32 48 64 128 256 <<'EOF'
import os, struct, sys
ico = open(sys.argv[1], "rb").read()
entries = [struct.unpack_from("<BBBBHHII", ico, 6 + 16 * i) for i in range(struct.unpack_from("<H", ico, 4)[0])]
pictures = {entry[0] or 256: ico[entry[7]:entry[7] + entry[6]] for entry in entries}
for size in sys.argv[3:]:
    folder = f"{sys.argv[2]}/{size}x{size}/apps"
    os.makedirs(folder)
    open(folder + "/killersetup.png", "wb").write(pictures[int(size)])
EOF

install -m 644 "$source/LICENSE" "$doc/copyright"
install -m 644 "$source"/Fonts/*OFL.txt "$source"/Fonts/*LICENSE.txt "$doc/"
packages=${NUGET_PACKAGES:-$HOME/.nuget/packages}
for part in skiasharp.nativeassets.linux harfbuzzsharp.nativeassets.linux runtime.linux-x64.microsoft.dotnet.ilcompiler; do
    # A library is listed as "name/version"; the compiler, fetched beside them, as "name": "version".
    used=$(grep -oiP "\"$part(/\K[^\"]+(?=\": *\{)|\": *\"\K[^\"]+)" "$source/Linux/obj/project.assets.json" | head -1 || true)
    # The notices must be the ones of the version that was built, never another cached one.
    [ -n "$used" ] && [ -d "$packages/$part/$used" ] || { echo "The $part version that was built was not found." >&2; exit 1; }
    for notice in "$packages/$part/$used"/LICENSE* "$packages/$part/$used"/THIRD-PARTY-NOTICES*; do
        [ ! -f "$notice" ] || install -m 644 "$notice" "$doc/$part-$(basename "$notice")"
    done
done
# Avalonia's packages name the MIT license without carrying its text, so it is written out with their copyright line.
avalonia_used=$(grep -oiP '"avalonia/\K[^"]+(?=": *\{)' "$source/Linux/obj/project.assets.json" | head -1 || true)
avalonia=$(sed -n 's:.*<copyright>\(.*\)</copyright>.*:\1:p' "$packages/avalonia/$avalonia_used/avalonia.nuspec" 2>/dev/null || true)
[ -n "$avalonia" ] || { echo "Avalonia's copyright line was not found." >&2; exit 1; }
{ printf 'Avalonia\nThe MIT License (MIT)\n%s\n\n' "$avalonia"; sed -n '/^Permission is hereby granted/,$p' "$doc/skiasharp.nativeassets.linux-LICENSE.txt"; } > "$doc/avalonia-LICENSE.txt"
glibc=$(objdump -T "$app"/KillerSetup "$app"/*.so | grep -oP 'GLIBC_\K[0-9.]+' | sort -V | tail -1)
cp -a "$root" "$work/appimage"   # before the parts that only a package manager's system needs

# What only the packages have. Nobody but root can change the helper in /opt, and polkit names it by its full path.
install -m 755 "$here/install-packages" "$app/install-packages"
install -D -m 644 "$here/net.killertools.killersetup.policy" "$root/usr/share/polkit-1/actions/net.killertools.killersetup.policy"
cp -a "$root" "$work/rpmroot"

# The .deb has the repository in apt's form. The key is the published one, without its text wrapping.
install -D -m 644 "$here/killertools.sources" "$root/etc/apt/sources.list.d/killertools.sources"
mkdir -p "$root/usr/share/keyrings" "$root/DEBIAN"
python3 - "$here/killertools.asc" "$root/usr/share/keyrings/killertools.gpg" <<'EOF'
import base64, sys
lines = open(sys.argv[1]).read().split("\n\n", 1)[1].split("-----END")[0].split()
open(sys.argv[2], "wb").write(base64.b64decode("".join(line for line in lines if not line.startswith("="))))
EOF
# A removed package leaves its conffiles. The key has to stay with the list that names it, or apt would refuse the list.
printf '%s\n' /etc/apt/sources.list.d/killertools.sources /usr/share/keyrings/killertools.gpg > "$root/DEBIAN/conffiles"
# ICU, OpenSSL and the X11 and Wayland libraries are opened by name while it runs, so nothing in the files lists them.
cat > "$root/DEBIAN/control" <<EOF
Package: killersetup
Version: $version
Architecture: amd64
Maintainer: Steve the Killer <packages@killertools.net>
Section: admin
Priority: optional
Homepage: https://killertools.net/setup
Installed-Size: $(du -sk "$root/opt" "$root/usr" "$root/etc" | awk '{ total += $1 } END { print total }')
Depends: libc6 (>= $glibc), libgcc-s1, libstdc++6, ca-certificates, pkexec | policykit-1, libfontconfig1, libicu78 | libicu77 | libicu76 | libicu74 | libicu72 | libicu70, libssl3t64 | libssl3, libx11-6, libice6, libsm6, libxcursor1, libxext6, libxfixes3, libxi6, libxrandr2, libxkbcommon0, libwayland-client0, libwayland-cursor0
Recommends: fonts-liberation, xdg-utils
Description: Installs and updates the Killer Tools
 KillerSetup shows the Killer Tools that have a Linux version, which of them are
 installed and which have an update, and installs the ones you pick.
 .
 This package also sets up the Killer Tools package repository, so your system
 updates the apps and KillerSetup itself. Removing KillerSetup removes nothing
 else: the apps and the repository stay.
EOF
(cd "$root" && find opt usr etc -type f -print0 | sort -z | xargs -0 md5sum) > "$root/DEBIAN/md5sums"
mkdir -p "$output"
package=killersetup_${version}_amd64.deb
dpkg-deb --root-owner-group -Zxz --build "$root" "$work/$package" > /dev/null
cp --no-preserve=all "$work/$package" "$output/$package"
echo "$output/$package"

# rpm removes every file a package brought, and the repository has to stay for the apps. So the .rpm has a copy of it and of
# its key, and set-up-repository puts them where dnf and zypper look. Both read the same form.
install -D -m 644 "$here/killertools.repo" "$work/rpmroot/usr/share/killersetup/killertools.repo"
install -D -m 644 "$here/killertools.asc" "$work/rpmroot/usr/share/killersetup/killertools.asc"
rpmtop=$work/rpm
mkdir -p "$rpmtop/SPECS" "$rpmtop/RPMS"
icu=$(for n in 78 77 76 75 74 73 72 71 70; do printf 'libicuuc.so.%s()(64bit) or ' "$n"; done)
cat > "$rpmtop/SPECS/killersetup.spec" <<EOF
Name: killersetup
Version: $version
Release: 1
Summary: Installs and updates the Killer Tools
License: GPL-3.0-only
URL: https://killertools.net/setup
ExclusiveArch: x86_64
AutoReqProv: yes
%global __provides_exclude_from ^/opt/KillerSetup/.*\$
%global __requires_exclude ^lib(SkiaSharp|HarfBuzzSharp)\\\\.so.*\$
%global debug_package %{nil}
%global __strip /bin/true
%global __brp_strip /bin/true
%global __os_install_post %{nil}
Requires: ca-certificates, /usr/bin/pkexec
Requires(post): coreutils
Requires: (${icu% or })
Requires: libssl.so.3()(64bit), libfontconfig.so.1()(64bit), libX11.so.6()(64bit), libICE.so.6()(64bit), libSM.so.6()(64bit)
Requires: libXcursor.so.1()(64bit), libXext.so.6()(64bit), libXfixes.so.3()(64bit), libXi.so.6()(64bit), libXrandr.so.2()(64bit)
Requires: libxkbcommon.so.0()(64bit), libwayland-client.so.0()(64bit), libwayland-cursor.so.0()(64bit)
Recommends: liberation-fonts, xdg-utils

%description
KillerSetup shows the Killer Tools that have a Linux version, which of them are
installed and which have an update, and installs the ones you pick.

This package also sets up the Killer Tools package repository, so your system
updates the apps and KillerSetup itself. Removing KillerSetup removes nothing
else: the apps and the repository stay.

%install
cp -a "$work/rpmroot/." %{buildroot}/

%post -f $here/set-up-repository

%files
%defattr(-,root,root,-)
/opt/KillerSetup
/usr/bin/killersetup
/usr/share/applications/KillerSetup.desktop
/usr/share/icons/hicolor/*/apps/killersetup.png
/usr/share/killersetup
/usr/share/polkit-1/actions/net.killertools.killersetup.policy
%doc /usr/share/doc/killersetup
EOF
# The build computer's name is nobody's business.
rpmbuild --quiet -bb --define "_topdir $rpmtop" --define "_build_id_links none" --define "_buildhost localhost" "$rpmtop/SPECS/killersetup.spec" > "$work/rpm.log" 2>&1 \
    || { cat "$work/rpm.log" >&2; exit 1; }
rpm=killersetup-${version}-1.x86_64.rpm
cp --no-preserve=all "$rpmtop/RPMS/x86_64/$rpm" "$output/$rpm"
echo "$output/$rpm"

# The AppImage is the AppImage starter, then a compressed folder with the same app, libraries, menu entry, icons and
# notices. The starter is refused unless it is the one third_party/AppImage/VENDORING.md names.
starter=$work/runtime-x86_64
if [ -n "${APPIMAGE_STARTER:-}" ]; then cp "$APPIMAGE_STARTER" "$starter"
else curl -fsSL -o "$starter" https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64; fi
echo "2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d  $starter" | sha256sum -c --quiet - \
    || { echo "The AppImage starter is not the one third_party/AppImage/VENDORING.md names." >&2; exit 1; }
appdir=$work/AppDir
mkdir -p "$appdir/usr/lib/killersetup" "$appdir/usr/share"
cp -a "$work/appimage/opt/KillerSetup/." "$appdir/usr/lib/killersetup/"
cp -a "$work"/appimage/usr/share/{applications,icons,doc} "$appdir/usr/share/"
install -m 644 "$source/third_party/AppImage/LICENSE.txt" "$appdir/usr/share/doc/killersetup/appimage-runtime-LICENSE.txt"
# An AppImage has no fixed path, so its menu entry names the program, and the desktop's AppImage tools put the path in.
sed -e 's|^Exec=/opt/KillerSetup/KillerSetup|Exec=KillerSetup|' -e '/^\[Desktop Entry\]$/a X-AppImage-Version='"$version" \
    "$here/KillerSetup.desktop" > "$appdir/KillerSetup.desktop"
cp -a "$appdir/KillerSetup.desktop" "$appdir/usr/share/applications/KillerSetup.desktop"
cp -a "$appdir/usr/share/icons/hicolor/256x256/apps/killersetup.png" "$appdir/killersetup.png"
ln -s killersetup.png "$appdir/.DirIcon"
install -m 755 "$here/AppRun" "$appdir/AppRun"
mksquashfs "$appdir" "$work/files" -root-owned -noappend -comp zstd -Xcompression-level 19 -b 1M -no-progress -quiet
appimage=killersetup-${version}-x86_64.AppImage
cat "$starter" "$work/files" > "$work/$appimage"
cp --no-preserve=all "$work/$appimage" "$output/$appimage"
chmod 755 "$output/$appimage"
echo "$output/$appimage"
