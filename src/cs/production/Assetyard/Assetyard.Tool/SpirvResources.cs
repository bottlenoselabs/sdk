// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Reads from SPIR-V what SDL_shadercross doesn't say: how large a shader's uniform buffers are, and how many slots it needs for its
///     textures and storage buffers when it doesn't use all of them. The numbers are from the SPIR-V
///     specification: https://registry.khronos.org/SPIR-V/specs/unified1/SPIRV.html.
/// </summary>
internal sealed class SpirvResources
{
    private const int HeaderLength = 5;
    private const uint UniformConstantStorageClass = 0;
    private const uint UniformStorageClass = 2;
    private const uint StorageBufferStorageClass = 12;

    // Each instruction that says what a type, constant or variable is, by the identifier it gives it
    private readonly Dictionary<uint, uint[]> _instructions = [];
    private readonly List<uint> _uniformVariables = [];
    private readonly List<uint> _constantVariables = [];
    private readonly List<uint> _storageVariables = [];
    private readonly HashSet<uint> _usedVariables = [];
    private readonly Dictionary<(uint Target, Decoration Decoration), uint> _decorations = [];
    private readonly Dictionary<(uint Struct, uint Member, Decoration Decoration), uint> _memberDecorations = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="SpirvResources" /> class.
    /// </summary>
    /// <param name="spirv">The shader's code.</param>
    /// <param name="onlyUsed">Whether to leave out what the shader declares, but doesn't use.</param>
    public SpirvResources(byte[] spirv, bool onlyUsed)
    {
        ReadOnlySpan<uint> words = MemoryMarshal.Cast<byte, uint>(spirv);
        for (var i = HeaderLength; i < words.Length;)
        {
            var length = (int)(words[i] >> 16);
            if (length == 0)
            {
                throw new InvalidDataException("The SPIR-V is damaged.");
            }

            Add((Operation)(words[i] & 0xFFFF), words.Slice(i, length));
            i += length;
        }

        if (onlyUsed)
        {
            foreach (var variables in new[] { _uniformVariables, _constantVariables, _storageVariables })
            {
                variables.RemoveAll(variable => !_usedVariables.Contains(variable));
            }
        }
    }

    private enum Operation
    {
        TypeInt = 21,
        TypeFloat = 22,
        TypeVector = 23,
        TypeMatrix = 24,
        TypeImage = 25,
        TypeSampler = 26,
        TypeArray = 28,
        TypeStruct = 30,
        TypePointer = 32,
        Constant = 43,
        FunctionCall = 57,
        Variable = 59,
        ImageTexelPointer = 60,
        Load = 61,
        Store = 62,
        AccessChain = 65,
        InBoundsAccessChain = 66,
        ArrayLength = 68,
        Decorate = 71,
        MemberDecorate = 72
    }

    private enum Decoration
    {
        Block = 2,
        BufferBlock = 3,
        RowMajor = 4,
        ArrayStride = 6,
        MatrixStride = 7,
        Binding = 33,
        DescriptorSet = 34,
        Offset = 35
    }

    /// <summary>
    ///     Gets the size in bytes of what's in each uniform buffer, by its slot: up to the end of its last field, without padding after it.
    ///     It's 0 for a slot that the shader doesn't have.
    /// </summary>
    /// <param name="space">The HLSL space of the stage's uniform buffers. The SPIR-V can also have those of the shader's other stages.</param>
    public int[] GetUniformSizes(uint space)
    {
        var sizes = new List<int>();
        foreach (var variable in _uniformVariables)
        {
            // [opcode, pointer type, identifier, storage class], then the pointer's [opcode, identifier, storage class, type]
            var type = _instructions[_instructions[variable][1]][3];
            // Storage buffers can have the same storage class, but aren't a Block then
            if (!_decorations.ContainsKey((type, Decoration.Block)) ||
                _decorations[(variable, Decoration.DescriptorSet)] != space)
            {
                continue;
            }

            var slot = (int)_decorations[(variable, Decoration.Binding)];
            while (sizes.Count <= slot)
            {
                sizes.Add(0);
            }

            sizes[slot] = (int)GetStructSize(type);
        }

        return [.. sizes];
    }

    /// <summary>
    ///     Gets how many slots a shader needs for its textures with a sampler: up to the last one that it uses. SDL_shadercross only counts
    ///     those that it uses, and those after one that it doesn't would have no slot then.
    /// </summary>
    /// <param name="space">The HLSL space of the stage's textures and samplers.</param>
    public uint GetSamplerSlotCount(uint space)
    {
        return GetRegisterCount(space, Operation.TypeSampler);
    }

    /// <summary>
    ///     Gets how many registers a shader needs for its textures, with or without a sampler: up to the last one that it uses.
    /// </summary>
    /// <param name="space">The HLSL space of the textures.</param>
    public uint GetTextureRegisterCount(uint space)
    {
        return GetRegisterCount(space, Operation.TypeImage);
    }

