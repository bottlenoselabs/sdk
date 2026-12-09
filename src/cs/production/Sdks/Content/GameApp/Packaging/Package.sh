#!/usr/bin/env bash
set -euo pipefail

os="$1"
publish_dir="$2"
executable="$3"
display_name="$4"
bundle_identifier="$5"
version="$6"
minimum_macos_version="$7"
icon="$8"
camera_usage="${9:-}"

cd "$publish_dir"

move_published_files() {
    local destination="$1"
    local top="$2"
    mkdir -p "$destination"
    find . -mindepth 1 -maxdepth 1 ! -name "$top" -exec mv {} "$destination/" \;
}

xml_escape() {
    local text="$1"
    text="${text//&/&amp;}"
    text="${text//</&lt;}"
    text="${text//>/&gt;}"
    printf '%s' "$text"
}

case "$os" in
    osx)
        app="$executable.app"
        rm -rf "$app"
        move_published_files "$app/Contents/MacOS" "$app"
        mkdir -p "$app/Contents/Resources"

        for entry in "$app/Contents/MacOS"/* "$app/Contents/MacOS"/.[!.]*; do
            [[ -e "$entry" ]] || continue
            if [[ -f "$entry" ]] && file -b "$entry" | grep -q "^Mach-O"; then
                continue
            fi
            entry_name="$(basename "$entry")"
            mv "$entry" "$app/Contents/Resources/$entry_name"
            ln -s "../Resources/$entry_name" "$app/Contents/MacOS/$entry_name"
        done

        iconset="$(mktemp -d)/$executable.iconset"
        mkdir -p "$iconset"
        for size in 16 32 128 256 512; do
            sips -z "$size" "$size" "$icon" --out "$iconset/icon_${size}x${size}.png" > /dev/null
            sips -z "$((size * 2))" "$((size * 2))" "$icon" --out "$iconset/icon_${size}x${size}@2x.png" > /dev/null
        done
        iconutil --convert icns --output "$app/Contents/Resources/$executable.icns" "$iconset"
        rm -rf "$(dirname "$iconset")"

        camera_entry=""
        if [[ -n "$camera_usage" ]]; then
            camera_entry="
  <key>NSCameraUsageDescription</key>
  <string>$(xml_escape "$camera_usage")</string>"
        fi

        cat > "$app/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key>
  <string>en</string>
  <key>CFBundleDisplayName</key>
  <string>$(xml_escape "$display_name")</string>
  <key>CFBundleExecutable</key>
  <string>$(xml_escape "$executable")</string>
  <key>CFBundleIconFile</key>
  <string>$(xml_escape "$executable").icns</string>
  <key>CFBundleIdentifier</key>
  <string>$(xml_escape "$bundle_identifier")</string>
  <key>CFBundleInfoDictionaryVersion</key>
  <string>6.0</string>
  <key>CFBundleName</key>
  <string>$(xml_escape "$display_name")</string>
  <key>CFBundlePackageType</key>
  <string>APPL</string>
  <key>CFBundleShortVersionString</key>
  <string>$(xml_escape "$version")</string>
  <key>CFBundleVersion</key>
  <string>$(xml_escape "$version")</string>
  <key>LSApplicationCategoryType</key>
  <string>public.app-category.games</string>
  <key>LSMinimumSystemVersion</key>
  <string>$(xml_escape "$minimum_macos_version")</string>$camera_entry
  <key>NSHighResolutionCapable</key>
  <true/>
</dict>
</plist>
EOF

        codesign --force --sign - "$app"
        ;;

    linux)
        appdir="$executable.AppDir"
        rm -rf "$appdir"
        move_published_files "$appdir/usr/bin" "$appdir"

        cat > "$appdir/AppRun" <<EOF
#!/bin/sh
here="\$(dirname "\$(readlink -f "\$0")")"
exec "\$here/usr/bin/$executable" "\$@"
EOF
        chmod +x "$appdir/AppRun"

        cat > "$appdir/$executable.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=$display_name
Exec=$executable
Icon=$executable
Categories=Game;
Terminal=false
EOF
        cp "$icon" "$appdir/$executable.png"
        ln -sf "$executable.png" "$appdir/.DirIcon"
        ;;

    *)
        echo "Package.sh: unknown operating system '$os'" >&2
        exit 1
        ;;
esac
