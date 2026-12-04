// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Writes a C# class for each of Blender's modifiers in rna.json, and the enums they use. Started by bindgen.sh:
// dotnet run generate.cs -- <rna.json> <output folder>
#:property PublishAot=false

using System.Globalization;
using System.Security;
using System.Text;
using System.Text.Json;

// Modifiers that a script can't use with settings alone, and why
var skippedModifiers = new Dictionary<string, string>
{
    ["NODES"] = "needs a node group",
    ["MESH_CACHE"] = "plays a file",
    ["MESH_SEQUENCE_CACHE"] = "plays a file",
    ["DATA_TRANSFER"] = "the values it accepts depend on the data of both meshes",
    ["UV_PROJECT"] = "its projectors aren't settings",
    ["MULTIRES"] = "needs sculpted data",
    ["HOOK"] = "needs vertices picked in Blender",
    ["LAPLACIANDEFORM"] = "needs binding in Blender",
    ["MESH_DEFORM"] = "needs binding in Blender",
    ["SURFACE_DEFORM"] = "needs binding in Blender",
    ["VOLUME_TO_MESH"] = "needs a volume object",
    ["BUILD"] = "only does something over time, which glTF can't hold",
    ["WAVE"] = "only does something over time, which glTF can't hold",
    ["CLOTH"] = "simulation",
    ["COLLISION"] = "simulation",
    ["DYNAMIC_PAINT"] = "simulation",
    ["EXPLODE"] = "simulation",
    ["FLUID"] = "simulation",
    ["PARTICLE_INSTANCE"] = "simulation",
    ["PARTICLE_SYSTEM"] = "simulation",
    ["SOFT_BODY"] = "simulation",
    ["SURFACE"] = "simulation"
};

// Settings that point to kinds of data the library doesn't have
var skippedTargets = new HashSet<string> { "Texture", "Collection" };

// Enums that several modifiers share, by their values; any other enum is named after its modifier and setting
var sharedEnums = new Dictionary<string, string>
{
    ["X,Y,Z"] = "Axis",
    ["POS_X,POS_Y,POS_Z,NEG_X,NEG_Y,NEG_Z"] = "SignedAxis"
};

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run generate.cs -- <rna.json> <output folder>");
    return 2;
}

using var document = JsonDocument.Parse(File.ReadAllBytes(args[0]));
var root = document.RootElement;
var version = root.GetProperty("blender").GetString()!;
var modifiers = root.GetProperty("modifiers").EnumerateArray().ToList();
var types = modifiers.Select(modifier => Text(modifier, "type")).ToHashSet();
var unknown = skippedModifiers.Keys.Where(type => !types.Contains(type)).ToList();
if (unknown.Count > 0)
{
    throw new InvalidOperationException($"Skipped modifiers that Blender {version} doesn't have: {string.Join(", ", unknown)}");
}

// Everything in memory first, so an error doesn't leave half of the files
var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
var enums = new Dictionary<string, string>();
var sharedBody = new StringBuilder();
foreach (var modifier in modifiers.Where(modifier => !skippedModifiers.ContainsKey(Text(modifier, "type"))))
{
    GenerateModifier(modifier);
}

files["SharedEnums.g.cs"] = Header() + sharedBody.ToString().TrimEnd() + "\n";
files["BlenderVersion.g.cs"] = Header() + $$"""
    /// <summary>
    ///     The version of Blender the modifiers were generated from.
    /// </summary>
    internal static class BlenderVersion
    {
        public const string Generated = "{{version}}";
    }

    """;

Directory.CreateDirectory(args[1]);
foreach (var file in Directory.EnumerateFiles(args[1], "*.g.cs"))
{
    File.Delete(file);
}

foreach (var (name, content) in files)
{
    File.WriteAllText(Path.Combine(args[1], name), content.ReplaceLineEndings("\n"));
}

Console.WriteLine($"Blender {version}: {files.Count - 2} modifiers, {enums.Count} enums; skipped {skippedModifiers.Count} modifiers");
return 0;

