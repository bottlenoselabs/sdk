#!/usr/bin/env bash
set -euo pipefail
test_scope="${TEST_SCOPE:-all}"
cd "$(dirname "$0")"

export CI=true

export MSBUILDDISABLENODEREUSE=1

# shellcheck source=src/bash/host-rid.sh
source ../../../bash/host-rid.sh
for library in SDL/SDL3:build-sdl.sh SDL_ttf/SDL3_ttf:build-ttf.sh imgui/dcimgui:build-imgui.sh; do
    path="${library%%:*}"
    if ! compgen -G "../../../../lib/$HOST_RID/${path%%/*}/*${path##*/}.*" > /dev/null; then
        echo "No native ${path##*/} library for $HOST_RID in lib/$HOST_RID/${path%%/*}/. Build it with: ext/${library##*:} (CI downloads it from the Native library workflow)" >&2
        exit 1
    fi
done

export SDL_VIDEODRIVER=dummy

rm -rf ../../../../nupkg .packages artifacts
dotnet pack --disable-build-servers ../.. --nologo --configuration Release

projects=(Tool WebApi GameApp)
[[ "$test_scope" == all ]] && projects=(Tool WebApi WebApp GameApp)
for project in "${projects[@]}"; do
    dotnet build --disable-build-servers "$project" --nologo --configuration Debug -p:IsEnabledCodeCoverage=false

    dotnet publish --disable-build-servers "$project" --nologo --configuration Release
done

dotnet build --disable-build-servers Tests --nologo --configuration Debug -p:IsEnabledCodeCoverage=false
dotnet test --project Tests --configuration Release --minimum-expected-tests 1

dotnet test --project GameTests --configuration Debug --minimum-expected-tests 1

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

published_assets="$(find artifacts/publish/GameApp -type d -name Assets | head -n 1)"
for assets in "$(echo artifacts/bin/GameApp/debug*/Assets)" "$published_assets"; do
    for file in Text/hello.txt Text/cooked.txt; do
        [[ -f "$assets/$file" ]] || { echo "Missing $assets/$file" >&2; exit 1; }
    done
    for folder in Raw Cooked; do
        [[ ! -e "$assets/$folder" ]] || { echo "$assets/$folder should not be copied" >&2; exit 1; }
    done
done

published_licenses="$(find artifacts/publish/GameApp -type d -name Licenses | head -n 1)"
for file in bottlenoselabs.DnaEngine/LICENSE bottlenoselabs.DnaEngine/ImGui-LICENSE.txt bottlenoselabs.DnaEngine.Editor/LICENSE bottlenoselabs.SDL/LICENSE bottlenoselabs.SDL.Native/SDL-LICENSE.txt bottlenoselabs.SDL.Ttf/LICENSE bottlenoselabs.SDL.Ttf/FreeType.txt dotnet/LICENSE.TXT dotnet/THIRD-PARTY-NOTICES.TXT Font.txt; do
    [[ "$file" == *SDL-LICENSE.txt && ! -f ../../../../ext/SDL/LICENSE.txt ]] && continue
    [[ -f "$published_licenses/$file" ]] || { echo "Missing in the published game's licenses: $file" >&2; exit 1; }
done

debug_game="$(echo artifacts/bin/GameApp/debug*/GameApp)"
debug_output="$("$debug_game")"
grep -qE 'Assets: .*GameApp[/\\]Assets[/\\]Cooked, hot reload: True' <<< "$debug_output" ||
    { echo "The Debug game should load assets from GameApp/Assets/Cooked with hot reload:" >&2; echo "$debug_output" >&2; exit 1; }
grep -q "ImGui: True" <<< "$debug_output" || { echo "The Debug game should have the native ImGui library:" >&2; echo "$debug_output" >&2; exit 1; }
grep -q "Hello from a cooked asset." <<< "$debug_output" || { echo "The Debug game didn't read its cooked asset" >&2; exit 1; }
grep -q "Game command: Hello from a game command." <<< "$debug_output" || { echo "The Debug game should have its game command:" >&2; echo "$debug_output" >&2; exit 1; }
grep -q "Developer commands: True, hello: True" <<< "$debug_output" || { echo "The Debug game should have its developer command:" >&2; echo "$debug_output" >&2; exit 1; }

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

count_text() {
    LC_ALL=C tr -d '\0' < "$1" | LC_ALL=C grep -ac "$2" || true
}

