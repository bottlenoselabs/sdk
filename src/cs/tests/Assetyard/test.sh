#!/usr/bin/env bash
# Installs Assetyard from the packages in nupkg/ (packed with `dotnet pack src/cs`), the way a game repository does, then cooks
# Assets/Raw into Assets/Cooked and checks it: shaders, a font, an image with settings, and files copied as they are. Also checks that a
# broken shader fails with its file and line. Then the models in Models/, with their meshes compressed, if this computer has Blender;
# without it, only that their scripts run, and that cooking them fails with an error that says so.
#
# Usage: src/cs/tests/Assetyard/test.sh
#   Needs this computer's SDL_shadercross, msdf-atlas-gen, bc7enc and meshoptimizer in lib/<runtime identifier>/ when packing:
#   ext/build-shadercross.sh, ext/build-msdf.sh, ext/build-bc7enc.sh and ext/build-meshoptimizer.sh (CI downloads them).
set -euo pipefail
cd "$(dirname "$0")"
root="$(cd ../../../.. && pwd)"

package="$(find "$root/nupkg" -maxdepth 1 -name "bottlenoselabs.Assetyard.[0-9]*.nupkg" | head -n 1)"
[[ -n "$package" ]] || { echo "No bottlenoselabs.Assetyard package in nupkg/; run: dotnet pack src/cs" >&2; exit 1; }
version="$(basename "$package" .nupkg)"
version="${version#bottlenoselabs.Assetyard.}"

work="$(cd "$(mktemp -d)" && pwd -P)"
trap 'rm -rf "$work"' EXIT
cp -R Assets "$work/"
# A font, with settings that add a character, from the tests of SDL_ttf: KenVector Future by Kenney (www.kenney.nl), under CC0
mkdir "$work/Assets/Raw/Fonts"
cp ../SDL.Ttf.Tests/Assets/KenVectorFuture.ttf "$work/Assets/Raw/Fonts/"
printf '{ "characters": "€" }\n' > "$work/Assets/Raw/Fonts/KenVectorFuture.ttf.json"
# An image with settings: a normal map, cooked into a texture. The other images have none
printf '{ "kind": "normal" }\n' > "$work/Assets/Raw/Textures/CrateNormal.png.json"
models="$(pwd)/Models"
# NuGet's cache for this test: always the same folder, emptied first. The .NET CLI remembers, per user, the first path it saw
# for each local tool version, so a temporary folder would leave it pointing at a deleted one on the next run
packages="$(pwd -P)/.packages"
rm -rf "$packages"
# nuget.config needs native paths on Windows (Git Bash's `pwd -W`)
packages_native="$(cd "$(dirname "$packages")" && (pwd -W 2>/dev/null || pwd))/.packages"
feed_native="$(cd "$root/nupkg" && (pwd -W 2>/dev/null || pwd))"

# Install as a game repository would, from the local feed only, into a NuGet cache of its own
cat > "$work/nuget.config" << XML
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="local" value="$feed_native" /></packageSources>
  <config><add key="globalPackagesFolder" value="$packages_native" /></config>
</configuration>
XML
cd "$work"
dotnet new tool-manifest > /dev/null
dotnet tool install bottlenoselabs.Assetyard --version "$version"
echo "Installed: $(ls "$packages" | tr '\n' ' ')"

dotnet assetyard cook
cooked=Assets/Cooked
# One file for each shader, and the include itself isn't cooked
[[ "$(cd "$cooked/Shaders" && echo *)" == "Glow.shader Particles.shader Sprite.shader" ]] || { echo "Unexpected files:" >&2; ls "$cooked/Shaders" >&2; exit 1; }
# What's in them
for shader in Glow Particles Sprite; do
    dotnet assetyard extract "$cooked/Shaders/$shader.shader" extracted >> extract.log
done
for shader in Glow.vert Glow.frag Sprite.vert Sprite.frag Particles.comp; do
    for extension in spv msl dxil; do
        [[ -s "extracted/$shader.$extension" ]] || { echo "Missing or empty: $shader.$extension" >&2; exit 1; }
    done
