#!/usr/bin/env bash
# Packs the SDKs and templates into the local folder feed (/nupkg), builds one consumer project per SDK against them,
# then creates a repository from each template and builds it. Directory.Build.targets checks the SDK's properties after each consumer build.
#
# TEST_SCOPE: `all` (the default) runs everything. `platform` only runs what depends on this computer's operating system: the
# tool, web API and game consumers (NativeAOT, platform packaging, native libraries). It skips the WebAssembly web app and the
# templates, whose output is the same on every operating system; CI runs those on Linux only.
set -euo pipefail
test_scope="${TEST_SCOPE:-all}"
cd "$(dirname "$0")"

# As in CI, also on this computer: warnings are errors
export CI=true

# Reused MSBuild nodes cache SDK files in memory, so a re-packed SDK could be ignored
export MSBUILDDISABLENODEREUSE=1

# Games use SDL, SDL_ttf for text, and ImGui in Debug, so the packed bottlenoselabs.SDL.Native, bottlenoselabs.SDL.Ttf and
# bottlenoselabs.DnaEngine need this computer's native libraries in lib/<runtime identifier>/<library>/
# shellcheck source=src/bash/host-rid.sh
source ../../../bash/host-rid.sh
for library in SDL/SDL3:build-sdl.sh SDL_ttf/SDL3_ttf:build-ttf.sh imgui/dcimgui:build-imgui.sh; do
    path="${library%%:*}"
    if ! compgen -G "../../../../lib/$HOST_RID/${path%%/*}/*${path##*/}.*" > /dev/null; then
        echo "No native ${path##*/} library for $HOST_RID in lib/$HOST_RID/${path%%/*}/. Build it with: ext/${library##*:} (CI downloads it from the Native library workflow)" >&2
        exit 1
    fi
done

# The games run SDL without a display: a window and a renderer that draw to memory
export SDL_VIDEODRIVER=dummy

rm -rf ../../../../nupkg .packages artifacts
dotnet pack --disable-build-servers ../.. --nologo --configuration Release

projects=(Tool WebApi GameApp)
[[ "$test_scope" == all ]] && projects=(Tool WebApi WebApp GameApp)
for project in "${projects[@]}"; do
    # Debug, with code coverage turned off to check the opt-out
    dotnet build --disable-build-servers "$project" --nologo --configuration Debug -p:IsEnabledCodeCoverage=false

    # Release: publish with NativeAOT
    dotnet publish --disable-build-servers "$project" --nologo --configuration Release
done

# The library, and the tests that use it: they're not published, but the tests run
dotnet build --disable-build-servers Tests --nologo --configuration Debug -p:IsEnabledCodeCoverage=false
dotnet test --project Tests --configuration Release --minimum-expected-tests 1

# Tests that play the game, with the engine's package
dotnet test --project GameTests --configuration Debug --minimum-expected-tests 1

# The published web app is static files for the browser: index.html with its placeholders filled in, and the trimmed app as WebAssembly
if [[ "$test_scope" == all ]]; then
    webapp="$(echo artifacts/publish/WebApp/release*/wwwroot)"
    for file in "$webapp/index.html" "$webapp/_content/MudBlazor/MudBlazor.min.css"; do
        [[ -f "$file" ]] || { echo "Missing in the published web app: $file" >&2; exit 1; }
    done
    compgen -G "$webapp/_framework/dotnet.native*.wasm" > /dev/null || { echo "No WebAssembly runtime in $webapp/_framework" >&2; exit 1; }
    if grep -q "#\[\.{fingerprint}\]" "$webapp/index.html"; then
        echo "The published web app's index.html still has the #[.{fingerprint}] placeholder" >&2
        exit 1
    fi
    echo "Published web app: $webapp"
fi

# The game's assets, in Debug and in the publish folder: Assets/Cooked's contents in Assets/ itself, other files as they are,
# and never Assets/Raw
# In the publish folder, Assets is inside the macOS .app or the Linux AppDir
published_assets="$(find artifacts/publish/GameApp -type d -name Assets | head -n 1)"
for assets in "$(echo artifacts/bin/GameApp/debug*/Assets)" "$published_assets"; do
    for file in Text/hello.txt Text/cooked.txt; do
        [[ -f "$assets/$file" ]] || { echo "Missing $assets/$file" >&2; exit 1; }
    done
    for folder in Raw Cooked; do
        [[ ! -e "$assets/$folder" ]] || { echo "$assets/$folder should not be copied" >&2; exit 1; }
    done