check_game_package artifacts/publish/GameApp/release* GameApp assets
"$(published_executable artifacts/publish/Tool/release* Tool)"
release_output="$("$(published_executable artifacts/publish/GameApp/release* GameApp)")"
echo "$release_output"
grep -q "hot reload: False" <<< "$release_output" || { echo "The Release game should not reload assets" >&2; exit 1; }
grep -q "Hello from a cooked asset." <<< "$release_output" || { echo "The Release game didn't read its cooked asset" >&2; exit 1; }
grep -q "SDL_ttf: 3" <<< "$release_output" || { echo "The Release game didn't start SDL_ttf" >&2; exit 1; }
grep -q "Vertex attributes: 2" <<< "$release_output" || { echo "The Release game's vertex layout is wrong" >&2; exit 1; }
grep -q "Model vertex attributes: 7" <<< "$release_output" || { echo "The Release game's model vertex layout is wrong" >&2; exit 1; }
grep -q "Entities: speeds 3 12, burning: True, likes: True, child after the parent: False" <<< "$release_output" ||
    { echo "The Release game's entities, components or systems are wrong" >&2; exit 1; }
grep -q "ImGui: False" <<< "$release_output" || { echo "The Release game should not have ImGui" >&2; exit 1; }
grep -q "Game command: Hello from a game command." <<< "$release_output" || { echo "The Release game should have its game command" >&2; exit 1; }
grep -q "Developer commands: False, hello: False" <<< "$release_output" || { echo "The Release game should not have developer commands" >&2; exit 1; }
release_binary="$(published_binary artifacts/publish/GameApp/release* GameApp)"
[[ "$(count_text "$release_binary" "Hello from a game command")" != 0 ]] ||
    { echo "The Release game's binary should have the game command's text" >&2; exit 1; }
[[ "$(count_text "$release_binary" "Hello from a developer command")" == 0 ]] ||
    { echo "NativeAOT should leave the developer command's code out of the Release game" >&2; exit 1; }
grep -qE 'Log file: GameApp[/\\]Logs[/\\]GameApp_' <<< "$release_output" || { echo "The Release game didn't write its log file" >&2; exit 1; }

case "$(uname -s)" in
    MINGW*|MSYS*|CYGWIN*)
        crash_logs="$(cygpath "$APPDATA")/GameApp/Logs"
        BOTTLENOSELABS_DNAENGINE_HIDDEN=1 "$(published_executable artifacts/publish/GameApp/release* GameApp)" --crash > /dev/null 2>&1 || true
        crash_log=""
        for _ in $(seq 1 60); do
            crash_log="$(grep -l "The application crashed" "$crash_logs"/*.log 2> /dev/null | head -n 1 || true)"
            [[ -n "$crash_log" ]] && break
            sleep 1
        done
        if [[ -z "$crash_log" ]]; then
            echo "The Release game crashed in native code, and no log file in $crash_logs says so:" >&2
            cat "$crash_logs"/*.log >&2 || true
            exit 1
        fi
        crash_text="$(tr -d '\r' < "$crash_log")"
        rm -f "$crash_log"
        rmdir "$crash_logs" "$(dirname "$crash_logs")" 2> /dev/null || true
        grep -qF "An access violation (0xC0000005), executing address 0x0000000000000008." <<< "$crash_text" ||
            { echo "The Release game's log file should say how it crashed:" >&2; echo "$crash_text" >&2; exit 1; }
        grep -A 1 -xF '    0x0000000000000008' <<< "$crash_text" | tail -n 1 | grep -qiE '^    GameApp\.exe\+0x[0-9A-F]+$' ||
            { echo "The stack in the Release game's log file should start at the bad address, and then have what called it in GameApp.exe:" >&2; echo "$crash_text" >&2; exit 1; }
        ! grep -qi "kernelbase" <<< "$crash_text" ||
            { echo "The stack in the Release game's log file should start where it crashed:" >&2; echo "$crash_text" >&2; exit 1; }
        echo "Crash log: $(grep -c '+0x' <<< "$crash_text") stack lines with a module"
        ;;
esac
for folder in artifacts/publish/GameApp artifacts/bin/GameApp/release*; do
    [[ -z "$(find "$folder" -name "*dcimgui*")" ]] || { echo "$folder should not have the native ImGui library" >&2; exit 1; }
done

if [[ "$test_scope" != all ]]; then
    echo "TEST_SCOPE=$test_scope: skipping the web app and the templates, which don't depend on the operating system"
    exit 0
fi

dotnet publish --disable-build-servers GameApp --nologo --configuration Release -p:IsEnabledImGui=true --output artifacts/publish-imgui
imgui_output="$("$(published_executable artifacts/publish-imgui GameApp)")"
grep -q "ImGui: True" <<< "$imgui_output" || { echo "The Release game with IsEnabledImGui should have the native ImGui library:" >&2; echo "$imgui_output" >&2; exit 1; }
grep -q "Developer commands: True, hello: True" <<< "$imgui_output" || { echo "The Release game with IsEnabledImGui should have developer commands:" >&2; echo "$imgui_output" >&2; exit 1; }
imgui_binary="$(published_binary artifacts/publish-imgui GameApp)"
[[ "$(count_text "$imgui_binary" "Hello from a developer command")" != 0 ]] ||
    { echo "The Release game with IsEnabledImGui should have the developer command's code" >&2; exit 1; }

dotnet publish --disable-build-servers GameApp --nologo --configuration Debug --self-contained --runtime "$HOST_RID" --output artifacts/publish-self-contained
[[ -n "$(find artifacts/publish-self-contained -ipath "*/Licenses/dotnet/LICENSE.TXT")" ]] || { echo "The self-contained game should have .NET's license" >&2; exit 1; }

