# Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
# Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

"""Makes the model that a .model.cs script describes as JSON, with bottlenoselabs.Assetyard.Models3D.Blender (Model.cs), in Blender's
scene.
"""

import os

import bpy

from modifiers import add_modifier

# Also in Model.cs
FORMAT = 4


def build(description, folder):
    """Textures' paths are relative to folder."""
    if description["format"] != FORMAT:
        raise ValueError(
            "the script's bottlenoselabs.Assetyard.Models3D.Blender package is for another version of Assetyard; use the same version of both"
        )

    scene = bpy.context.scene
    scene.render.fps = description["frames_per_second"]
    materials = {item["name"]: create_material(item, folder) for item in description["materials"]}
    # Modifiers such as a boolean join meshes, and what comes from one without colors would be black: so all meshes have them, or none
    has_colors = any(item["mesh"]["face_colors"] is not None for item in description["objects"] if "mesh" in item)
    objects = {}
    for item in description["objects"]:
        data = create_armature(item) if "bones" in item else create_mesh(item, materials, has_colors)
        result = bpy.data.objects.new(item["name"], data)
        # Blender shortens long names
        if result.name != item["name"]:
            raise ValueError(f"{item['name']}: the name is too long for Blender")
        scene.collection.objects.link(result)
        result.location = item["position"]
        result.rotation_mode = "QUATERNION"
        result.rotation_quaternion = item["rotation"]
        result.scale = item["scale"]
        objects[item["name"]] = result

    # What refers to other objects, once they all exist
    for item in description["objects"]:
        result = objects[item["name"]]
        if item["parent"] is not None:
            result.parent = objects[item["parent"]]
        if "bones" in item:
            add_bones(result, item["bones"])
        else:
            finish_mesh_object(result, item, objects)

    for item in description["animations"]:
        add_animation(item, objects, description["frames_per_second"])


def create_material(item, folder):
    material = bpy.data.materials.new(item["name"])
    shader = next(node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (*item["color"], 1.0)
    shader.inputs["Roughness"].default_value = item["roughness"]
    shader.inputs["Metallic"].default_value = item["metallic"]
    if item["texture"] is not None:
        add_color_texture(material, shader.inputs["Base Color"], item, folder)
    if item["normal_texture"] is not None:
        add_normal_texture(material, shader.inputs["Normal"], item, folder)

    # In the channels where glTF has them. The exporter puts different images together into one
    if item["roughness_texture"] is not None:
        add_channel_texture(material, shader.inputs["Roughness"], item, "roughness_texture", "Green", folder)
    if item["metallic_texture"] is not None:
        add_channel_texture(material, shader.inputs["Metallic"], item, "metallic_texture", "Blue", folder)
    if item["occlusion_texture"] is not None:
        output = material.node_tree.nodes.new("ShaderNodeGroup")
        output.node_tree = get_gltf_output()
        add_channel_texture(material, output.inputs["Occlusion"], item, "occlusion_texture", "Red", folder)

    if item["emissive_texture"] is not None:
        texture = add_image_node(material, item, load_image(item, item["emissive_texture"], "sRGB", folder))
        material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Emission Color"])
        shader.inputs["Emission Strength"].default_value = 1.0
    elif any(item["emissive"]):
        shader.inputs["Emission Color"].default_value = (*item["emissive"], 1.0)
        shader.inputs["Emission Strength"].default_value = 1.0
    return material


def get_gltf_output():
    """Gets the node group that the glTF exporter finds occlusion by: Blender's own shader has none."""
    name = "glTF Material Output"
    group = bpy.data.node_groups.get(name)
    if group is None:
        group = bpy.data.node_groups.new(name, "ShaderNodeTree")
        group.interface.new_socket("Occlusion", in_out="INPUT", socket_type="NodeSocketFloat")
        group.nodes.new("NodeGroupInput")
    return group


def load_image(item, name, color_space, folder):
    path = os.path.normpath(os.path.join(folder, name))
    if not os.path.isfile(path):
        raise ValueError(f"the material {item['name']}: there's no texture at {path}")
    # Materials share an image, so it's in the .glb file once
    for image in bpy.data.images:
        if image.filepath == path and image.colorspace_settings.name == color_space:
            return image
    image = bpy.data.images.load(path)
    # Blender only finds out that a file isn't an image when something needs its size
    if 0 in image.size:
        raise ValueError(f"the material {item['name']}: Blender can't read the texture {path}")
    image.colorspace_settings.name = color_space
    return image


def add_image_node(material, item, image):
    for node in material.node_tree.nodes:
        if node.type == "TEX_IMAGE" and node.image == image:
            return node
    texture = material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = image
    texture.interpolation = "Closest" if item["texture_sharp"] else "Linear"
    return texture


def add_channel_texture(material, value_input, item, key, channel, folder):
    tree = material.node_tree
    texture = add_image_node(material, item, load_image(item, item[key], "Non-Color", folder))
    separate = tree.nodes.new("ShaderNodeSeparateColor")
    tree.links.new(texture.outputs["Color"], separate.inputs["Color"])
    tree.links.new(separate.outputs[channel], value_input)


def add_normal_texture(material, normal_input, item, folder):
    tree = material.node_tree
    texture = add_image_node(material, item, load_image(item, item["normal_texture"], "Non-Color", folder))
    normal_map = tree.nodes.new("ShaderNodeNormalMap")
    normal_map.inputs["Strength"].default_value = item["normal_strength"]
    tree.links.new(texture.outputs["Color"], normal_map.inputs["Color"])
    tree.links.new(normal_map.outputs["Normal"], normal_input)


def add_color_texture(material, color_input, item, folder):
    tree = material.node_tree
    texture = add_image_node(material, item, load_image(item, item["texture"], "sRGB", folder))
    if item["color"] == [1, 1, 1]:
        tree.links.new(texture.outputs["Color"], color_input)
        return

    # What the glTF exporter recognizes as a texture times a color
    mix = tree.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    first, second = (next(socket for socket in mix.inputs if socket.name == name and socket.type == "RGBA") for name in "AB")
    tree.links.new(texture.outputs["Color"], first)
    second.default_value = (*item["color"], 1.0)
    tree.links.new(next(socket for socket in mix.outputs if socket.type == "RGBA"), color_input)


def create_mesh(item, materials, has_colors):
    source = item["mesh"]
    mesh = bpy.data.meshes.new(item["name"])
    mesh.from_pydata(source["vertices"], source["edges"], source["faces"], shade_flat=not source["smooth"])
    for name in item["materials"]:
        mesh.materials.append(materials[name])
    mesh.polygons.foreach_set("material_index", source["face_materials"])
    if source["face_uvs"] is not None:
        mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", source["face_uvs"])
    if has_colors:
        # cook_model.py exports the active one
        colors = mesh.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="CORNER")
        colors.data.foreach_set("color", source["face_colors"] or [1.0] * (len(mesh.loops) * 4))
        mesh.color_attributes.active_color = colors
        mesh.color_attributes.render_color_index = 0
    mesh.update()
    return mesh