done

# The license texts of what's in the published game: its packages, .NET, and the project's own Licenses folder
published_licenses="$(find artifacts/publish/GameApp -type d -name Licenses | head -n 1)"
for file in bottlenoselabs.DnaEngine/LICENSE bottlenoselabs.DnaEngine/ImGui-LICENSE.txt bottlenoselabs.DnaEngine.Editor/LICENSE bottlenoselabs.SDL/LICENSE bottlenoselabs.SDL.Native/SDL-LICENSE.txt bottlenoselabs.SDL.Ttf/LICENSE bottlenoselabs.SDL.Ttf/FreeType.txt dotnet/LICENSE.TXT dotnet/THIRD-PARTY-NOTICES.TXT Font.txt; do
    # SDL's is only there when its source is, which releases check
    [[ "$file" == *SDL-LICENSE.txt && ! -f ../../../../ext/SDL/LICENSE.txt ]] && continue
    [[ -f "$published_licenses/$file" ]] || { echo "Missing in the published game's licenses: $file" >&2; exit 1; }
done

# Debug loads assets from the project's Assets/Cooked, with hot reload
debug_game="$(echo artifacts/bin/GameApp/debug*/GameApp)"
debug_output="$("$debug_game")"
# The path in Windows' form on Windows (D:\a\...), so only its end is checked
grep -qE 'Assets: .*GameApp[/\\]Assets[/\\]Cooked, hot reload: True' <<< "$debug_output" ||
    { echo "The Debug game should load assets from GameApp/Assets/Cooked with hot reload:" >&2; echo "$debug_output" >&2; exit 1; }
grep -q "ImGui: True" <<< "$debug_output" || { echo "The Debug game should have the native ImGui library:" >&2; echo "$debug_output" >&2; exit 1; }
grep -q "Hello from a cooked asset." <<< "$debug_output" || { echo "The Debug game didn't read its cooked asset" >&2; exit 1; }
grep -q "Game command: Hello from a game command." <<< "$debug_output" || { echo "The Debug game should have its game command:" >&2; echo "$debug_output" >&2; exit 1; }
grep -q "Developer commands: True, hello: True" <<< "$debug_output" || { echo "The Debug game should have its developer command:" >&2; echo "$debug_output" >&2; exit 1; }

# Checks that a publish folder has no debug symbols or documentation files
check_no_developer_files() {
    local folder="$1"
    local leftovers
    leftovers="$(find "$folder" \( -name "*.pdb" -o -name "*.dbg" -o -name "*.dSYM" -o -name "*.xml" \) -print)"
    if [[ -n "$leftovers" ]]; then
        echo "The publish folder $folder should not contain:" >&2
        echo "$leftovers" >&2
        exit 1
    fi
}
check_no_developer_files artifacts/publish/GameApp
check_no_developer_files artifacts/publish/WebApi
check_no_developer_files artifacts/publish/Tool

# Finds the executable a publish folder starts the game with: the .app bundle on macOS, the AppDir launcher on Linux,
# or the executable itself (Windows, and the tool). Only looks at the top level, since symbol folders such as
# Game.dSYM hold a file with the same name.
published_executable() {
    local folder="$1"
    local name="$2"
    local candidate
    for candidate in "$folder/$name.app/Contents/MacOS/$name" "$folder/$name.AppDir/AppRun" "$folder/$name" "$folder/$name.exe"; do
        if [[ -f "$candidate" ]]; then
            echo "$candidate"
            return 0
        fi
    done
    echo "No published executable found in $folder" >&2
    return 1
}

