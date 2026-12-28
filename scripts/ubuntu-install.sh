#!/bin/bash

set -euo pipefail

LATEST_SOURCES=false
for arg in "$@"; do
    if [[ "$arg" == "--latest" ]]; then
        echo "Using latest sources! Not sources related to version."
        LATEST_SOURCES=true
    fi
done

sourceCodeInstallationDirectory=/usr/local/src/dotnet-ftps-server
binariesInstallationDirectory=/usr/local/dotnet-ftps-server

if [ "${EUID}" -eq 0 ]; then
    echo "Please do not run this script with sudo, root permissions"
    exit 1
fi

umask 077
if [ -z "${HOME:-}" ] || [ ! -d "${HOME}" ] || [ ! -w "${HOME}" ]; then
    echo "HOME must be a writable directory." >&2
    exit 1
fi
cache_root="${XDG_CACHE_HOME:-${HOME}/.cache}"
mkdir -p "${cache_root}"
workdir=$(mktemp -d "${cache_root}/ftps-server-install.XXXXXXXXXX")
chmod 700 "${workdir}"
export TMPDIR="${workdir}"
cleanup() {
    rm -rf "${workdir}"
}
trap cleanup EXIT

download() {
    local url=$1
    local destination=$2
    wget --https-only -O "${destination}" "${url}" </dev/null
}

echo
echo Install .Net 11
echo
dotnet_install_script="${workdir}/dotnet-install.sh"
download "https://dot.net/v1/dotnet-install.sh" "${dotnet_install_script}"
if ! grep -q "dotnet-install" "${dotnet_install_script}"; then
    echo "Downloaded .NET install script failed a basic content check." >&2
    exit 1
fi
chmod 700 "${dotnet_install_script}"
"${dotnet_install_script}" --channel 11.0 </dev/null
export DOTNET_ROOT="${DOTNET_ROOT:-${HOME}/.dotnet}"
export PATH="${DOTNET_ROOT}:${PATH}"
if ! command -v dotnet >/dev/null 2>&1; then
    echo "dotnet was not found after installing the .NET SDK." >&2
    exit 1
fi
sudo env DEBIAN_FRONTEND=noninteractive apt-get install -y dbus-x11 unzip fonts-noto-color-emoji </dev/null
echo

echo
echo Cleaning installation directories
echo
sudo rm -rf "${sourceCodeInstallationDirectory}"
sudo rm -rf "${binariesInstallationDirectory}"

echo
echo Get source code
echo
version=$(wget --https-only -qO- "https://api.github.com/repos/drweb86/dotnet-ftps-server/releases/latest" </dev/null | grep '"tag_name"' | cut -d'"' -f4)
if [[ ! "${version}" =~ ^[0-9]{4}\.[0-9]{2}\.[0-9]{2}$ ]]; then
    echo "Unexpected release version: ${version}" >&2
    exit 1
fi
echo "Latest release: ${version}"

source_zip="${workdir}/dotnet-ftps-server-src.zip"
extract_dir="${workdir}/src"
mkdir -p "${extract_dir}"

if [ "${LATEST_SOURCES}" = true ]; then
    download "https://github.com/drweb86/dotnet-ftps-server/archive/refs/heads/main.zip" "${source_zip}"
else
    download "https://github.com/drweb86/dotnet-ftps-server/archive/refs/tags/${version}.zip" "${source_zip}"
fi

if unzip -Z -1 "${source_zip}" | grep -Eq '(^/|(^|/)\.\.(/|$))'; then
    echo "Source archive contains unsafe paths." >&2
    exit 1
fi
unzip -q -o "${source_zip}" -d "${extract_dir}" </dev/null

shopt -s nullglob
source_trees=("${extract_dir}"/dotnet-ftps-server-*)
shopt -u nullglob
if [ "${#source_trees[@]}" -ne 1 ] || [ ! -d "${source_trees[0]}" ]; then
    echo "Expected exactly one dotnet-ftps-server-* directory in the source archive." >&2
    exit 1