done
[[ "$(ls extracted | wc -l | tr -d ' ')" == "15" ]] || { echo "Unexpected files:" >&2; ls extracted >&2; exit 1; }
# Each stage only has the resources it uses itself
for counts in "Sprite.vert: .* Samplers = 0, .* UniformBuffers = 2,.* uniform buffers of 64, 168 bytes" "Sprite.frag: .* Samplers = 1, .* UniformBuffers = 0,.* uniform buffers of 0 bytes" \
    "Glow.frag: .* UniformBuffers = 1,.* uniform buffers of 24 bytes" "Particles.comp: .* WritableStorageBuffers = 1, .* ThreadsX = 64, ThreadsY = 1,"; do
    grep -q "$counts" extract.log || { echo "Missing: $counts. The output:" >&2; cat extract.log >&2; exit 1; }
done
# The include's tint is in the Metal shader
grep -q "0.5" extracted/Sprite.frag.msl || { echo "Sprite.frag.msl doesn't use Colors.hlsli" >&2; exit 1; }
# The shader in C# is also a valid single-file app, so editors can show its errors, with the packed library
dotnet build Assets/Raw/Shaders/Glow.shader.cs --verbosity quiet --nologo --property:PublishAot=false
if dotnet assetyard extract Assets/Raw/Data/Level1.json extracted > extract.log 2>&1 || ! grep -q "It isn't a cooked shader" extract.log; then
    echo "Extracting a file that isn't a shader should fail:" >&2; cat extract.log >&2
    exit 1
fi
# One cooked font, and its settings aren't copied
[[ "$(cd "$cooked/Fonts" && echo *)" == "KenVectorFuture.font" ]] || { echo "Unexpected files:" >&2; ls "$cooked/Fonts" >&2; exit 1; }
[[ "$(head -c 4 "$cooked/Fonts/KenVectorFuture.font")" == "FONT" ]] || { echo "Not a cooked font: $cooked/Fonts/KenVectorFuture.font" >&2; exit 1; }
# A file with no cooker is copied as it is
cmp -s Assets/Raw/Data/Level1.json "$cooked/Data/Level1.json" || { echo "Data/Level1.json wasn't copied as it is" >&2; exit 1; }
# The image with settings is a texture, and is neither copied nor are its settings. Its header: "TXTR", the version, then the format
# (BC5 is 17), the width and height, and the number of levels, with all of its mipmaps, each 4 bytes. Images without settings are copied
texture="$cooked/Textures/CrateNormal.texture"
[[ "$(head -c 4 "$texture")" == "TXTR" && "$(od -An -tu4 -j 8 -N 16 "$texture" | tr -s ' ' | sed 's/^ //')" == "17 32 32 6" ]] ||
    { echo "Not a compressed normal map with mipmaps: $texture" >&2; exit 1; }
[[ ! -e "$cooked/Textures/CrateNormal.png" && ! -e "$cooked/Textures/CrateNormal.png.json" ]] ||
    { echo "The image with settings, or its settings, were copied:" >&2; ls "$cooked/Textures" >&2; exit 1; }
cmp -s Assets/Raw/Textures/Crate.png "$cooked/Textures/Crate.png" || { echo "Textures/Crate.png wasn't copied as it is" >&2; exit 1; }
# Without its settings, the image is copied again, in place of its texture
rm Assets/Raw/Textures/CrateNormal.png.json
dotnet assetyard cook > cook.log 2>&1 || { echo "Cooking failed:" >&2; cat cook.log >&2; exit 1; }
[[ ! -e "$texture" ]] && cmp -s Assets/Raw/Textures/CrateNormal.png "$cooked/Textures/CrateNormal.png" ||
    { echo "The image whose settings were deleted wasn't copied in place of its texture:" >&2; ls "$cooked/Textures" >&2; exit 1; }
if find Assets -name "*.assetyard-tmp" | grep -q .; then
    echo "Temporary files left in Assets/" >&2
    exit 1
fi

# A broken shader: exit code 1, an error with its path and line, and no cooked files for it
printf 'float4 FragmentMain() : SV_Target0\n{\n    return undefinedThing;\n}\n' > Assets/Raw/Shaders/Broken.hlsl
if dotnet assetyard cook > cook.log 2>&1; then
    echo "A broken shader cooked without an error" >&2
    exit 1
fi
# The path in Windows' form on Windows (Assets\Raw\...), so only the file name, line and column are checked
grep -q "Broken.hlsl:3:12: error: use of undeclared identifier 'undefinedThing'" cook.log ||
    { echo "Unexpected error output:" >&2; cat cook.log >&2; exit 1; }