work="$(cd "$(mktemp -d)" && pwd -P)"
trap 'rm -rf "$work"' EXIT
feed="$(cd ../../../../nupkg && (pwd -W 2>/dev/null || pwd))"
packages="$(cd "$work" && (pwd -W 2>/dev/null || pwd))/packages"
dotnet new install ../../../../nupkg/bottlenoselabs.Templates.*.nupkg --debug:custom-hive "$work/hive"

for pair in bl-game:TestGame bl-webapp:TestWebApp bl-lib:TestLibrary; do
    template="${pair%%:*}"
    name="${pair##*:}"
    repo="$work/$name"
    dotnet new "$template" --name "$name" --output "$repo" --debug:custom-hive "$work/hive"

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
parameters_output="$(cd "$work/TestLibrary" && env -u CI dotnet build --disable-build-servers ./src/cs --nologo)"
grep -q "warning BLSTYLE0001: 'Add' has 3 parameters" <<< "$parameters_output" || { echo "The local build should have the warning BLSTYLE0001:" >&2; echo "$parameters_output" >&2; exit 1; }
parameters_output="$(cd "$work/TestLibrary" && dotnet build --disable-build-servers ./src/cs --nologo 2>&1 || true)"
grep -q "error BLSTYLE0001: 'Add' has 3 parameters" <<< "$parameters_output" || { echo "The build in CI should fail with BLSTYLE0001:" >&2; echo "$parameters_output" >&2; exit 1; }
(cd "$work/TestLibrary" && dotnet build --disable-build-servers ./src/cs --nologo -p:IsEnabledAnalyzers=false)
(cd "$work/TestLibrary" && dotnet format analyzers ./src/cs/TestLibrary.slnx --diagnostics BLSTYLE0001 --severity warn)
(cd "$work/TestLibrary" && dotnet build --disable-build-servers ./src/cs --nologo)

(cd "$work/TestWebApp" && dotnet publish --disable-build-servers ./src/cs/TestWebApp.Api --nologo --output "$work/TestWebApp.Api-publish")
check_no_developer_files "$work/TestWebApp.Api-publish"

mkdir -p "$work/TestGame/src/cs/TestGame/Assets/Raw/Text"
echo "Hello from a raw asset." > "$work/TestGame/src/cs/TestGame/Assets/Raw/Text/raw.txt"
(cd "$work/TestGame" && export DOTNET_CLI_HOME="$work/cli-home" && dotnet tool restore && dotnet assetyard cook)
[[ -f "$work/TestGame/src/cs/TestGame/Assets/Cooked/Text/raw.txt" ]] || { echo "The bl-game template's Assetyard didn't cook Assets/Raw" >&2; exit 1; }
(cd "$work/TestGame" && git init -q && git check-ignore -q src/cs/TestGame/Assets/Cooked/Text/raw.txt) ||
    { echo "The bl-game template's .gitignore doesn't ignore src/cs/TestGame/Assets/Cooked/" >&2; exit 1; }
(cd "$work/TestGame" && [[ "$(git check-attr binary -- src/cs/TestGame/Assets/Raw/Textures/player.png)" == *": set" ]]) ||
    { echo "The bl-game template's .gitattributes doesn't say that a .png is a binary file" >&2; exit 1; }
(cd "$work/TestGame" && [[ "$(git check-attr binary -- src/cs/TestGame.Tests/Recordings/play-test.dnainput)" == *": set" ]]) ||
    { echo "The bl-game template's .gitattributes doesn't say that a recording of input is a binary file" >&2; exit 1; }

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
