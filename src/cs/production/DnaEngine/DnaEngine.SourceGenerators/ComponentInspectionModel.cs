// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal sealed record ComponentInspectionModel(
    string TypeName,
    EquatableArray<ComponentMemberModel> Members);

internal enum ComponentMemberKind
{
    Edited,

    Narrowed,

    Enum,

    Unknown
}

internal sealed record ComponentMemberModel(
    string Name,
    string TypeName,
    ComponentMemberKind Kind,
    string EditedTypeName,
    bool IsWritable,
    EquatableArray<string> EnumNames,
    EquatableArray<string> EnumValues);