[[ ! -e "$cooked/Shaders/Broken.shader" ]] || { echo "A broken shader was cooked" >&2; exit 1; }
# The same for one in C#, also for C# that a GPU can't run
printf 'using System.Numerics;\nusing bottlenoselabs.Assetyard.Shaders;\npublic sealed class Broken : Shader\n{\n    public Vector4 FragmentMain() => new("text".Length);\n}\n' > Assets/Raw/Shaders/BrokenToo.shader.cs
if dotnet assetyard cook > cook.log 2>&1 || ! grep -q "BrokenToo.shader.cs:5:[0-9]*: error: BLSHADER0022: a shader can't use" cook.log; then
    echo "Unexpected output for a broken shader in C#:" >&2; cat cook.log >&2
    exit 1
fi
# Editors show it too, with the analyzer in the packed library
{ printf '#:package bottlenoselabs.Assetyard.Shaders@*-*\n#:property OutputType=Library\n'; cat Assets/Raw/Shaders/BrokenToo.shader.cs; } > BrokenToo.shader.cs
if dotnet build BrokenToo.shader.cs --nologo --property:PublishAot=false > build.log 2>&1 || ! grep -q "error BLSHADER0022: a shader can't use" build.log; then
    echo "The packed analyzer didn't find what's wrong in a shader:" >&2; cat build.log >&2
    exit 1
fi
rm Assets/Raw/Shaders/BrokenToo.shader.cs
# A warning doesn't stop it, unless .editorconfig makes it an error
sed 's/public Vector4 FragmentMain/private Vector4 FragmentMain/' Assets/Raw/Shaders/Glow.shader.cs > Assets/Raw/Shaders/Private.shader.cs
dotnet assetyard cook > cook.log 2>&1 || true # Broken.hlsl
grep -q "Private.shader.cs:[0-9]*:[0-9]*: warning: BLSHADER0103" cook.log && [[ -s "$cooked/Shaders/Private.shader" ]] ||
    { echo "Unexpected output for a shader with a warning:" >&2; cat cook.log >&2; exit 1; }
printf 'root = true\n\n[*.cs]\ndotnet_diagnostic.BLSHADER0103.severity = error\n' > .editorconfig
dotnet assetyard cook > cook.log 2>&1 || true
grep -q "Private.shader.cs:[0-9]*:[0-9]*: error: BLSHADER0103" cook.log ||
    { echo "Unexpected output for a warning that's an error:" >&2; cat cook.log >&2; exit 1; }
rm .editorconfig Assets/Raw/Shaders/Private.shader.cs "$cooked/Shaders/Private.shader"

# The SDKs' code style rules are for shaders too, in editors and when cooking. Not for a project that only runs a shader, such as its tests
sed 's/public Vector4 FragmentMain/private static float Add(float a, float b, float c) => a + b + c;\n    public Vector4 FragmentMain/' Assets/Raw/Shaders/Glow.shader.cs > Assets/Raw/Shaders/Style.shader.cs
dotnet assetyard cook > cook.log 2>&1 || true # Broken.hlsl
grep -q "Style.shader.cs:[0-9]*:[0-9]*: warning: BLSTYLE0001" cook.log && [[ -s "$cooked/Shaders/Style.shader" ]] ||
    { echo "Unexpected output for a shader with another code style:" >&2; cat cook.log >&2; exit 1; }
dotnet build Assets/Raw/Shaders/Style.shader.cs --nologo --property:PublishAot=false > build.log 2>&1 && grep -q "warning BLSTYLE0001" build.log ||
    { echo "The packed library didn't check the code style of a shader:" >&2; cat build.log >&2; exit 1; }
mkdir Runner
cat > Runner/Runner.csproj << XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Include="bottlenoselabs.Assetyard.Shaders" Version="$version" /></ItemGroup>
</Project>
XML
echo 'public static class Runner { public static float Add(float a, float b, float c) => bottlenoselabs.Assetyard.Shaders.Shader.Max(a, b) + c; }' > Runner/Runner.cs
if ! dotnet build Runner --nologo > build.log 2>&1 || grep -q BLSTYLE build.log; then
    echo "A project that uses the packed library should build, with its own code style:" >&2; cat build.log >&2
    exit 1
