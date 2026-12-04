// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.Assetyard.Shaders.Analyzers;

/// <summary>
///     Translates a shader in C# to HLSL: its uniforms, the structs and functions that its stages use, and the stages. This part is for
///     what's declared; the other part is for the code in functions.
/// </summary>
internal sealed partial class ShaderTranslator
{
    private const string LibraryNamespace = "bottlenoselabs.Assetyard.Shaders";
    private const string ShaderClass = "Shader";
    private const string TextureClass = "Texture2D";
    private const string TextureArrayClass = "Texture2DArray";
    private const string TextureCubeClass = "TextureCube";
    private const string StorageTextureClass = "StorageTexture2D";
    private const string WritableTextureClass = "WritableTexture2D";
    private const string StorageBufferClass = "StorageBuffer";
    private const string WritableStorageBufferClass = "WritableStorageBuffer";
    private const string UInt2Struct = "UInt2";
    private const string UInt4Struct = "UInt4";
    private const string StorageTextureType = "Texture2D<float4>";
    private const string WritableTextureType = "RWTexture2D<float4>";

    // Without it, Vulkan would only take textures with 4 floats for each pixel. Textures that are only written can have any format then
    private const string WritableTextureAttribute = "[[vk::image_format(\"unknown\")]]";
    private const int RegisterSize = 16;
    private const int MaximumThreadsPerGroup = 1024;

    private readonly CSharpCompilation _compilation;
    private readonly INamedTypeSymbol _shader;

    // Each part of the HLSL, in the order it's needed
    private readonly StringBuilder _uniforms = new();
    private readonly StringBuilder _resources = new();
    private readonly StringBuilder _structs = new();
    private readonly StringBuilder _constants = new();
    private readonly StringBuilder _prototypes = new();
    private readonly StringBuilder _functions = new();

    private readonly Dictionary<ISymbol, string> _globalNames = new(SymbolEqualityComparer.Default);
    private readonly HashSet<string> _usedGlobalNames = new(StringComparer.Ordinal);
    private readonly Dictionary<ISymbol, ShaderStage> _uniformStages = new(SymbolEqualityComparer.Default);

    // The textures and storage buffers in the shader's constructor
    private readonly Dictionary<ISymbol, ShaderStage> _resourceStages = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _usedResources = new(SymbolEqualityComparer.Default);

    // The functions that read and write storage buffers, and write textures
    private readonly HashSet<string> _storageFunctions = new(StringComparer.Ordinal);
    private readonly HashSet<ISymbol> _structsWithSemantics = new(SymbolEqualityComparer.Default);

    // What FragmentMain returns, when that's more than a color
    private readonly HashSet<ISymbol> _fragmentOutputs = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _structsInProgress = new(SymbolEqualityComparer.Default);
    private readonly Queue<IMethodSymbol> _pendingMethods = new();

    private readonly List<(DiagnosticDescriptor Descriptor, Location Location, string Message)> _errors = [];
    private readonly List<IOperation> _bodies = [];

    // What each function uses, with where
    private readonly Dictionary<IMethodSymbol, List<(ISymbol Symbol, Location Location)>> _uses = new(SymbolEqualityComparer.Default);

    private ShaderTranslator(CSharpCompilation compilation, INamedTypeSymbol shader)
    {
        _compilation = compilation;
        _shader = shader;
    }

    /// <summary>
    ///     Gets the classes in a file that are shaders.
    /// </summary>
    public static IReadOnlyList<INamedTypeSymbol> FindShaders(SemanticModel model, CancellationToken cancellationToken)
    {
        return model.SyntaxTree.GetRoot(cancellationToken)
            .DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Select(declaration => model.GetDeclaredSymbol(declaration, cancellationToken))
            .OfType<INamedTypeSymbol>()
            .Where(type => IsLibraryType(type.BaseType, ShaderClass))
            .ToList();
    }

    /// <summary>
    ///     Translates a shader, as far as that's possible: the result says what isn't.
    /// </summary>
    public static ShaderTranslation Translate(
        CSharpCompilation compilation,
        INamedTypeSymbol shader,
        string fileName)
    {
        return new ShaderTranslator(compilation, shader).TranslateShader(fileName);
    }

    private static bool IsLibraryType(ITypeSymbol? type, string name)
    {
        return type?.Name == name && type.ContainingNamespace.ToDisplayString() == LibraryNamespace;
    }

    private static bool HasAttribute(ISymbol symbol, string name)
    {
        return symbol.GetAttributes().Any(attribute => IsLibraryType(attribute.AttributeClass, name));
    }

    private static ShaderException Error(
        DiagnosticDescriptor descriptor,
        ISymbol symbol,
        string message)
    {
        return new ShaderException(descriptor, symbol.Locations.FirstOrDefault(location => location.IsInSource) ?? symbol.Locations[0], message);
    }

