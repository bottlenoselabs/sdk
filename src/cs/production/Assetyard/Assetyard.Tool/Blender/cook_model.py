# Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
# Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

"""Runs inside Blender, started by Assetyard (ModelCooker.cs): opens a .blend file, or makes the model that a .model.cs script
described as JSON, and exports the scene to a .glb file.

Arguments, after "--": the .blend or .json file, the .glb file to write, and the folder that a script's textures are relative to.
"""

import json
import os
import sys
import traceback

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from model import build  # noqa: E402

# Assetyard shows only the lines with this prefix: Blender's own output is long
ERROR_PREFIX = "ASSETYARD: "

SURFACE_TYPES = {"MESH", "CURVE", "SURFACE", "FONT", "META"}


def fail(message):
    for line in message.rstrip().splitlines():
        print(ERROR_PREFIX + line, file=sys.stderr)
    sys.stderr.flush()
    sys.exit(1)


def save_images_as_png(folder):
    """Saves the images that the exporter would keep as JPEG or WebP as PNG files instead, next to the .glb file: Assetyard reads PNG
    images, to compress them (ModelTextures.cs). The exporter only keeps a JPEG or WebP image whose file name says so; it writes others
    as PNG anyway."""
    for index, image in enumerate(bpy.data.images):
        # Not images that are made or drawn, such as Blender's render result. Asking for the size loads the image
        if image.source != "FILE" or 0 in image.size or image.filepath_raw.lower().endswith(".png"):
            continue
        # Packed into the .blend file: its pixels are loaded, and it's saved to the new file instead
        if image.packed_file is not None:
            image.unpack(method="REMOVE")
        image.filepath_raw = os.path.join(folder, f"image{index}.png")
        image.file_format = "PNG"
        image.save()


def export(glb_path, is_script):
    save_images_as_png(os.path.dirname(glb_path))
    # Applying modifiers drops shape keys, so a file that has shape keys keeps them instead. A script's are applied already then (model.py)
    has_shape_keys = any(mesh.shape_keys is not None for mesh in bpy.data.meshes)
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        export_apply=not has_shape_keys,
        # Leaves out objects disabled in renders, such as the cutters of boolean modifiers and reference images
        use_renderable=True,
        # A script's vertex colors always count; in a .blend file, when the material uses them
        export_vertex_color="ACTIVE" if is_script else "MATERIAL",
        export_cameras=False,
        export_lights=False,
    )


def main():
    source_path, glb_path, folder = sys.argv[sys.argv.index("--") + 1:]
    is_script = not source_path.lower().endswith(".blend")
    try:
        if not is_script:
            bpy.ops.wm.open_mainfile(filepath=source_path, load_ui=False, use_scripts=False)
        else:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            with open(source_path, encoding="utf-8") as file:
                build(json.load(file), folder)

        if not any(not item.hide_render and item.type in SURFACE_TYPES for item in bpy.context.scene.objects):
            fail("nothing to export: the model has no object with a surface that's exported (in Blender: enabled in renders)")

        export(glb_path, is_script)
    except (ValueError, RuntimeError) as error:
        fail(str(error))
    except Exception:
        # A mistake in Assetyard, not in the model
        fail(traceback.format_exc())


main()