fi
rm -r Runner Assets/Raw/Shaders/Style.shader.cs "$cooked/Shaders/Style.shader"

# A shader without a stage: the one in the comment doesn't count
printf '// FragmentMain() is missing\nfloat4 main() : SV_Target0\n{\n    return 1;\n}\n' > Assets/Raw/Shaders/NoStage.hlsl
if dotnet assetyard cook > cook.log 2>&1 || ! grep -q "NoStage.hlsl: it has no VertexMain, FragmentMain or ComputeMain function" cook.log; then
    echo "Unexpected output for a shader without a stage:" >&2; cat cook.log >&2
    exit 1
fi
rm Assets/Raw/Shaders/NoStage.hlsl

# A compute shader with an unused buffer or texture: before a used one, it would get the wrong ones on Metal. After it, it's fine
check_unused() {
    local name="$1" declarations="$2" first="$3" second="$4"
    local result='RWByteAddressBuffer Result : register(u0, space1);'
    for value in "$first" "$second"; do
        printf '%s\n%s\n[numthreads(1, 1, 1)]\nvoid ComputeMain()\n{\n    Result.Store(0, %s);\n}\n' "$declarations" "$result" "$value" > Assets/Raw/Shaders/Unused.hlsl
        if dotnet assetyard cook > cook.log 2>&1; then is_cooked=true; else is_cooked=false; fi
        if [ "$value" = "$first" ]; then
            grep -q "Unused.hlsl -> " cook.log && continue
        elif [ $is_cooked = false ] && grep -q "Unused.hlsl: error: ComputeMain doesn't use a $name that comes before one that it uses" cook.log; then
            continue
        fi
        echo "Unexpected output for a compute shader with an unused $name, which uses $value:" >&2; cat cook.log >&2
        exit 1
    done
}
check_unused "storage buffer" 'ByteAddressBuffer A : register(t0, space0); ByteAddressBuffer B : register(t1, space0);' 'A.Load(0)' 'B.Load(0)'
check_unused "uniform buffer" 'cbuffer A : register(b0, space2) { uint a; }; cbuffer B : register(b1, space2) { uint b; };' 'a' 'b'
check_unused "texture" 'Texture2D A : register(t0, space0); SamplerState As : register(s0, space0); Texture2D B : register(t1, space0); SamplerState Bs : register(s1, space0);' \
    'A.SampleLevel(As, 0, 0).x' 'B.SampleLevel(Bs, 0, 0).x'
rm Assets/Raw/Shaders/Unused.hlsl

# Watching for a program: lines of JSON, until its input is closed, which it is from the start here
dotnet assetyard watch --json < /dev/null > watch.log
for event in '"type":"cooked".*"asset":"Raw/Shaders/Sprite.hlsl"' '"type":"unchanged".*"asset":"Raw/Data/Level1.json"' \
    '"type":"failed".*"asset":"Raw/Shaders/Broken.hlsl".*undefinedThing' '"type":"ready"'; do
    grep -q "$event" watch.log || { echo "Missing event: $event. The output:" >&2; cat watch.log >&2; exit 1; }
done
if grep -qv '^{' watch.log; then echo "Not only JSON:" >&2; cat watch.log >&2; exit 1; fi

rm Assets/Raw/Shaders/Broken.hlsl

