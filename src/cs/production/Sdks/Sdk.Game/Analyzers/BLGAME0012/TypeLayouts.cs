// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;

namespace bottlenoselabs.Sdk.Game.Analyzers.BLGAME0012;

internal static class TypeLayouts
{
    private const int PointerSize = 8;
    private const int MaximumDepth = 16;
    private const int ExplicitLayoutKind = 2;

    public static bool TryGet(ITypeSymbol type, out TypeLayout layout)
    {
        return TryGet(type, 0, out layout);
    }

    private static bool TryGet(
        ITypeSymbol type,
        int depth,
        out TypeLayout layout)
    {
        layout = default;
        if (depth > MaximumDepth || type.TypeKind == TypeKind.TypeParameter || type.TypeKind == TypeKind.Error)
        {
            return false;
        }

        if (type.IsReferenceType || type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
        {
            layout = new TypeLayout(PointerSize, PointerSize);
            return true;
        }

        if (type is INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying })
        {
            var isKnown = TryGet(underlying, depth + 1, out var enumLayout);
            layout = enumLayout;
            return isKnown;
        }

        if (TryGetSpecial(type.SpecialType, out layout) || TryGetKnown(type, out layout))
        {
            return true;
        }

        return type is INamedTypeSymbol { IsValueType: true } named && TryGetStruct(named, depth, out layout);
    }

    private static bool TryGetSpecial(SpecialType type, out TypeLayout layout)
    {
        layout = type switch
        {
            SpecialType.System_Boolean or SpecialType.System_Byte or SpecialType.System_SByte => Plain(1),
            SpecialType.System_Char or SpecialType.System_Int16 or SpecialType.System_UInt16 => Plain(2),
            SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Single => Plain(4),
            SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_IntPtr or SpecialType.System_UIntPtr or SpecialType.System_Double => Plain(8),
            SpecialType.System_Decimal => new TypeLayout(16, 8),
            _ => default
        };
        return layout.Size > 0;
    }

    private static bool TryGetKnown(ITypeSymbol type, out TypeLayout layout)
    {
        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        var name = type.MetadataName;
        layout = (space, name) switch
        {
            ("System", "Span`1" or "ReadOnlySpan`1") => new TypeLayout(16, 8),
            ("System", "Guid") => new TypeLayout(16, 4),
            ("System", "DateTime" or "TimeSpan") => Plain(8),
            ("System", "DateTimeOffset") => new TypeLayout(16, 8),
            ("System", "Int128" or "UInt128") => new TypeLayout(16, 16),
            ("System", "Half") => Plain(2),
            ("System.Runtime.Intrinsics", "Vector64`1") => new TypeLayout(8, 8),
            ("System.Runtime.Intrinsics", "Vector128`1") => new TypeLayout(16, 16),
            ("System.Runtime.Intrinsics", "Vector256`1") => new TypeLayout(32, 32),
            ("System.Runtime.Intrinsics", "Vector512`1") => new TypeLayout(64, 64),
            _ => default
        };
        return layout.Size > 0;
    }

    private static bool TryGetStruct(
        INamedTypeSymbol type,
        int depth,
        out TypeLayout layout)
    {
        layout = default;
        var (isExplicit, pack, minimumSize) = GetStructLayout(type);
        var inlineLength = GetInlineArrayLength(type);
        var offset = 0;
        var end = 0;
        var alignment = 1;
        foreach (var member in type.GetMembers())
        {
            if (member is not IFieldSymbol { IsStatic: false, IsConst: false } field)
            {
                continue;
            }

            if (!type.Locations.IsEmpty && !type.Locations[0].IsInSource && field.Name is "_dummyPrimitive" or "_dummy")
            {
                return false;
            }

            if (!TryGetField(field, depth, out var fieldLayout))
            {
                return false;
            }

            if (inlineLength > 0)
            {
                fieldLayout = fieldLayout with { Size = fieldLayout.Size * inlineLength };
            }

            var fieldAlignment = pack > 0 ? Math.Min(fieldLayout.Alignment, pack) : fieldLayout.Alignment;
            var start = isExplicit ? GetFieldOffset(field) : AlignUp(offset, fieldAlignment);
            offset = start + fieldLayout.Size;
            end = Math.Max(end, offset);
            alignment = Math.Max(alignment, fieldAlignment);
        }

        var size = Math.Max(Math.Max(AlignUp(end, alignment), 1), minimumSize);
        layout = new TypeLayout(size, alignment);
        return true;
    }

    private static bool TryGetField(
        IFieldSymbol field,
        int depth,
        out TypeLayout layout)
    {
        if (!field.IsFixedSizeBuffer)
        {
            return TryGet(field.Type, depth + 1, out layout);
        }

        layout = default;
        if (field.Type is not IPointerTypeSymbol pointer || !TryGet(pointer.PointedAtType, depth + 1, out var elementLayout))
        {
            return false;
        }

        layout = elementLayout with { Size = elementLayout.Size * field.FixedSize };
        return true;
    }

    private static (bool IsExplicit, int Pack, int Size) GetStructLayout(INamedTypeSymbol type)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != "System.Runtime.InteropServices.StructLayoutAttribute")
            {
                continue;
            }

            var isExplicit = attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is int kind && kind == ExplicitLayoutKind;
            var pack = 0;
            var size = 0;
            foreach (var argument in attribute.NamedArguments)
            {
                if (argument.Key == "Pack" && argument.Value.Value is int packValue)
                {
                    pack = packValue;
                }
                else if (argument.Key == "Size" && argument.Value.Value is int sizeValue)
                {
                    size = sizeValue;
                }
            }

            return (isExplicit, pack, size);
        }

        return (false, 0, 0);
    }

    private static int GetInlineArrayLength(INamedTypeSymbol type)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.InlineArrayAttribute" &&
                attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is int length)
            {
                return length;
            }
        }

        return 0;
    }

    private static int GetFieldOffset(IFieldSymbol field)
    {
        foreach (var attribute in field.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == "System.Runtime.InteropServices.FieldOffsetAttribute" &&
                attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is int offset)
            {
                return offset;
            }
        }

        return 0;
    }

    private static int AlignUp(int value, int alignment)
    {
        return (value + alignment - 1) / alignment * alignment;
    }

    private static TypeLayout Plain(int size)
    {
        return new TypeLayout(size, size);
    }
}