fi
source_tree="${source_trees[0]}"

sudo mkdir -p /usr/local/src
sudo cp -a "${source_tree}" "${sourceCodeInstallationDirectory}"

echo
echo Building
echo
publish_dir="${workdir}/publish"
mkdir -p "${publish_dir}"
(
    cd "${source_tree}/sources"
    dotnet publish FtpsServer.Ubuntu.slnx "/p:Version=${version}" "/p:AssemblyVersion=${version}" -c Release --property:PublishDir="${publish_dir}" --use-current-runtime --self-contained
)
if [ ! -f "${publish_dir}/FtpsServerAvalonia.Desktop" ] || [ ! -f "${publish_dir}/ftps-server" ]; then
    echo "Publish did not produce the expected FTPS Server binaries." >&2
    exit 1
fi

sudo mkdir -p "${binariesInstallationDirectory}"
sudo cp -a "${publish_dir}/." "${binariesInstallationDirectory}/"
sudo chmod 755 "${binariesInstallationDirectory}/FtpsServerAvalonia.Desktop" "${binariesInstallationDirectory}/ftps-server"

echo
echo Prepare PNG icon for Gnome, ico files are not handled
echo
sudo cp "${source_tree}/sources/FtpsServerWindows/FtpsApp.png" "${binariesInstallationDirectory}/Icon.png"
sudo chmod 644 "${binariesInstallationDirectory}/Icon.png"

echo
echo Prepare shortcut
echo

echo
echo Prepare shortcut for Console
echo

temporaryShortcutConsole="${workdir}/FTPS-console.desktop"
cat > "${temporaryShortcutConsole}" << EOL
[Desktop Entry]
Version=${version}
Name=FTPS Console
GenericName=FTPS Server for file sharing
Categories=Network;System;Utility;
Comment=FTPS server for file sharing
Keywords=ftp;sftp;file;transfer;server
Type=Application
Terminal=true
Path=${binariesInstallationDirectory}
Exec=${binariesInstallationDirectory}/ftps-server
Icon=${binariesInstallationDirectory}/Icon.png
EOL
chmod 644 "${temporaryShortcutConsole}"
sudo install -m 644 "${temporaryShortcutConsole}" /usr/share/applications/FTPS-console.desktop
gio set "/usr/share/applications/FTPS-console.desktop" metadata::trusted true || true

echo
echo Prepare shortcut for UI
echo

temporaryShortcutUI="${workdir}/FTPS.desktop"
cat > "${temporaryShortcutUI}" << EOL
[Desktop Entry]
Version=${version}
Name=FTPS UI
GenericName=FTPS Server for file sharing
Categories=Network;System;Utility;
Comment=FTPS server for file sharing
Keywords=ftp;sftp;file;transfer;server
Type=Application
Terminal=false
StartupWMClass=FtpsServerAvalonia.Desktop
Path=${binariesInstallationDirectory}
Exec=${binariesInstallationDirectory}/FtpsServerAvalonia.Desktop
Icon=${binariesInstallationDirectory}/Icon.png
EOL
chmod 644 "${temporaryShortcutUI}"
sudo install -m 644 "${temporaryShortcutUI}" /usr/share/applications/FTPS.desktop
gio set "/usr/share/applications/FTPS.desktop" metadata::trusted true || true

echo
echo
echo Everything is completed 
echo
echo
echo Application was installed too:
echo
echo Binaries: ${binariesInstallationDirectory}
echo Sources: ${sourceCodeInstallationDirectory}
echo
echo Shortcuts for quick search is provisioned:
echo     search menu for FTPS UI or FTPS Console.
echo
echo UI tool: ${binariesInstallationDirectory}/FtpsServerAvalonia.Desktop
echo Console tool: ${binariesInstallationDirectory}/ftps-server
echo
echo
sleep 2m