# Models need Blender: without it, they fail with an error that says so, and everything else still cooks
mkdir Assets/Raw/Models
cp "$models"/*.cs Assets/Raw/Models/
if ASSETYARD_BLENDER="$work/no-blender" dotnet assetyard cook > cook.log 2>&1; then
    echo "Models cooked without Blender" >&2
    exit 1
fi
grep -q "Blender not found at" cook.log && grep -q "; 6 failed" cook.log ||
    { echo "Unexpected output without Blender:" >&2; cat cook.log >&2; exit 1; }

# The scripts run with the packed library, and describe their models
for model in Box Crate House Jelly Tree Worm; do
    ASSETYARD_MODEL_OUTPUT="$model.json" dotnet run --file "Assets/Raw/Models/$model.model.cs" --property:PublishAot=false
    grep -q '"format":5' "$model.json" || { echo "$model.model.cs didn't describe a model" >&2; exit 1; }
done

blender="${ASSETYARD_BLENDER:-$(command -v blender || true)}"
if [[ -z "$blender" ]]; then
    echo "Assetyard $version works; SKIPPED cooking models: no blender in PATH or ASSETYARD_BLENDER"
    exit 0
fi

# A .blend file, saved twice so Blender leaves a Saved.blend1 backup next to it
cat > save.py << 'PYTHON'
import sys
import bpy
for _ in range(2):
    bpy.ops.wm.save_as_mainfile(filepath=sys.argv[-1])
PYTHON
"$blender" --background --factory-startup --python-exit-code 1 --python save.py -- "$work/Assets/Raw/Models/Saved.blend" > /dev/null
[[ -e Assets/Raw/Models/Saved.blend1 ]] || { echo "Blender left no backup, so the test doesn't check that it's ignored" >&2; exit 1; }

dotnet assetyard cook
for model in Box Crate House Jelly Tree Worm Saved; do
    [[ "$(head -c 4 "$cooked/Models/$model.glb")" == "glTF" ]] || { echo "Not a glTF file: $cooked/Models/$model.glb" >&2; exit 1; }
done
# Only the cooked models: no scripts, includes, .blend files or backups
[[ "$(ls "$cooked/Models" | wc -l | tr -d ' ')" == "7" ]] || { echo "Unexpected files:" >&2; ls "$cooked/Models" >&2; exit 1; }
# Their meshes are compressed, with the package's meshoptimizer, so a program that reads them needs the extension
for model in Box Crate House Jelly Tree Worm Saved; do
    grep -a -q '"extensionsRequired":\[[^]]*"KHR_meshopt_compression"' "$cooked/Models/$model.glb" ||
        { echo "$model.glb's meshes aren't compressed" >&2; exit 1; }
done
# The .glb's JSON is plain text: the character's skeleton and animation are in it, and the crate's cutter isn't
grep -a -q '"skins"' "$cooked/Models/Worm.glb" && grep -a -q '"Wiggle"' "$cooked/Models/Worm.glb" && grep -a -q '"Stretch"' "$cooked/Models/Worm.glb" ||
    { echo "Worm.glb should have a skin and the Wiggle and Stretch animations" >&2; exit 1; }
if grep -a -q '"Cutter"' "$cooked/Models/Crate.glb"; then echo "Crate.glb has the cutter, which is disabled in renders" >&2; exit 1; fi

# Each of the four images is in the .glb once, though two materials or several textures use it; with sharp pixels and the barrel's color.
# The window's glow is compressed, and its texture names it in the extension. The crate's images stay PNG: a material shows them sharp
grep -a -q '"image/png"' "$cooked/Models/Box.glb" && grep -a -q '"magFilter":9728' "$cooked/Models/Box.glb" &&
    grep -a -q '"baseColorFactor":\[0.5,0.25,0.25,1\]' "$cooked/Models/Box.glb" &&
    [[ "$(grep -a -o '"image/png"' "$cooked/Models/Box.glb" | wc -l | tr -d ' ')" == "3" ]] &&
    grep -a -q '"mimeType":"image/vnd.dnaengine.texture","name":"WindowGlow"' "$cooked/Models/Box.glb" &&
    grep -a -q '"extensions":{"DNAENGINE_texture":{"source":[0-9]*}}' "$cooked/Models/Box.glb" &&
    grep -a -q '"extensionsRequired":\[[^]]*"DNAENGINE_texture"' "$cooked/Models/Box.glb" &&
    grep -a -q '"occlusionTexture"' "$cooked/Models/Box.glb" && grep -a -q '"metallicRoughnessTexture"' "$cooked/Models/Box.glb" &&
    grep -a -q '"emissiveTexture"' "$cooked/Models/Box.glb" && grep -a -q '"emissiveFactor":\[1,0.5,0.25\]' "$cooked/Models/Box.glb" &&
    grep -a -q '"normalTexture":{"index":[0-9]*,"scale":0.5}' "$cooked/Models/Box.glb" ||
    { echo "Box.glb doesn't have the textures as its script describes it" >&2; exit 1; }

# The crate's colors are from 0.5 to 1 everywhere: what its cutter cut, which has no colors of its own, is white and not black
cat > colors.py << 'PYTHON'
import sys
import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=sys.argv[-1])
values = [value for mesh in bpy.data.meshes for item in mesh.color_attributes[0].data for value in item.color]
assert abs(min(values) - 0.5) < 0.01 and max(values) > 0.99, (min(values), max(values))
PYTHON
"$blender" --background --factory-startup --python-exit-code 1 --python colors.py -- "$work/$cooked/Models/Crate.glb" > colors.log 2>&1 ||
    { echo "Crate.glb doesn't have the colors that its script describes:" >&2; cat colors.log >&2; exit 1; }

# The jelly is see-through, and its grass has holes. The modifiers are applied to its shapes: they're smooth, and where the script puts them
grep -a -q '"alphaMode":"BLEND"' "$cooked/Models/Jelly.glb" && grep -a -q '"alphaCutoff":0.25,"alphaMode":"MASK"' "$cooked/Models/Jelly.glb" ||
    { echo "Jelly.glb should have a see-through material and one with holes" >&2; exit 1; }
cat > shapes.py << 'PYTHON'
import sys
import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=sys.argv[-1])
base, squash, lean = bpy.data.objects["Jelly"].data.shape_keys.key_blocks
assert (squash.name, lean.name, lean.value) == ("Squash", "Lean", 0.25), (squash.name, lean.name, lean.value)
assert len(base.data) > 50, len(base.data)
for a, b, c in zip(base.data, squash.data, lean.data):
    x, y, z = a.co
    assert (b.co - type(b.co)((x * 1.5, y * 1.5, (z + 0.5) * 0.5 - 0.5))).length < 0.001, (a.co, b.co)
    assert (c.co - type(c.co)((x + z + 0.5, y, z))).length < 0.001, (a.co, c.co)
assert len(bpy.data.objects["Plate"].data.polygons) > 60, "The plate has no bevel"
paths = {curve.data_path for action in bpy.data.actions for layer in action.layers for strip in layer.strips for bag in strip.channelbags for curve in bag.fcurves}
assert 'key_blocks["Squash"].value' in paths and "rotation_quaternion" in paths, paths
PYTHON
"$blender" --background --factory-startup --python-exit-code 1 --python shapes.py -- "$work/$cooked/Models/Jelly.glb" > shapes.log 2>&1 ||
    { echo "Jelly.glb doesn't have the shapes that its script describes:" >&2; cat shapes.log >&2; exit 1; }

# Broken scripts, one that doesn't compile, one that throws, and one with a modifier that Blender refuses: exit code 1, errors that
# say where, and the previous cooked file stays
cp "$cooked/Models/Crate.glb" crate-before.glb
printf 'using System;\n\nUndefinedThing();\n' > Assets/Raw/Models/Crate.model.cs
printf 'using System;\n\nthrow new InvalidOperationException("No house today");\n' > Assets/Raw/Models/House.model.cs
sed 's/new BevelModifier {/new BevelModifier { VertexGroup = "Typo",/' "$models/Crate.model.cs" > Assets/Raw/Models/Worm.model.cs
sed 's/Crate.png/Missing.png/' "$models/Box.model.cs" > Assets/Raw/Models/Box.model.cs
# A hole that only goes all the way through the squashed shape, so the shapes have different faces
cutter='new BooleanModifier { Operation = BooleanOperation.Difference, Object = model.AddMesh("Cutter", Mesh.CreateBox(new Vector3(0.4f, 0.4f, 1.8f))) }'
sed "s/new SubsurfModifier { Levels = 2 }/$cutter/" "$models/Jelly.model.cs" > Assets/Raw/Models/Jelly.model.cs
# Two models that cook to the same file
cp Assets/Raw/Models/Tree.model.cs Assets/Raw/Models/Saved.model.cs
if dotnet assetyard cook > cook.log 2>&1; then
    echo "A broken model script cooked without an error" >&2
    exit 1
fi
for error in "Crate.model.cs(3,1): error CS0103" "No house today" "House.model.cs:line 3" \
    "Crate: the BEVEL modifier's vertex_group: Crate has no \"Typo\"" "cooks to the same file" \
    "the material Planks: there's no texture at" "Jelly: its modifiers make other faces for the shape key"; do
    grep -qF "$error" cook.log || { echo "Missing error: $error. The output:" >&2; cat cook.log >&2; exit 1; }
done
cmp -s crate-before.glb "$cooked/Models/Crate.glb" || { echo "A broken script changed the cooked model" >&2; exit 1; }

echo "Assetyard $version works"