# Checks the platform app format that bottlenoselabs.Sdk.GameApp made from a publish folder. Pass `assets` as the third
# argument when the game has an Assets folder.
check_game_package() {
    local folder="$1"
    local name="$2"
    local assets="${3:-}"
    case "$(uname -s)" in
        Darwin)
            local app="$folder/$name.app"
            local files=("$app/Contents/Info.plist" "$app/Contents/Resources/$name.icns")
            [[ -n "$assets" ]] && files+=("$app/Contents/MacOS/Assets" "$app/Contents/Resources/Assets")
            for file in "${files[@]}"; do
                [[ -e "$file" ]] || { echo "Missing in the .app bundle: $file" >&2; return 1; }
            done
            plutil -lint "$app/Contents/Info.plist"
            codesign --verify --strict "$app"
            ;;
        Linux)
            local appdir="$folder/$name.AppDir"
            local files=("$appdir/AppRun" "$appdir/$name.desktop" "$appdir/$name.png" "$appdir/usr/bin/$name")
            [[ -n "$assets" ]] && files+=("$appdir/usr/bin/Assets")
            for file in "${files[@]}"; do
                [[ -e "$file" ]] || { echo "Missing in the AppDir: $file" >&2; return 1; }
            done
            [[ -x "$appdir/AppRun" ]] || { echo "AppRun is not executable" >&2; return 1; }
            ;;
    esac
}

# Finds the binary that NativeAOT compiled in a publish folder: in the .app bundle on macOS, in the AppDir on Linux, or the executable
published_binary() {
    local folder="$1"
    local name="$2"
    local candidate
    for candidate in "$folder/$name.app/Contents/MacOS/$name" "$folder/$name.AppDir/usr/bin/$name" "$folder/$name" "$folder/$name.exe"; do
        if [[ -f "$candidate" ]]; then
            echo "$candidate"
            return 0
        fi
    done
    echo "No published binary found in $folder" >&2
    return 1
}

# How many times a binary has an ASCII text in UTF-16, as NativeAOT keeps strings: without the zeros, it's the text itself. grep -c, which
# reads to the end, so that tr isn't stopped early. Both in the C locale: in a UTF-8 one, macOS's grep finds nothing among bytes that
# aren't characters
count_text() {
    LC_ALL=C tr -d '\0' < "$1" | LC_ALL=C grep -ac "$2" || true
}

# Run the native executables; a non-zero exit code fails the script. The web API is not run, since it would not exit.
check_game_package artifacts/publish/GameApp/release* GameApp assets
"$(published_executable artifacts/publish/Tool/release* Tool)"
release_output="$("$(published_executable artifacts/publish/GameApp/release* GameApp)")"
echo "$release_output"
# Release loads assets from next to the executable, without hot reload
grep -q "hot reload: False" <<< "$release_output" || { echo "The Release game should not reload assets" >&2; exit 1; }
grep -q "Hello from a cooked asset." <<< "$release_output" || { echo "The Release game didn't read its cooked asset" >&2; exit 1; }
grep -q "SDL_ttf: 3" <<< "$release_output" || { echo "The Release game didn't start SDL_ttf" >&2; exit 1; }
# The package's source generator made the vertex layout, and NativeAOT kept it
grep -q "Vertex attributes: 2" <<< "$release_output" || { echo "The Release game's vertex layout is wrong" >&2; exit 1; }
# The engine's package works with NativeAOT, and leaves the native ImGui library, which is for development tools, out of Release
grep -q "Model vertex attributes: 7" <<< "$release_output" || { echo "The Release game's model vertex layout is wrong" >&2; exit 1; }
grep -q "ImGui: False" <<< "$release_output" || { echo "The Release game should not have ImGui" >&2; exit 1; }
# A game command is in every build. A developer command isn't in Release, which leaves out its code too: its text isn't in the binary,
# while the game command's is
grep -q "Game command: Hello from a game command." <<< "$release_output" || { echo "The Release game should have its game command" >&2; exit 1; }
grep -q "Developer commands: False, hello: False" <<< "$release_output" || { echo "The Release game should not have developer commands" >&2; exit 1; }
release_binary="$(published_binary artifacts/publish/GameApp/release* GameApp)"
[[ "$(count_text "$release_binary" "Hello from a game command")" != 0 ]] ||
    { echo "The Release game's binary should have the game command's text" >&2; exit 1; }
[[ "$(count_text "$release_binary" "Hello from a developer command")" == 0 ]] ||
    { echo "NativeAOT should leave the developer command's code out of the Release game" >&2; exit 1; }
# The engine's log file, which the game checks and deletes
grep -qE 'Log file: GameApp[/\\]Logs[/\\]GameApp_' <<< "$release_output" || { echo "The Release game didn't write its log file" >&2; exit 1; }
for folder in artifacts/publish/GameApp artifacts/bin/GameApp/release*; do
    [[ -z "$(find "$folder" -name "*dcimgui*")" ]] || { echo "$folder should not have the native ImGui library" >&2; exit 1; }