    // Goes on after an error, to find those of other functions too
    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (ShaderException exception)
        {
            // Two functions can use the same struct that has something wrong in it
            var error = (exception.Descriptor, exception.Location, exception.Message);
            if (!_errors.Contains(error))
            {
                _errors.Add(error);
            }
        }
    }

    private ShaderTranslation TranslateShader(string fileName)
    {
        var entryPoints = new List<(ShaderStage Stage, IMethodSymbol Method)>();
        foreach (var stage in new[] { ShaderStage.Vertex, ShaderStage.Fragment, ShaderStage.Compute })
        {
            var methods = _shader.GetMembers($"{stage}Main").OfType<IMethodSymbol>().ToList();
            if (methods.Count > 1)
            {
                Try(() => throw Error(Diagnostics.DuplicateMainFunction, methods[1], $"there's more than one {stage}Main"));
            }

            if (methods.Count > 0)
            {
                entryPoints.Add((stage, methods[0]));
                _globalNames.Add(methods[0], methods[0].Name);
            }
        }

        if (entryPoints.Count == 0)
        {
            Try(() => throw Error(Diagnostics.NoMainFunction, _shader, $"{_shader.Name} has no VertexMain, FragmentMain or ComputeMain"));
        }

        if (entryPoints.Count > 1 && entryPoints[entryPoints.Count - 1] is (ShaderStage.Compute, var computeMain))
        {
            Try(() => throw Error(Diagnostics.ComputeWithOtherStages, computeMain, "a compute shader has no other stages: put ComputeMain in a file of its own"));
        }

        // They have their names in HLSL, whatever else there is
        foreach (var (stage, _) in entryPoints)
        {
            _usedGlobalNames.Add($"{stage}Main");
        }

        Try(AddResources);
        var varyings = entryPoints.FirstOrDefault(entryPoint => entryPoint.Stage == ShaderStage.Vertex).Method?.ReturnType;
        foreach (var (stage, method) in entryPoints)
        {
            Try(() => AddEntryPoint(stage, method, varyings));
        }

        while (_pendingMethods.Count > 0)
        {
            var method = _pendingMethods.Dequeue();
            Try(() => AddFunction(method));
        }

        foreach (var (stage, method) in entryPoints)
        {
            Try(() => CheckUses(stage, method, [], []));
        }

        AddResourceDeclarations();
        var hlsl = new StringBuilder($"// From {fileName}, by Assetyard\n");
        foreach (var part in new[] { _uniforms, _resources, _structs, _constants, _prototypes, _functions })
        {
            if (part.Length > 0)
            {
                hlsl.Append('\n').Append(part.ToString().TrimEnd('\n')).Append('\n');
            }
        }

        return new ShaderTranslation(hlsl.ToString(), _errors, [.. entryPoints.Select(entryPoint => entryPoint.Method)], _bodies);
    }

    // What the game gives to the shader: the parameters of its constructor
    private void AddResources()
    {
        if (_shader.InstanceConstructors.Length != 1)
        {
            throw Error(Diagnostics.UniformParameter, _shader, "a shader has one constructor");
        }

        var slots = new Dictionary<ShaderStage, int>();
        foreach (var parameter in _shader.InstanceConstructors[0].Parameters)
        {
            var stages = new[] { ShaderStage.Vertex, ShaderStage.Fragment, ShaderStage.Compute }
                .Where(stage => HasAttribute(parameter, $"{stage}UniformsAttribute"))
                .ToList();
            if (IsResource(parameter.Type))
            {
                if (stages.Count > 0)
                {
                    throw Error(Diagnostics.UniformParameter, parameter, $"{parameter.Name} is a {GetResourceKind(parameter.Type)}, and not uniforms: it has no attribute");
                }

                AddResource(parameter);
                continue;
            }

            if (stages.Count != 1)
            {
                throw Error(Diagnostics.UniformParameter, parameter, $"{parameter.Name} needs one of [VertexUniforms], [FragmentUniforms] and [ComputeUniforms]");
            }

            slots.TryGetValue(stages[0], out var slot);
            slots[stages[0]] = slot + 1;
            _uniformStages.Add(parameter, stages[0]);
            AddUniforms(parameter, stages[0], slot);
        }
    }

    private void AddResource(IParameterSymbol parameter)
    {
        _resourceStages.Add(parameter, GetResourceStage(parameter.Type));
        var name = GetGlobalName(parameter, parameter.Name);
        if (IsTexture(parameter.Type))
        {
            _usedGlobalNames.Add(GetSamplerName(name));
        }
    }

    private ShaderStage GetResourceStage(ITypeSymbol type)
    {
        // A compute shader has no other stages
        if (IsWritable(type) || _shader.GetMembers("ComputeMain").Length > 0)
        {
            return ShaderStage.Compute;
        }

        return IsTexture(type) || IsStorageTexture(type) ? ShaderStage.Fragment : ShaderStage.Vertex;
    }

    // SDL has the fragment stage's textures in space2, each with the sampler that has the same number. What the vertex or compute stage reads
    // is in space0, and what the compute stage changes in space1. The game has slots from 0 for each kind. SDL_shadercross takes the first
    // textures for those with a sampler, so they're before the others
    private void AddResourceDeclarations()
    {
        var parameters = _shader.InstanceConstructors.SelectMany(constructor => constructor.Parameters).Where(_resourceStages.ContainsKey);
        foreach (var parameter in parameters.OrderBy(parameter => IsStorageTexture(parameter.Type)))
        {
            // Its register can be that of a storage buffer
            if (_resourceStages[parameter] == ShaderStage.Compute && !_usedResources.Contains(parameter))
            {
                continue;
            }

            var type = parameter.Type;
            var name = _globalNames[parameter];
            var slot = GetResources(type).IndexOf(parameter);
            var space = _resourceStages[parameter] == ShaderStage.Fragment ? 2 : 0;
            if (IsWritableTexture(type))
            {
                _resources.Append($"{WritableTextureAttribute} {WritableTextureType} {name} : register(u{slot}, space1);\n");
            }
            else if (IsTexture(type))
            {
                _resources.Append($"{GetTextureType(type)} {name} : register(t{slot}, space{space});\n");
                _resources.Append($"SamplerState {GetSamplerName(name)} : register(s{slot}, space{space});\n");
            }
            else if (IsStorageTexture(type))
            {
                _resources.Append($"{StorageTextureType} {name} : register(t{GetFirstRegister(parameter) + slot}, space{space});\n");
            }
            else
            {
                var register = GetFirstRegister(parameter) + slot;
                _resources.Append($"{GetBufferType(type)} {name} : register({(IsWritable(type) ? $"u{register}, space1" : $"t{register}, space0")});\n");
            }
        }
    }

    // Textures with a sampler, those without one, and storage buffers share their registers in this order. In a compute shader, SDL only knows
    // of those of each kind up to the last one that the shader uses
    private int GetFirstRegister(IParameterSymbol resource)
    {
        var stage = _resourceStages[resource];
        return _resourceStages.Keys
            .OfType<IParameterSymbol>()
            .Where(parameter => _resourceStages[parameter] == stage && IsWritable(parameter.Type) == IsWritable(resource.Type))
            .Where(parameter => GetRegisterOrder(parameter.Type) < GetRegisterOrder(resource.Type))
            .Where(parameter => stage != ShaderStage.Compute || _usedResources.Contains(parameter))
            .GroupBy(parameter => GetRegisterOrder(parameter.Type))
            .Sum(kind => kind.Max(parameter => GetResources(parameter.Type).IndexOf(parameter) + 1));
    }

    private static int GetRegisterOrder(ITypeSymbol type)
    {
        if (IsStorageBuffer(type))
        {
            return 2;
        }

        return IsStorageTexture(type) ? 1 : 0;
    }

    // Those of the same kind, by their slot. All textures with a sampler are one kind
    private List<IParameterSymbol> GetResources(ITypeSymbol type)
    {
        return _shader.InstanceConstructors[0].Parameters.Where(parameter => IsResource(parameter.Type) && (parameter.Type.Name == type.Name || (IsTexture(parameter.Type) && IsTexture(type)))).ToList();
    }

    // A cbuffer with the same layout as the C# struct, whatever that is: packoffset says where each field is
    private void AddUniforms(
        IParameterSymbol parameter,
        ShaderStage stage,
        int slot)
    {
        var name = GetGlobalName(parameter, parameter.Name);
        _uniforms.Append($"cbuffer {stage}Uniforms{slot} : register(b{slot}, space{GetUniformSpace(stage)})\n{{\n");
        if (GetBuiltInType(parameter.Type) is { } type)
        {
            AddUniform(parameter, parameter.Type, type, name, 0);
        }
        else
        {
            var offset = 0;
            foreach (var field in GetFields(parameter.Type, parameter))
            {
                var fieldType = GetBuiltInType(field.Type) ?? throw Error(Diagnostics.UniformType, field.Symbol, "a struct in a struct can't be in uniforms yet");
                AddUniform(field.Symbol, field.Type, fieldType, $"{name}_{field.Symbol.Name}", offset);
                offset += GetSize(field.Type);
            }
        }

        _uniforms.Append("};\n\n");
    }

    // Where SDL has them
    private static int GetUniformSpace(ShaderStage stage)
    {
        return stage switch
        {
            ShaderStage.Vertex => 1,
            ShaderStage.Fragment => 3,
            _ => 2
        };
    }

    private void AddUniform(
        ISymbol symbol,
        ITypeSymbol type,
        string hlslType,
        string name,
        int offset)
    {
        if (type.SpecialType == SpecialType.System_Boolean)
        {
            throw Error(Diagnostics.UniformType, symbol, "a bool can't be in uniforms: use a uint");
        }

        var start = offset % RegisterSize;
        if (IsMatrix(type))
        {
            if (start != 0)
            {
                throw Error(
                    Diagnostics.UniformLayout,
                    symbol,
                    $"{symbol.Name} is a matrix at byte {offset}, and GPUs need those at a multiple of {RegisterSize} bytes: put matrices first");
            }

            // .NET has a matrix's rows one after the other in memory
            _uniforms.Append($"    row_major {hlslType} {name} : packoffset(c{offset / RegisterSize});\n");
            return;
        }

        if (start + GetSize(type) > RegisterSize)
        {
            throw Error(
                Diagnostics.UniformLayout,
                symbol,
                $"{symbol.Name} is at byte {offset} and goes across a multiple of {RegisterSize} bytes, which GPUs can't read: move it, or put a float before it");
        }

        _uniforms.Append($"    {hlslType} {name} : packoffset(c{offset / RegisterSize}.{"xyzw"[start / 4]});\n");
    }

    private void AddEntryPoint(
        ShaderStage stage,
        IMethodSymbol method,
        ITypeSymbol? varyings)
    {
        var parameters = new List<string>();
        string returnSemantic;
        if (stage == ShaderStage.Vertex)
        {
            foreach (var parameter in method.Parameters)
            {
                var name = GetLocalName(parameter);
                var isVertexId = HasAttribute(parameter, "VertexIdAttribute");
                if (isVertexId || HasAttribute(parameter, "InstanceIdAttribute"))
                {
                    if (parameter.Type.SpecialType != SpecialType.System_UInt32)
                    {
                        throw Error(Diagnostics.MainFunctionParameters, parameter, $"{(isVertexId ? "[VertexId]" : "[InstanceId]")} is a uint");
                    }

                    parameters.Add($"uint {name} : {(isVertexId ? "SV_VertexID" : "SV_InstanceID")}");
                }
                else if (IsStruct(parameter.Type))
                {
                    parameters.Add($"{GetStructWithSemantics(parameter.Type, parameter)} {name}");
                }
                else
                {
                    throw Error(Diagnostics.MainFunctionParameters, parameter, "VertexMain takes [VertexId], [InstanceId], and a struct with the fields of a vertex");
                }
            }

            if (method.Parameters.Count(parameter => IsStruct(parameter.Type)) > 1)
            {
                throw Error(Diagnostics.MainFunctionParameters, method, "VertexMain takes one struct with the fields of a vertex");
            }

            returnSemantic = GetVertexReturnSemantic(method);
        }
        else if (stage == ShaderStage.Fragment)
        {
            if (method.Parameters.Length > 1 ||
                (method.Parameters.Length == 1 && (!IsStruct(method.Parameters[0].Type) ||
                                                   (varyings != null && !SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, varyings)))))
            {
                throw Error(Diagnostics.MainFunctionParameters, method, "FragmentMain takes the struct that VertexMain returns, or nothing");
            }

            foreach (var parameter in method.Parameters)
            {
                parameters.Add($"{GetStructWithSemantics(parameter.Type, parameter)} {GetLocalName(parameter)}");
            }

            returnSemantic = GetFragmentReturnSemantic(method);
        }
        else
        {
            parameters.AddRange(GetComputeParameters(method));
            returnSemantic = string.Empty;
            var (x, y) = GetThreadsPerGroup(method);
            _functions.Append($"[numthreads({x}, {y}, 1)]\n");
        }

        AddFunctionBody(method, $"{GetTypeName(method.ReturnType, method)} {method.Name}({string.Join(", ", parameters)}){returnSemantic}");
    }

    private IEnumerable<string> GetComputeParameters(IMethodSymbol method)
    {
        if (!method.ReturnsVoid)
        {
            throw Error(Diagnostics.MainFunctionReturnType, method, "ComputeMain returns nothing: it writes to a WritableStorageBuffer or a WritableTexture2D");
        }

        if (method.Parameters.Length > 1 ||
            method.Parameters.Any(parameter => !HasAttribute(parameter, "ThreadIdAttribute") || GetBuiltInType(parameter.Type) is not ("uint" or "uint2")))
        {
            throw Error(Diagnostics.MainFunctionParameters, method, "ComputeMain takes [ThreadId], which is a uint or a UInt2, or nothing");
        }

        // Each row would have the same numbers
        if (method.Parameters.Any(parameter => GetBuiltInType(parameter.Type) == "uint") && GetThreadsPerGroup(method).Y > 1)
        {
            throw Error(Diagnostics.MainFunctionParameters, method, "with rows of threads in a group, [ThreadId] is a UInt2");
        }

        return method.Parameters.Select(parameter => $"{GetBuiltInType(parameter.Type)} {GetLocalName(parameter)} : SV_DispatchThreadID");
    }

    private static (int X, int Y) GetThreadsPerGroup(IMethodSymbol method)
    {
        var attribute = method.GetAttributes().FirstOrDefault(attribute => IsLibraryType(attribute.AttributeClass, "ThreadsPerGroupAttribute"));
        var counts = attribute?.ConstructorArguments.Select(argument => argument.Value).OfType<int>().ToList();
        if (counts is { Count: 2 } && counts.All(count => count is > 0 and <= MaximumThreadsPerGroup) && counts[0] * counts[1] <= MaximumThreadsPerGroup)
        {
            return (counts[0], counts[1]);
        }

        throw Error(
            Diagnostics.ThreadsPerGroup,
            method,
            $"ComputeMain needs [ThreadsPerGroup(64)], or [ThreadsPerGroup(8, 8)] for a thread for each pixel: from 1 to {MaximumThreadsPerGroup} threads");
    }

    private string GetVertexReturnSemantic(IMethodSymbol method)
    {
        if (GetBuiltInType(method.ReturnType) == "float4")
        {
            return " : SV_Position";
        }

        if (!IsStruct(method.ReturnType) ||
            GetFields(method.ReturnType, method).Count(field => HasAttribute(field.Symbol, "PositionAttribute")) != 1)
        {
            throw Error(Diagnostics.MainFunctionReturnType, method, "VertexMain returns a struct with one field that has [Position], or a Vector4 with only the position");
        }

        GetStructWithSemantics(method.ReturnType, method);
        return string.Empty;
    }

    private string GetFragmentReturnSemantic(IMethodSymbol method)
    {
        var type = method.ReturnType;
        if (method.ReturnsVoid)
        {
            return string.Empty;
        }

        if (GetBuiltInType(type) == "float4")
        {
            return " : SV_Target0";
        }

        var fields = IsStruct(type) ? GetFields(type, method) : [];
        if (fields.Count != 2 ||
            fields.Count(IsDepth) != 1 ||
            fields.Count(field => GetBuiltInType(field.Type) == "float4" && !HasAttribute(field.Symbol, "PositionAttribute") && !IsDepth(field)) != 1)
        {
            throw Error(Diagnostics.MainFunctionReturnType, method, "FragmentMain returns the color, which is a Vector4, or a struct with the color and a float that has [Depth], or nothing");
        }

        if (_globalNames.ContainsKey(type))
        {
            throw Error(Diagnostics.StageField, method, $"{type.Name} is also in another struct of a stage");
        }

        _fragmentOutputs.Add(type);
        GetStruct(type);
        return string.Empty;
    }

    private static bool IsDepth((ISymbol Symbol, ITypeSymbol Type) field)
    {
        return HasAttribute(field.Symbol, "DepthAttribute") && GetBuiltInType(field.Type) == "float";
    }

    private void AddFunction(IMethodSymbol method)
    {
        var parameters = method.Parameters.Select(parameter =>
        {
            if (IsTexture(parameter.Type))
            {
                var name = GetLocalName(parameter);
                return $"{GetTextureType(parameter.Type)} {name}, SamplerState {GetSamplerName(name)}";
            }

            if (IsStorageTexture(parameter.Type))
            {
                return $"{StorageTextureType} {GetLocalName(parameter)}";
            }

            if (IsWritableTexture(parameter.Type))
            {
                return $"{WritableTextureType} {GetLocalName(parameter)}";
            }

            if (IsStorageBuffer(parameter.Type))
            {
                return $"{GetBufferType(parameter.Type)} {GetLocalName(parameter)}";
            }

            var modifier = parameter.RefKind switch
            {
                RefKind.Ref => "inout ",
                RefKind.Out => "out ",
                _ => string.Empty
            };
            return $"{modifier}{GetTypeName(parameter.Type, parameter)} {GetLocalName(parameter)}";
        });
        if (!method.IsStatic && IsStruct(method.ContainingType))
        {
            parameters = parameters.Prepend($"{GetTypeName(method.ContainingType, method)} {Self}");
        }

        var signature = $"{GetTypeName(method.ReturnType, method)} {_globalNames[method]}({string.Join(", ", parameters)})";
        // HLSL needs a function before what calls it
        _prototypes.Append(signature).Append(";\n");
        AddFunctionBody(method, signature);
    }

    // Goes through everything a stage calls: for uniforms of the other stage, and for functions that call themselves
    private void CheckUses(
        ShaderStage stage,
        IMethodSymbol method,
        HashSet<ISymbol> callers,
        HashSet<ISymbol> checkedMethods)
    {
        // A function with an error may not have been read
        if (!_uses.TryGetValue(method, out var uses) || !checkedMethods.Add(method))
        {
            return;
        }

        callers.Add(method);
        foreach (var (symbol, location) in uses)
        {
            if (_uniformStages.TryGetValue(symbol, out var uniformStage) && uniformStage != stage)
            {
                throw new ShaderException(Diagnostics.UniformOfOtherStage, location, $"{symbol.Name} has the uniforms of the {uniformStage} stage, and this is used in the {stage} stage");
            }

            if (_resourceStages.TryGetValue(symbol, out var resourceStage) && resourceStage != stage)
            {
                var kind = GetResourceKind(((IParameterSymbol)symbol).Type);
                throw new ShaderException(Diagnostics.ResourceOfOtherStage, location, $"{symbol.Name} is a {kind}, which only the {resourceStage} stage can use, and this is used in the {stage} stage");
            }

            if (_resourceStages.ContainsKey(symbol))
            {
                _usedResources.Add(symbol);
            }

            if (symbol is IMethodSymbol { Name: "Sample" } sample && IsTexture(sample.ContainingType) && stage != ShaderStage.Fragment)
            {
                throw new ShaderException(Diagnostics.FragmentFunction, location, $"only the fragment stage has Sample, and this is used in the {stage} stage: use SampleLevel");
            }

            if (symbol is IMethodSymbol { Name: "Ddx" or "Ddy" or Discard } function && IsLibraryType(function.ContainingType, ShaderClass) && stage != ShaderStage.Fragment)
            {
                throw new ShaderException(Diagnostics.FragmentFunction, location, $"only the fragment stage has {function.Name}, and this is used in the {stage} stage");
            }

            if (symbol is IMethodSymbol calledMethod)
            {
                if (callers.Contains(calledMethod))
                {
                    throw new ShaderException(Diagnostics.Recursion, location, $"{GetDisplayName(calledMethod)} calls itself, which GPUs can't do");
                }

                CheckUses(stage, calledMethod, callers, checkedMethods);
            }
        }

        callers.Remove(method);
    }

    // In the order they're in memory. The fields of properties and of a record struct's parameters have those as their symbol
    private static List<(ISymbol Symbol, ITypeSymbol Type)> GetFields(ITypeSymbol type, ISymbol usedBy)
    {
        if (!IsStruct(type))
        {
            throw Error(Diagnostics.UnsupportedType, usedBy, $"a shader can't use {type.ToDisplayString()}");
        }

        if (type.GetAttributes().Any(attribute => attribute.AttributeClass?.Name == "StructLayoutAttribute" &&
                                                  (attribute.ConstructorArguments.FirstOrDefault().Value is not 0 || attribute.NamedArguments.Length > 0)))
        {
            throw Error(Diagnostics.UnsupportedStruct, type, "a struct in a shader can't have a layout of its own");
        }

        return type.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(field => !field.IsStatic)
            .Select(field => (field.AssociatedSymbol ?? field, field.Type))
            .ToList();
    }

    private static bool IsStruct(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { TypeKind: TypeKind.Struct, IsGenericType: false } && type.Locations.Any(location => location.IsInSource);
    }

    private static int GetSize(ITypeSymbol type)
    {
        return type.Name switch
        {
            "Vector2" or UInt2Struct => 8,
            "Vector3" => 12,
            "Vector4" or UInt4Struct => 16,
            "Matrix4x4" => 64,
            _ => 4
        };
    }

    private static string? GetBuiltInType(ITypeSymbol type)
    {
        return type.SpecialType switch
        {
            SpecialType.System_Single => "float",
            SpecialType.System_Int32 => "int",
            SpecialType.System_UInt32 => "uint",
            SpecialType.System_Boolean => "bool",
            _ => IsVectorOrMatrix(type)
                ? type.Name switch
                {
                    "Vector2" => "float2",
                    "Vector3" => "float3",
                    "Vector4" => "float4",
                    "Matrix4x4" => "float4x4",
                    UInt2Struct => "uint2",
                    UInt4Struct => "uint4",
                    _ => null
                }
                : null
        };
    }

    private static bool IsResource(ITypeSymbol? type)
    {
        return IsTexture(type) || IsStorageTexture(type) || IsWritableTexture(type) || IsStorageBuffer(type);
    }

    private static string GetResourceKind(ITypeSymbol type)
    {
        return IsStorageBuffer(type) ? "storage buffer" : "texture";
    }

    private static bool IsWritable(ITypeSymbol? type)
    {
        return IsWritableTexture(type) || IsWritableStorageBuffer(type);
    }

    private static string GetBufferType(ITypeSymbol type)
    {
        return IsWritableStorageBuffer(type) ? "RWByteAddressBuffer" : "ByteAddressBuffer";
    }

    // One that can be written too
    private static bool IsStorageBuffer(ITypeSymbol? type)
    {
        return IsLibraryType(type, StorageBufferClass) || IsWritableStorageBuffer(type);
    }

    private static bool IsWritableStorageBuffer(ITypeSymbol? type)
    {
        return IsLibraryType(type, WritableStorageBufferClass);
    }

    // One with a sampler
    private static bool IsTexture(ITypeSymbol? type)
    {
        return IsLibraryType(type, TextureClass) || IsTextureArray(type) || IsLibraryType(type, TextureCubeClass);
    }

    private static bool IsTextureArray(ITypeSymbol? type)
    {
        return IsLibraryType(type, TextureArrayClass);
    }

    // The classes have the same names as in HLSL
    private static string GetTextureType(ITypeSymbol type)
    {
        return $"{type.Name}<float4>";
    }

    // One without a sampler, that can only be read
    private static bool IsStorageTexture(ITypeSymbol? type)
    {
        return IsLibraryType(type, StorageTextureClass);
    }

    private static bool IsWritableTexture(ITypeSymbol? type)
    {
        return IsLibraryType(type, WritableTextureClass);
    }

    private static bool IsMatrix(ITypeSymbol? type)
    {
        return IsVectorOrMatrix(type) && type!.Name == "Matrix4x4";
    }

    private static bool IsVectorOrMatrix(ITypeSymbol? type)
    {
        return IsLibraryType(type, UInt2Struct) || IsLibraryType(type, UInt4Struct) || type?.ContainingNamespace?.ToDisplayString() == "System.Numerics";
    }

    private string GetTypeName(ITypeSymbol type, ISymbol usedBy)
    {
        return TryGetTypeName(type) ?? throw Error(GetTypeErrorKind(type), usedBy, GetTypeError(type));
    }

    private static DiagnosticDescriptor GetTypeErrorKind(ITypeSymbol type)
    {
        return IsResource(type) ? Diagnostics.ResourceAsValue : Diagnostics.UnsupportedType;
    }

    private static string GetTypeError(ITypeSymbol type)
    {
        if (IsResource(type))
        {
            return $"a {GetResourceKind(type)} can't be a value: a shader can only use what's in it, or give it to a function";
        }

        return $"a shader can't use {type.ToDisplayString()}" + type.SpecialType switch
        {
            SpecialType.System_Double => ": use float",
            SpecialType.System_Int64 or SpecialType.System_Byte or SpecialType.System_Int16 => ": use int",
            _ => string.Empty
        };
    }

    private string? TryGetTypeName(ITypeSymbol type)
    {
        return type.SpecialType == SpecialType.System_Void ? "void" : GetBuiltInType(type) ?? (IsStruct(type) ? GetStruct(type) : null);
    }

    private string GetStructWithSemantics(ITypeSymbol type, ISymbol usedBy)
    {
        // Stages come before functions, so a struct isn't written yet when it's the first time that it needs them
        if (_structsWithSemantics.Add(type) && _globalNames.ContainsKey(type))
        {
            throw Error(Diagnostics.StageField, usedBy, $"{type.Name} is also in another struct of a stage");
        }

        return GetStruct(type);
    }

    private string GetStruct(ITypeSymbol type)
    {
        if (_globalNames.TryGetValue(type, out var name))
        {
            return name;
        }

        if (!_structsInProgress.Add(type))
        {
            throw Error(Diagnostics.UnsupportedStruct, type, $"{type.Name} has itself in it");
        }

        try
        {
            return AddStruct(type);
        }
        finally
        {
            _structsInProgress.Remove(type);
        }
    }

    private string AddStruct(ITypeSymbol type)
    {
        var hasSemantics = _structsWithSemantics.Contains(type);
        var fields = GetFields(type, type);
        if (fields.Count == 0)
        {
            throw Error(Diagnostics.UnsupportedStruct, type, "a struct in a shader needs fields");
        }

        // First the structs in it, which HLSL needs before this one
        var fieldTypes = fields.Select(field => GetTypeName(field.Type, field.Symbol)).ToList();
        var name = GetGlobalName(type, type.Name);
        _structs.Append($"struct {name}\n{{\n");
        var texCoord = 0;
        for (var i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var semantic = string.Empty;
            var interpolation = string.Empty;
            if (hasSemantics)
            {
                var isPosition = HasAttribute(field.Symbol, "PositionAttribute");
                if (GetBuiltInType(field.Type) is null or "bool" or "float4x4" || (isPosition && fieldTypes[i] != "float4"))
                {
                    throw Error(Diagnostics.StageField, field.Symbol, isPosition ? "[Position] is a Vector4" : "what a stage takes or returns has numbers and vectors in it");
                }

                if (HasAttribute(field.Symbol, "DepthAttribute"))
                {
                    throw Error(Diagnostics.StageField, field.Symbol, "[Depth] is for the struct that FragmentMain returns");
                }

                semantic = isPosition ? " : SV_Position" : $" : TEXCOORD{texCoord++}";
                // Whole numbers can't be mixed between the corners of a triangle
                interpolation = fieldTypes[i] is "int" or "uint" or "uint2" or "uint4" ? "nointerpolation " : string.Empty;
            }

            if (_fragmentOutputs.Contains(type))
            {
                semantic = IsDepth(field) ? " : SV_Depth" : " : SV_Target0";
            }

            _structs.Append($"    {interpolation}{fieldTypes[i]} {GetFieldName(field.Symbol)}{semantic};\n");
        }

        _structs.Append("};\n\n");
        // HLSL has no expression that makes a struct, so there's a function that does
        _structs.Append($"{name} {GetCreatorName(name)}({string.Join(", ", fields.Select((field, i) => $"{fieldTypes[i]} {GetFieldName(field.Symbol)}"))})\n{{\n");
        _structs.Append($"    {name} result;\n");
        foreach (var field in fields)
        {
            _structs.Append($"    result.{GetFieldName(field.Symbol)} = {GetFieldName(field.Symbol)};\n");
        }

        _structs.Append("    return result;\n}\n\n");
        return name;
    }

    // The function that reads a type from a storage buffer. It reads each field from where C# has it: a StructuredBuffer would have padding
    // that C# doesn't, and not the same for each GPU API
    private string GetLoader(
        ITypeSymbol type,
        ISymbol usedBy,
        string bufferType)
    {
        var typeName = GetTypeName(type, usedBy);
        // HLSL has functions with the same name for both types of buffers
        var name = $"Load_{typeName}";
        if (!_storageFunctions.Add($"{name}({bufferType})"))
        {
            return name;
        }

        var code = new StringBuilder($"{typeName} {name}({bufferType} buffer_, uint address)\n{{\n");
        if (GetBuiltInType(type) != null)
        {
            code.Append($"    return {GetLoad(type)};\n");
        }
        else
        {
            var offset = 0;
            code.Append($"    {typeName} result;\n");
            foreach (var field in GetFields(type, usedBy))
            {
                code.Append($"    result.{GetFieldName(field.Symbol)} = {GetLoader(field.Type, field.Symbol, bufferType)}(buffer_, address + {offset}u);\n");
                offset += GetStorageSize(field.Type, field.Symbol);
            }

            code.Append("    return result;\n");
        }

        // After those of its fields, which HLSL needs before this one
        _structs.Append(code).Append("}\n\n");
        return name;
    }

    // The function that writes a type to a storage buffer, as GetLoader's reads it
    private string GetStorer(ITypeSymbol type, ISymbol usedBy)
    {
        var typeName = GetTypeName(type, usedBy);
        var name = $"Store_{typeName}";
        if (!_storageFunctions.Add(name))
        {
            return name;
        }

        var code = new StringBuilder($"void {name}(RWByteAddressBuffer buffer_, uint address, {typeName} value)\n{{\n");
        if (GetBuiltInType(type) != null)
        {
            code.Append(GetStore(type));
        }
        else
        {
            var offset = 0;
            foreach (var field in GetFields(type, usedBy))
            {
                code.Append($"    {GetStorer(field.Type, field.Symbol)}(buffer_, address + {offset}u, value.{GetFieldName(field.Symbol)});\n");
                offset += GetStorageSize(field.Type, field.Symbol);
            }
        }

        _structs.Append(code).Append("}\n\n");
        return name;
    }

    // A function, as HLSL gives a value to both sides of an assignment in another order than C# does for arguments
    private string GetTextureWriter()
    {
        const string name = "Store_Pixel";
        if (_storageFunctions.Add(name))
        {
            _structs.Append($"void {name}({WritableTextureType} texture_, uint2 position, float4 color)\n{{\n    texture_[position] = color;\n}}\n\n");
        }

        return name;
    }

    private static string GetStore(ITypeSymbol type)
    {
        return GetBuiltInType(type) switch
        {
            "uint" or "int" or "float" => "    buffer_.Store(address, asuint(value));\n",
            "float2" or "uint2" => "    buffer_.Store2(address, asuint(value));\n",
            "float3" => "    buffer_.Store3(address, asuint(value));\n",
            "float4" or "uint4" => "    buffer_.Store4(address, asuint(value));\n",
            // .NET has a matrix's rows one after the other in memory
            _ => string.Concat(Enumerable.Range(0, 4).Select(row => $"    buffer_.Store4(address + {row * 16}u, asuint(value[{row}]));\n"))
        };
    }

    private static string GetLoad(ITypeSymbol type)
    {
        return GetBuiltInType(type) switch
        {
            "uint" => "buffer_.Load(address)",
            "int" => "asint(buffer_.Load(address))",
            "uint2" => "buffer_.Load2(address)",
            "uint4" => "buffer_.Load4(address)",
            "float" => "asfloat(buffer_.Load(address))",
            "float2" => "asfloat(buffer_.Load2(address))",
            "float3" => "asfloat(buffer_.Load3(address))",
            "float4" => "asfloat(buffer_.Load4(address))",
            // .NET has a matrix's rows one after the other in memory
            _ => "float4x4(asfloat(buffer_.Load4(address)), asfloat(buffer_.Load4(address + 16u)), asfloat(buffer_.Load4(address + 32u)), asfloat(buffer_.Load4(address + 48u)))"
        };
    }

    // All that can be in one has a size and alignment of 4 bytes or a multiple, so C# has no padding between fields
    private int GetStorageSize(ITypeSymbol type, ISymbol usedBy)
    {
        if (type.SpecialType == SpecialType.System_Boolean)
        {
            throw Error(Diagnostics.StorageType, usedBy, "a bool can't be in a storage buffer: use a uint");
        }

        // It also finds structs without fields, or with themselves in it
        GetTypeName(type, usedBy);
        return GetBuiltInType(type) != null ? GetSize(type) : GetFields(type, usedBy).Sum(field => GetStorageSize(field.Type, field.Symbol));
    }

    private static string GetSamplerName(string textureName)
    {
        return $"{textureName}_Sampler";
    }

    private static string GetCreatorName(string structName)
    {
        return $"Create_{structName}";
    }

    // Two classes can have functions with the same name, and HLSL has no classes to keep them apart
    private string GetGlobalName(ISymbol symbol, string name)
    {
        if (_globalNames.TryGetValue(symbol, out var globalName))
        {
            return globalName;
        }

        globalName = EscapeName(name);
        for (var i = 2; !_usedGlobalNames.Add(globalName); i++)
        {
            globalName = $"{name}_{i}";
        }

        _globalNames.Add(symbol, globalName);
        return globalName;
    }
}
