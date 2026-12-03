#!/usr/bin/env bash
# 雲端環境安裝：.NET SDK 10 + Godot 4.7.2 mono（Linux）。
# 用法：bash tools/cloud/setup.sh            只裝 .NET 與 Godot
#       WITH_TEMPLATES=1 bash tools/cloud/setup.sh   另裝匯出模板（約 1.1 GB，要匯出 Windows 包才需要）
set -euo pipefail

GODOT_VER=4.7.2
GODOT_ZIP=Godot_v${GODOT_VER}-stable_mono_linux_x86_64.zip
GODOT_ZIP_SHA256=129f82db7bafd54ae14bb5bb284041c73860e8c7a009a3a026ca5e946cbff247
TPZ=Godot_v${GODOT_VER}-stable_mono_export_templates.tpz
TPZ_SHA256=92f8681e349ef1f90891b792da95e3b2b0bd1ed610b78018c58feb2d87e15a9d
BASE=https://github.com/godotengine/godot/releases/download/${GODOT_VER}-stable

if ! command -v dotnet >/dev/null 2>&1 || ! dotnet --list-sdks | grep -q '^10\.'; then
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "$HOME/.dotnet"
fi
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_ROOT="$HOME/.dotnet"

mkdir -p "$HOME/godot"
if [ ! -x "$HOME/godot/godot" ]; then
  curl -fsSL "$BASE/$GODOT_ZIP" -o "/tmp/$GODOT_ZIP"
  echo "$GODOT_ZIP_SHA256  /tmp/$GODOT_ZIP" | sha256sum -c -
  unzip -q -o "/tmp/$GODOT_ZIP" -d "$HOME/godot"
  dir="$HOME/godot/Godot_v${GODOT_VER}-stable_mono_linux_x86_64"
  chmod +x "$dir/Godot_v${GODOT_VER}-stable_mono_linux.x86_64"
  ln -sf "$dir/Godot_v${GODOT_VER}-stable_mono_linux.x86_64" "$HOME/godot/godot"
fi

if [ "${WITH_TEMPLATES:-0}" = "1" ]; then
  tdir="$HOME/.local/share/godot/export_templates/${GODOT_VER}.stable.mono"
  if [ ! -d "$tdir" ]; then
    curl -fsSL "$BASE/$TPZ" -o "/tmp/$TPZ"
    echo "$TPZ_SHA256  /tmp/$TPZ" | sha256sum -c -
    mkdir -p "$tdir"
    unzip -q -o "/tmp/$TPZ" -d /tmp/godot_tpl
    mv /tmp/godot_tpl/templates/* "$tdir/"
    rm -rf /tmp/godot_tpl "/tmp/$TPZ"
  fi
fi

grep -q 'HOME/godot' "$HOME/.bashrc" 2>/dev/null || \
  echo 'export PATH="$HOME/.dotnet:$HOME/godot:$PATH"; export DOTNET_ROOT="$HOME/.dotnet"' >> "$HOME/.bashrc"

dotnet --list-sdks
"$HOME/godot/godot" --version
echo "環境安裝完成"