done

if [[ "$test_scope" != all ]]; then
    echo "TEST_SCOPE=$test_scope: skipping the web app and the templates, which don't depend on the operating system"
    exit 0
fi

# A Release game that asks for ImGui has it
dotnet publish --disable-build-servers GameApp --nologo --configuration Release -p:IsEnabledImGui=true --output artifacts/publish-imgui
imgui_output="$("$(published_executable artifacts/publish-imgui GameApp)")"
grep -q "ImGui: True" <<< "$imgui_output" || { echo "The Release game with IsEnabledImGui should have the native ImGui library:" >&2; echo "$imgui_output" >&2; exit 1; }
# And developer commands, as for a play test
grep -q "Developer commands: True, hello: True" <<< "$imgui_output" || { echo "The Release game with IsEnabledImGui should have developer commands:" >&2; echo "$imgui_output" >&2; exit 1; }
imgui_binary="$(published_binary artifacts/publish-imgui GameApp)"
[[ "$(count_text "$imgui_binary" "Hello from a developer command")" != 0 ]] ||
    { echo "The Release game with IsEnabledImGui should have the developer command's code" >&2; exit 1; }

# A game with .NET next to it, instead of compiled into it, has .NET's licenses too
dotnet publish --disable-build-servers GameApp --nologo --configuration Debug --self-contained --runtime "$HOST_RID" --output artifacts/publish-self-contained
[[ -n "$(find artifacts/publish-self-contained -ipath "*/Licenses/dotnet/LICENSE.TXT")" ]] || { echo "The self-contained game should have .NET's license" >&2; exit 1; }

# Templates: create a repository from each one, outside this repository like a real new repository, and build it against the packed SDKs
# The real path: on macOS the temporary folder is under /var, a link to /private/var, and a project reached by both paths confuses the web SDKs
work="$(cd "$(mktemp -d)" && pwd -P)"
trap 'rm -rf "$work"' EXIT
# The generated nuget.config needs a native path on Windows (Git Bash `pwd -W`)
feed="$(cd ../../../../nupkg && (pwd -W 2>/dev/null || pwd))"
packages="$(cd "$work" && (pwd -W 2>/dev/null || pwd))/packages"
dotnet new install ../../../../nupkg/bottlenoselabs.Templates.*.nupkg --debug:custom-hive "$work/hive"

for pair in bl-game:TestGame bl-webapp:TestWebApp bl-lib:TestLibrary; do
    template="${pair%%:*}"
    name="${pair##*:}"
    repo="$work/$name"
    dotnet new "$template" --name "$name" --output "$repo" --debug:custom-hive "$work/hive"

    # Not part of the template: restore the SDKs from the local feed instead of nuget.org
    cat > "$repo/nuget.config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local">
      <package pattern="bottlenoselabs.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
  <config>
    <add key="globalPackagesFolder" value="$packages" />
  </config>
</configuration>
EOF

    # The new repository must not claim to be Bottlenose Labs' work. It may only name the SDK, engine and SDL packages and this repository
    leaks="$(grep -rniE "bottlenose" "$repo" --exclude=nuget.config \
        | grep -viE "bottlenoselabs\.Sdk|bottlenoselabs\.DnaEngine|bottlenoselabs\.SDL|bottlenoselabs\.Assetyard|bottlenoselabs/sdk" || true)"
    if [[ -n "$leaks" ]]; then
        echo "The $template template generates Bottlenose Labs identity:" >&2
        echo "$leaks" >&2
        exit 1
    fi

    (cd "$repo" && dotnet build --disable-build-servers ./src/cs --nologo --configuration Debug)
    (cd "$repo" && dotnet build --disable-build-servers ./src/cs --nologo --configuration Release)
done

# The packed SDK brings its own analyzers, and `dotnet format` finds their fixes
cat > "$work/TestLibrary/src/cs/TestLibrary/Parameters.cs" <<'EOF'
namespace TestLibrary;

