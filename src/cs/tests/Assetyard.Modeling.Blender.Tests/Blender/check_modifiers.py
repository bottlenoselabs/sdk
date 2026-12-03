# Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
# Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

"""Runs inside Blender, started by BlenderTests.cs: adds each modifier in a JSON file to a mesh, and checks that Blender has the
values the file has. The argument after "--" is the file.
"""

import json
import os
import sys

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from modifiers import add_modifier  # noqa: E402

# Blender only accepts some kinds of objects for some settings
TARGETS = {
    "mesh": lambda: bpy.data.meshes.new("Target"),
    "armature": lambda: bpy.data.armatures.new("Target"),
    "curve": lambda: bpy.data.curves.new("Target", "CURVE"),
    "lattice": lambda: bpy.data.lattices.new("Target"),
}


def is_same(prop, expected, actual):
    if prop.type == "ENUM" and prop.is_enum_flag:
        return set(expected) == actual
    if prop.type in {"INT", "FLOAT"}:
        expected = expected if prop.is_array else [expected]
        actual = list(actual) if prop.is_array else [actual]
        # Blender limits values to the setting's range
        return all(abs(min(max(e, prop.hard_min), prop.hard_max) - a) < 1e-5 for e, a in zip(expected, actual, strict=True))
    if prop.type == "BOOLEAN" and prop.is_array:
        return expected == list(actual)
    return expected == actual


def check(owner, kind, name, value, targets):
    description = {"type": kind, "settings": {name: value}}
    problem = None
    for target in targets:
        owner.modifiers.clear()
        try:
            modifier = add_modifier(owner, description, {"Target": target})
        except ValueError as error:
            # With an object, another kind may be accepted
            problem = str(error)
            continue
        prop = modifier.bl_rna.properties[name]
        actual = getattr(modifier, name)
        expected = target if prop.type == "POINTER" else value
        return None if is_same(prop, expected, actual) else f"set {value}, got {actual}"
    return problem


def create_triangle(name):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(0, 0, 0), (1, 0, 0), (0, 1, 0)], [], [(0, 1, 2)])
    return bpy.data.objects.new(name, mesh)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    targets = [bpy.data.objects.new(name, create()) for name, create in TARGETS.items()]
    with open(sys.argv[sys.argv.index("--") + 1], encoding="utf-8") as file:
        descriptions = json.load(file)

    problems, checked = [], 0
    # A modifier can only use vertex groups and UV maps that exist; First and Second are the test's values for text. On two objects,
    # because a vertex group and a UV map of the same object can't have the same name
    owner, uv_owner = create_triangle("Owner"), create_triangle("UV owner")
    for name in ("First", "Second"):
        owner.vertex_groups.new(name=name)
        uv_owner.data.uv_layers.new(name=name)
    for description in descriptions:
        kind = description["type"]
        # One at a time: what Blender accepts for a setting can depend on the others
        for name, value in description["settings"].items():
            problem = check(uv_owner if name.endswith("uv_layer") else owner, kind, name, value, targets)
            if problem is not None:
                problems.append(f"{kind}.{name}: {problem}")
            checked += 1

    # A typo in a vertex group's name is an error, not a modifier on the whole object
    if check(owner, "BEVEL", "vertex_group", "Missing", targets) != 'the BEVEL modifier\'s vertex_group: Owner has no "Missing"':
        problems.append("BEVEL.vertex_group: accepts a group that doesn't exist")

    for problem in problems:
        print("PROBLEM " + problem)
    print(f"CHECKED {checked}")


main()