    /// <summary>
    ///     Gets how many registers a shader needs for its textures and storage buffers together, up to the last storage buffer that it uses:
    ///     they share their numbers, and the storage buffers are last. It's 0 without storage buffers.
    /// </summary>
    /// <param name="space">The HLSL space of the stage's textures and storage buffers.</param>
    public uint GetStorageBufferRegisterCount(uint space)
    {
        // Older SPIR-V has them with the uniform buffers, as a BufferBlock
        return _uniformVariables
            .Where(variable => _decorations.ContainsKey((_instructions[_instructions[variable][1]][3], Decoration.BufferBlock)))
            .Concat(_storageVariables)
            .Where(variable => _decorations[(variable, Decoration.DescriptorSet)] == space)
            .Select(variable => _decorations[(variable, Decoration.Binding)] + 1)
            .DefaultIfEmpty()
            .Max();
    }

    private uint GetRegisterCount(uint space, Operation kind)
    {
        var count = 0u;
        foreach (var variable in _constantVariables)
        {
            var type = _instructions[_instructions[variable][1]][3];
            if (_instructions.TryGetValue(type, out var words) &&
                (Operation)(words[0] & 0xFFFF) == kind &&
                _decorations[(variable, Decoration.DescriptorSet)] == space)
            {
                count = Math.Max(count, _decorations[(variable, Decoration.Binding)] + 1);
            }
        }

        return count;
    }

    private void Add(Operation operation, ReadOnlySpan<uint> words)
    {
        switch (operation)
        {
            case Operation.TypeInt or Operation.TypeFloat or Operation.TypeVector or Operation.TypeMatrix or Operation.TypeImage or Operation.TypeSampler or
                Operation.TypeArray or Operation.TypeStruct or Operation.TypePointer:
                _instructions[words[1]] = words.ToArray();
                break;

            // Their type comes before their identifier
            case Operation.Constant:
                _instructions[words[2]] = words.ToArray();
                break;

            case Operation.Variable when words[3] == UniformStorageClass:
                _instructions[words[2]] = words.ToArray();
                _uniformVariables.Add(words[2]);
                break;

            case Operation.Variable when words[3] == UniformConstantStorageClass:
                _instructions[words[2]] = words.ToArray();
                _constantVariables.Add(words[2]);
                break;

            case Operation.Variable when words[3] == StorageBufferStorageClass:
                _storageVariables.Add(words[2]);
                break;

            // Only these take a variable: the others take what they give
            case Operation.Store:
                _usedVariables.Add(words[1]);
                break;

            case Operation.ImageTexelPointer or Operation.Load or Operation.AccessChain or Operation.InBoundsAccessChain or Operation.ArrayLength:
                _usedVariables.Add(words[3]);
                break;

            case Operation.FunctionCall:
                _usedVariables.UnionWith(words[4..].ToArray());
                break;

            case Operation.Decorate:
                _decorations[(words[1], (Decoration)words[2])] = words.Length > 3 ? words[3] : 0;
                break;

            case Operation.MemberDecorate:
                _memberDecorations[(words[1], words[2], (Decoration)words[3])] = words.Length > 4 ? words[4] : 0;
                break;
        }
    }

    private uint GetStructSize(uint type)
    {
        var members = _instructions[type].AsSpan(2);
        var size = 0u;
        for (var i = 0u; i < members.Length; i++)
        {
            size = Math.Max(size, _memberDecorations[(type, i, Decoration.Offset)] + GetSize(members[(int)i], type, i));
        }

        return size;
    }

    // Matrices are laid out by the struct they're in, also when they're in an array
    private uint GetSize(
        uint type,
        uint parent,
        uint member)
    {
        var words = _instructions[type];
        switch ((Operation)(words[0] & 0xFFFF))
        {
            case Operation.TypeInt or Operation.TypeFloat:
                return words[2] / 8;

            case Operation.TypeVector:
                return GetSize(words[2], parent, member) * words[3];

            case Operation.TypeMatrix:
                var columnCount = words[3];
                var column = _instructions[words[2]];
                var rowCount = column[3];
                var isRowMajor = _memberDecorations.ContainsKey((parent, member, Decoration.RowMajor));
                var (lineCount, lineLength) = isRowMajor ? (rowCount, columnCount) : (columnCount, rowCount);
                var stride = _memberDecorations[(parent, member, Decoration.MatrixStride)];
                return ((lineCount - 1) * stride) + (lineLength * GetSize(column[2], parent, member));

            case Operation.TypeArray:
                var count = _instructions[words[3]][3];
                return ((count - 1) * _decorations[(type, Decoration.ArrayStride)]) + GetSize(words[2], parent, member);

            case Operation.TypeStruct:
                return GetStructSize(type);

            default:
                throw new InvalidDataException("A uniform buffer has a field of an unknown type.");
        }
    }
}
