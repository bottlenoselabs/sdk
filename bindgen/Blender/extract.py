# Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
# Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

import json
import sys

import bpy


def describe(modifier, prop):
    result = {"name": prop.identifier, "label": prop.name, "type": prop.type, "subtype": prop.subtype}
    if prop.is_readonly:
        result["readonly"] = True
    if prop.type in {"POINTER", "COLLECTION"}:
        result["target"] = prop.fixed_type.identifier
        return result

    value = getattr(modifier, prop.identifier)
    if prop.type in {"BOOLEAN", "INT", "FLOAT"} and prop.is_array:
        result["dimensions"] = [size for size in prop.array_dimensions if size > 0]
        value = [list(row) if hasattr(row, "__len__") else row for row in value]
    if prop.type in {"INT", "FLOAT"}:
        result["min"], result["max"] = prop.hard_min, prop.hard_max
    if prop.type == "ENUM":
        result["items"] = [{"name": item.identifier, "label": item.name} for item in prop.enum_items]
        if prop.is_enum_flag:
            result["flags"] = True
            value = [item.identifier for item in prop.enum_items if item.identifier in value]
    if prop.subtype not in {"FILE_PATH", "DIR_PATH"}:
        result["default"] = value
    return result


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    owner = bpy.data.objects.new("Owner", bpy.data.meshes.new("Owner"))
    common = {prop.identifier for prop in bpy.types.Modifier.bl_rna.properties}
    modifiers = []
    for kind in bpy.types.Modifier.bl_rna.properties["type"].enum_items:
        modifier = owner.modifiers.new(kind.name, kind.identifier)
        if modifier is not None:
            settings = [describe(modifier, prop) for prop in modifier.bl_rna.properties if prop.identifier not in common]
            modifiers.append({"type": kind.identifier, "class": type(modifier).__name__, "label": kind.name, "settings": settings})

    version = f"{bpy.app.version[0]}.{bpy.app.version[1]}"
    with open(sys.argv[sys.argv.index("--") + 1], "w", encoding="utf-8", newline="\n") as file:
        json.dump({"blender": version, "modifiers": modifiers}, file, indent=1)
        file.write("\n")


main()