void GenerateModifier(JsonElement modifier)
{
    var className = Text(modifier, "class");
    var properties = new StringBuilder();
    var writes = new StringBuilder();
    var enumBody = new StringBuilder();
    foreach (var setting in modifier.GetProperty("settings").EnumerateArray())
    {
        if (setting.TryGetProperty("readonly", out _) ||
            Text(setting, "subtype") is "FILE_PATH" or "DIR_PATH" ||
            (Text(setting, "type") == "POINTER" && skippedTargets.Contains(Text(setting, "target"))))
        {
            continue;
        }

        var name = Text(setting, "name");
        var property = Pascal(name);
        var type = GetType(className, setting, enumBody);
        properties.Append(CultureInfo.InvariantCulture, $$"""

                /// <summary>
                ///     {{Describe(setting)}}
                /// </summary>
                public {{type}}? {{property}} { get; set; }

            """);
        var value = Text(setting, "type") == "ENUM" ? $"{property}.HasValue ? BlenderNames.Get({property}.Value) : null" : property;
        writes.Append(CultureInfo.InvariantCulture, $"        writer.Write(\"{name}\", {value});\n");
    }

    files[className + ".g.cs"] = Header() + $$"""
        /// <summary>
        ///     Blender's {{Escape(Text(modifier, "label"))}} modifier. Settings that aren't set keep Blender's value for a new modifier. See
        ///     <see href="https://docs.blender.org/api/current/bpy.types.{{className}}.html">Blender's documentation</see>.
        /// </summary>
        public sealed class {{className}} : Modifier
        {
        {{properties.ToString().TrimStart('\n')}}
            internal override string BlenderType => "{{Text(modifier, "type")}}";

            internal override void WriteSettings(SettingsWriter writer)
            {
        {{writes.ToString().TrimEnd()}}
            }
        }

        {{enumBody}}
        """.TrimEnd() + "\n";
}

string GetType(
    string className,
    JsonElement setting,
    StringBuilder enumBody)
{
    var type = Text(setting, "type");
    var dimensions = setting.TryGetProperty("dimensions", out var sizes) ? string.Join("x", sizes.EnumerateArray()) : string.Empty;
    return (type, dimensions) switch
    {
        ("BOOLEAN", "") => "bool",
        ("BOOLEAN", "3") => "Axes",
        ("INT", "") => "int",
        ("FLOAT", "") => "float",
        ("FLOAT", "2") => "Vector2",
        ("FLOAT", "3") => "Vector3",
        ("STRING", "") => "string",
        ("POINTER", "") when Text(setting, "target") == "Object" => "ModelObject",
        ("ENUM", "") => GetEnum(className, setting, enumBody),
        _ => throw new NotSupportedException($"{className}.{Text(setting, "name")}: no C# type for {type} {dimensions}")
    };
}

string GetEnum(
    string className,
    JsonElement setting,
    StringBuilder enumBody)
{
    var items = setting.GetProperty("items").EnumerateArray().ToList();
    var names = items.Select(item => Text(item, "name")).ToList();
    var key = string.Join(",", names);
    var isShared = sharedEnums.TryGetValue(key, out var enumName);
    enumName ??= JoinWords(className[..^"Modifier".Length], Pascal(Text(setting, "name")));
    if (enums.TryGetValue(enumName, out var existing))
    {
        return existing == key ? enumName : throw new InvalidOperationException($"Two enums with different values are named {enumName}");
    }

    enums.Add(enumName, key);
    var isFlags = setting.TryGetProperty("flags", out _);
    var members = names.Select(name => Member(setting, name)).ToList();
    if (members.Distinct().Count() != members.Count || (isFlags && members.Contains("None")))
    {
        throw new InvalidOperationException($"{enumName} has members with the same name");
    }

    var body = isShared ? sharedBody : enumBody;
    var summary = isShared ? "Values that several modifiers' settings use." : $"Values of <see cref=\"{className}.{Pascal(Text(setting, "name"))}\" />.";
    body.Append(CultureInfo.InvariantCulture, $"/// <summary>\n///     {summary}\n/// </summary>\n{(isFlags ? "[Flags]\n" : string.Empty)}public enum {enumName}\n{{\n");
    if (isFlags)
    {
        body.Append("    /// <summary>\n    ///     None of them.\n    /// </summary>\n    None = 0,\n\n");
    }

    body.AppendJoin(",\n\n", members.Select((member, i) =>
        $"    /// <summary>\n    ///     {Escape(Text(items[i], "label"))}: Blender's <c>{names[i]}</c>.\n    /// </summary>\n    {member}{(isFlags ? $" = 1 << {i}" : string.Empty)}"));
    body.Append("\n}\n\ninternal static partial class BlenderNames\n{\n");
    if (isFlags)
    {
        body.Append(CultureInfo.InvariantCulture, $"    public static IReadOnlyList<string> Get({enumName} value)\n    {{\n        var names = new List<string>();\n");
        for (var i = 0; i < members.Count; i++)
        {
            body.Append(CultureInfo.InvariantCulture, $"        if ((value & {enumName}.{members[i]}) != 0)\n        {{\n            names.Add(\"{names[i]}\");\n        }}\n\n");
        }

        body.Append("        return names;\n    }\n");
    }
    else
    {
        body.Append(CultureInfo.InvariantCulture, $"    public static string Get({enumName} value)\n    {{\n        return value switch\n        {{\n");
        for (var i = 0; i < members.Count; i++)
        {
            body.Append(CultureInfo.InvariantCulture, $"            {enumName}.{members[i]} => \"{names[i]}\",\n");
        }

        body.Append("            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)\n        };\n    }\n");
    }

    body.Append("}\n\n");
    return enumName;
}

