// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;

namespace bottlenoselabs.Sdk.Game.Analyzers;

internal static class GameCodeDescriptors
{
    private const string Category = "bottlenoselabs.Sdk.Game";
    private const string HelpLink = "https://github.com/bottlenoselabs/sdk/blob/main/docs/reference.md#game-code-rules";

    public static readonly DiagnosticDescriptor Class = Create(
        "BLGAME0001",
        "Games don't declare classes",
        "'{0}' is a class, which the garbage collector keeps: make it a struct, a ref struct or a static class");

    public static readonly DiagnosticDescriptor Object = Create(
        "BLGAME0002",
        "Games don't use object or dynamic",
        "'{0}' is on the garbage collector's heap, and boxes values: use a struct or a generic type parameter");

    public static readonly DiagnosticDescriptor String = Create(
        "BLGAME0003",
        "Games don't use C# strings",
        "{0} is a C# string, which the garbage collector keeps: use UTF-8, such as \"text\"u8, Name or a MemoryAllocatedString");

    public static readonly DiagnosticDescriptor Array = Create(
        "BLGAME0004",
        "Games don't use arrays",
        "{0} is an array, which the garbage collector keeps: use Span<T>, an [InlineArray] struct or memory from an allocator");

    public static readonly DiagnosticDescriptor Collection = Create(
        "BLGAME0005",
        "Games don't use the garbage collector's collections",
        "'{0}' is on the garbage collector's heap: use Span<T> with memory from an allocator");

    public static readonly DiagnosticDescriptor Linq = Create(
        "BLGAME0006",
        "Games don't use LINQ",
        "'{0}' is LINQ, which allocates enumerators and delegates: use a loop");

    public static readonly DiagnosticDescriptor Delegate = Create(
        "BLGAME0007",
        "Games don't use delegates or lambdas",
        "{0} is a delegate, which the garbage collector keeps: use a function pointer, delegate*, to a static method");

    public static readonly DiagnosticDescriptor Boxing = Create(
        "BLGAME0008",
        "Games don't box values",
        "Converting '{0}' to '{1}' boxes it on the garbage collector's heap: use a generic type parameter");

    public static readonly DiagnosticDescriptor StateMachine = Create(
        "BLGAME0009",
        "Games don't use async or iterators",
        "{0} makes a state machine on the garbage collector's heap: use jobs, or a struct enumerator");

    public static readonly DiagnosticDescriptor Throw = Create(
        "BLGAME0010",
        "Games don't throw exceptions",
        "Throwing allocates an exception: return a Result or an ErrorCode, or call Checks.Fail for misuse");

    public static readonly DiagnosticDescriptor New = Create(
        "BLGAME0011",
        "Games don't create objects on the garbage collector's heap",
        "'new {0}' allocates on the garbage collector's heap: use a struct, or memory from an allocator");

    public static readonly DiagnosticDescriptor LargeCopy = Create(
        "BLGAME0012",
        "Games don't copy large structs",
        "This copies '{0}', which is {1} bytes, more than the {2} that fit in registers: use ref, in or ref readonly, or mark it [AllowCopy]");

    private static DiagnosticDescriptor Create(
        string id,
        string title,
        string message)
    {
        return new DiagnosticDescriptor(id, title, message, Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: HelpLink);
    }
}
