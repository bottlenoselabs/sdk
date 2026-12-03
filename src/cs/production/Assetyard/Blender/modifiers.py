# Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
# Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

"""Adds the modifiers that bottlenoselabs.Assetyard.Models3D.Blender describes as JSON (Modifier.cs) to objects in Blender."""

import bpy


def add_modifier(owner, description, objects):
    """Adds a modifier to the object owner. objects has the model's objects by name, for settings that refer to one."""
    kind = description["type"]
    version = bpy.app.version_string
    if kind not in bpy.types.Modifier.bl_rna.properties["type"].enum_items:
        raise ValueError(f"Blender {version} has no {kind} modifier")

    modifier = owner.modifiers.new(kind, kind)
    if modifier is None:
        raise ValueError(f"{owner.name} can't have a {kind} modifier")

    for name, value in description["settings"].items():
        prop = modifier.bl_rna.properties.get(name)
        if prop is None:
            raise ValueError(f"the {kind} modifier of Blender {version} has no setting {name}")
        if prop.type == "POINTER":
            value = objects[value["object"]]
        elif prop.type == "ENUM" and prop.is_enum_flag:
            value = set(value)
        try:
            setattr(modifier, name, value)
        except TypeError as error:
            raise ValueError(f"the {kind} modifier's {name}: {error}") from error

        # Blender ignores, without an error, the name of a vertex group or UV map that the object doesn't have, and an object of the
        # wrong kind
        if prop.type == "STRING" and getattr(modifier, name) != value:
            raise ValueError(f"the {kind} modifier's {name}: {owner.name} has no \"{value}\"")
        if prop.type == "POINTER" and getattr(modifier, name) != value:
            raise ValueError(f"the {kind} modifier's {name}: can't be {value.name}, which is a {value.type.lower()} object")
    return modifier