string Describe(JsonElement setting)
{
    var text = new StringBuilder($"{Escape(Text(setting, "label"))}: Blender's <c>{Text(setting, "name")}</c>.");
    if (Text(setting, "subtype") == "ANGLE")
    {
        text.Append(" In radians.");
    }

    if (setting.TryGetProperty("default", out var value) && FormatValue(setting, value) is { Length: > 0 } formatted)
    {
        text.Append(CultureInfo.InvariantCulture, $" {formatted} unless set.");
    }

    if (setting.TryGetProperty("min", out var min))
    {
        // Blender's limits for "no limit" are the type's own
        var limit = Text(setting, "type") == "INT" ? int.MaxValue : float.MaxValue * 0.99;
        var hasMin = min.GetDouble() > -limit;
        var hasMax = setting.GetProperty("max").GetDouble() < limit;
        var (low, high) = (Number(min), Number(setting.GetProperty("max")));
        text.Append((hasMin, hasMax) switch
        {
            (true, true) => $" From {low} to {high}.",
            (true, false) => $" {low} or more.",
            (false, true) => $" {high} or less.",
            _ => string.Empty
        });
    }

    return text.ToString();
}

string FormatValue(JsonElement setting, JsonElement value)
{
    return value.ValueKind switch
    {
        JsonValueKind.True => "On",
        JsonValueKind.False => "Off",
        JsonValueKind.Number => Number(value),
        JsonValueKind.String when value.GetString() == string.Empty => "Empty",
        JsonValueKind.String => $"<c>{Escape(Text(setting, "type") == "ENUM" ? Member(setting, value.GetString()!) : value.GetString()!)}</c>",
        JsonValueKind.Array when value.GetArrayLength() == 0 => "None",
        JsonValueKind.Array => $"({string.Join(", ", value.EnumerateArray().Select(item => FormatValue(setting, item)))})",
        _ => throw new NotSupportedException($"{Text(setting, "name")}: default {value}")
    };
}

// Blender's numbers are 32-bit: 0.1, not 0.10000000149011612
static string Number(JsonElement value)
{
    return value.TryGetInt32(out var integer)
        ? integer.ToString(CultureInfo.InvariantCulture)
        : ((float)value.GetDouble()).ToString(CultureInfo.InvariantCulture);
}

// The C# name of an enum's value: None for FSTR_NONE
static string Member(JsonElement setting, string name)
{
    var prefix = CommonPrefix(setting.GetProperty("items").EnumerateArray().Select(item => Text(item, "name")).ToList());
    return Pascal(name[prefix.Length..]);
}

// FSTR_ for FSTR_NONE, FSTR_NEW, ...: whole words that every value starts with
static string CommonPrefix(List<string> names)
{
    var prefix = names[0][..(names[0].IndexOf('_', StringComparison.Ordinal) + 1)];
    return names.Count > 1 && prefix.Length > 0 && names.All(name => name.StartsWith(prefix, StringComparison.Ordinal) && char.IsAsciiLetter(name[prefix.Length]))
        ? prefix
        : string.Empty;
}

// SimpleDeform + DeformMethod = SimpleDeformMethod
static string JoinWords(string first, string second)
{
    for (var length = Math.Min(first.Length, second.Length); length > 1; length--)
    {
        if (char.IsAsciiLetterUpper(second[0]) &&
            first.EndsWith(second[..length], StringComparison.Ordinal) &&
            (length == second.Length || char.IsAsciiLetterUpper(second[length])))
        {
            return first + second[length..];
        }
    }

    return first + second;
}

static string Pascal(string name)
{
    return string.Concat(name.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant()));
}

static string Text(JsonElement element, string property)
{
    return element.GetProperty(property).GetString()!;
}

static string Escape(string text)
{
    return SecurityElement.Escape(text);
}

static string Header()
{
    return """
        // <auto-generated>
        //     Written by bindgen/Blender/bindgen.sh from bindgen/Blender/rna.json. Don't edit it by hand.
        // </auto-generated>
        #nullable enable

        using System;
        using System.Collections.Generic;
        using System.Numerics;

        namespace bottlenoselabs.Assetyard.Models3D.Blender;


        """;
}