def finish_mesh_object(result, item, objects):
    result.hide_render = not item["exported"]
    # Before the modifiers, which refer to them by name
    for source in item["vertex_groups"]:
        group = result.vertex_groups.new(name=source["name"])
        for vertex, weight in source["weights"]:
            group.add([vertex], weight, "REPLACE")

    for source in item["modifiers"]:
        try:
            add_modifier(result, source, objects)
        except ValueError as error:
            raise ValueError(f"{item['name']}: {error}") from error

    radii = item["mesh"]["skin_radii"]
    if radii:
        # Adding a skin modifier gives the mesh these
        if not result.data.skin_vertices:
            raise ValueError(f"{item['name']}: the mesh has skin radii, but the object has no SkinModifier")
        vertices = result.data.skin_vertices[0].data
        for index, (vertex, radius) in enumerate(zip(vertices, radii, strict=True)):
            vertex.radius = (radius, radius)
            vertex.use_root = index == 0

    if item["skeleton"] is not None:
        result.parent = objects[item["skeleton"]]
        result.modifiers.new("Skeleton", "ARMATURE").object = result.parent


def create_armature(item):
    return bpy.data.armatures.new(item["name"])


def add_bones(result, bones):
    # Bones can only be added in edit mode
    bpy.context.view_layer.objects.active = result
    bpy.ops.object.mode_set(mode="EDIT")
    edit_bones = result.data.edit_bones
    for item in bones:
        bone = edit_bones.new(item["name"])
        if bone.name != item["name"]:
            raise ValueError(f"{item['name']}: the bone's name is too long for Blender")
        bone.head = item["head"]
        bone.tail = item["tail"]
        # A bone's parent was added before it
        if item["parent"] is not None:
            bone.parent = edit_bones[item["parent"]]
    bpy.ops.object.mode_set(mode="OBJECT")
    for bone in result.pose.bones:
        bone.rotation_mode = "QUATERNION"


def add_animation(item, objects, frames_per_second):
    """Adds an action, with a track for each object it moves: the glTF exporter makes one animation of all the tracks of an action."""
    action = bpy.data.actions.new(item["name"])
    owners = list(dict.fromkeys(track["object"] for track in item["tracks"]))
    for name in owners:
        owner = objects[name]
        animation = owner.animation_data or owner.animation_data_create()
        animation.action = action
        for track in (track for track in item["tracks"] if track["object"] == name):
            target = owner if track["bone"] is None else owner.pose.bones[track["bone"]]
            prop = track["property"]
            before = getattr(target, prop).copy()
            for keyframe in track["keyframes"]:
                setattr(target, prop, keyframe["value"])
                target.keyframe_insert(prop, frame=round(keyframe["time"] * frames_per_second))
            # Keyframes are the animation's only: the model itself stays as it was
            setattr(target, prop, before)

        slot = animation.action_slot
        for curve in action.layers[0].strips[0].channelbag(slot).fcurves:
            for point in curve.keyframe_points:
                point.interpolation = item["interpolation"]
        nla_track = animation.nla_tracks.new()
        nla_track.name = item["name"]
        strip = nla_track.strips.new(item["name"], 0, action)
        strip.action_slot = slot
        nla_track.mute = True
        animation.action = None
