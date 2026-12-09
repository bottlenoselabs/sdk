# Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
# Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

import json
import os
import sys
import traceback

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from model import build  # noqa: E402

ERROR_PREFIX = "ASSETYARD: "

SURFACE_TYPES = {"MESH", "CURVE", "SURFACE", "FONT", "META"}


def fail(message):
    for line in message.rstrip().splitlines():
        print(ERROR_PREFIX + line, file=sys.stderr)
    sys.stderr.flush()
    sys.exit(1)


def save_images_as_png(folder):
    for index, image in enumerate(bpy.data.images):
        if image.source != "FILE" or 0 in image.size or image.filepath_raw.lower().endswith(".png"):
            continue
        if image.packed_file is not None:
            image.unpack(method="REMOVE")
        image.filepath_raw = os.path.join(folder, f"image{index}.png")
        image.file_format = "PNG"
        image.save()


def export(glb_path, is_script):
    save_images_as_png(os.path.dirname(glb_path))
    has_shape_keys = any(mesh.shape_keys is not None for mesh in bpy.data.meshes)
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        export_apply=not has_shape_keys,
        use_renderable=True,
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
        fail(traceback.format_exc())


main()