internal static class Parameters
{
    public static int Add(int a, int b, int c)
    {
        return a + b + c;
    }
}
EOF
# A warning while someone writes code, and an error in CI, also when nothing changed since the local build
parameters_output="$(cd "$work/TestLibrary" && env -u CI dotnet build --disable-build-servers ./src/cs --nologo)"
grep -q "warning BLSTYLE0001: 'Add' has 3 parameters" <<< "$parameters_output" || { echo "The local build should have the warning BLSTYLE0001:" >&2; echo "$parameters_output" >&2; exit 1; }
parameters_output="$(cd "$work/TestLibrary" && dotnet build --disable-build-servers ./src/cs --nologo 2>&1 || true)"
grep -q "error BLSTYLE0001: 'Add' has 3 parameters" <<< "$parameters_output" || { echo "The build in CI should fail with BLSTYLE0001:" >&2; echo "$parameters_output" >&2; exit 1; }
(cd "$work/TestLibrary" && dotnet build --disable-build-servers ./src/cs --nologo -p:IsEnabledAnalyzers=false)
(cd "$work/TestLibrary" && dotnet format analyzers ./src/cs/TestLibrary.slnx --diagnostics BLSTYLE0001 --severity warn)
(cd "$work/TestLibrary" && dotnet build --disable-build-servers ./src/cs --nologo)

# The web app template's back end publishes without developer files, including those of the shared project it references
(cd "$work/TestWebApp" && dotnet publish --disable-build-servers ./src/cs/TestWebApp.Api --nologo --output "$work/TestWebApp.Api-publish")
check_no_developer_files "$work/TestWebApp.Api-publish"

# The game template's Assetyard, pinned in .config/dotnet-tools.json, restores from the local feed and cooks a raw asset, which ends
# up in the published game. DOTNET_CLI_HOME: the .NET CLI remembers, per user, the first path it saw for each local tool version,
# and earlier runs of this script used other temporary folders
mkdir -p "$work/TestGame/src/cs/TestGame/Assets/Raw/Text"
echo "Hello from a raw asset." > "$work/TestGame/src/cs/TestGame/Assets/Raw/Text/raw.txt"
(cd "$work/TestGame" && export DOTNET_CLI_HOME="$work/cli-home" && dotnet tool restore && dotnet assetyard cook)
[[ -f "$work/TestGame/src/cs/TestGame/Assets/Cooked/Text/raw.txt" ]] || { echo "The bl-game template's Assetyard didn't cook Assets/Raw" >&2; exit 1; }
# The template's .gitignore keeps cooked assets out of Git, in the project's folder too, not only at the repository's root
(cd "$work/TestGame" && git init -q && git check-ignore -q src/cs/TestGame/Assets/Cooked/Text/raw.txt) ||
    { echo "The bl-game template's .gitignore doesn't ignore src/cs/TestGame/Assets/Cooked/" >&2; exit 1; }
# Its .gitattributes says which assets are binary files
(cd "$work/TestGame" && [[ "$(git check-attr binary -- src/cs/TestGame/Assets/Raw/Textures/player.png)" == *": set" ]]) ||
    { echo "The bl-game template's .gitattributes doesn't say that a .png is a binary file" >&2; exit 1; }
(cd "$work/TestGame" && [[ "$(git check-attr binary -- src/cs/TestGame.Tests/Recordings/play-test.dnainput)" == *": set" ]]) ||
    { echo "The bl-game template's .gitattributes doesn't say that a recording of input is a binary file" >&2; exit 1; }

# The game template publishes and runs. Its game runs until its window is closed, so check that it's still running after a few
# seconds (it opened its window and is drawing frames), then stop it
(cd "$work/TestGame" && dotnet publish --disable-build-servers ./src/cs/TestGame --nologo --output "$work/TestGame-publish")
check_game_package "$work/TestGame-publish" TestGame assets
[[ -n "$(find "$work/TestGame-publish" -path "*/Assets/Text/raw.txt")" ]] || { echo "The bl-game template's cooked asset isn't in the published game" >&2; exit 1; }
"$(published_executable "$work/TestGame-publish" TestGame)" &
game_pid=$!
sleep 5
if ! kill -0 "$game_pid" 2> /dev/null; then
    status=0
    wait "$game_pid" || status=$?
    echo "The bl-game template's game exited after less than 5 seconds, with exit code $status" >&2
    exit 1
fi
kill "$game_pid"
wait "$game_pid" 2> /dev/null || true
echo "The bl-game template's game ran for 5 seconds."
