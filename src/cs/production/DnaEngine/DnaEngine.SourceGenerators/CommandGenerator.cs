// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

/// <summary>
///     Implements <c>ICommandProvider</c> for each <c>partial</c> class with methods or properties that have <c>[DeveloperCommand]</c> or
///     <c>[GameCommand]</c>, without reflection: a command for each, which reads its arguments, calls the method or gets and sets the property,
///     and writes its output. A developer command is added only if <c>Commands.IsEnabledDeveloperCommands</c>, which trimming makes a
///     constant, so that builds without them leave out their code.
/// </summary>
/// <remarks>
///     A class whose base class has commands adds its own after them: the first class with commands declares <c>__AddCommands</c>, which the
///     classes that derive from it override. A sealed class needs none, unless its base class has one.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class CommandGenerator : IIncrementalGenerator
{
    private const string DeveloperCommandAttributeName = "bottlenoselabs.DnaEngine.DeveloperCommandAttribute";
    private const string GameCommandAttributeName = "bottlenoselabs.DnaEngine.GameCommandAttribute";
    private const string Engine = "global::bottlenoselabs.DnaEngine";
    private const string Parser = Engine + ".CommandParser";

    // The names of the generated code's own parameters and variables, which can't be those of the class's members
    private const string Arguments = "__arguments";
    private const string Destination = "__destination";
    private const string CharsWritten = "__charsWritten";
    private const string Value = "__value";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var developerCommands = context.SyntaxProvider.ForAttributeWithMetadataName(
            DeveloperCommandAttributeName,
            static (node, _) => IsMemberDeclaration(node),
            static (attributeContext, cancellationToken) => CreateMember(attributeContext, isDeveloper: true, cancellationToken));
        var gameCommands = context.SyntaxProvider.ForAttributeWithMetadataName(
            GameCommandAttributeName,
            static (node, _) => IsMemberDeclaration(node),
            static (attributeContext, cancellationToken) => CreateMember(attributeContext, isDeveloper: false, cancellationToken));

        // One file for each class, with its commands in the order they're declared
        var providers = developerCommands.Collect()
            .Combine(gameCommands.Collect())
            .SelectMany(static (members, _) => CreateProviders(members.Left.AddRange(members.Right)));

        context.RegisterSourceOutput(providers, static (sourceContext, model) => Emit(sourceContext, model));
    }

    /// <summary>
    ///     Gets a command's name from a member's: in lowercase, with a dash between words, such as <c>hologram-yaw</c> for
    ///     <c>HologramYaw</c>, and <c>io-stream</c> for <c>IOStream</c>.
    /// </summary>
    /// <param name="name">The member's name.</param>
    /// <returns>The command's name.</returns>
    internal static string ToKebabCase(string name)
    {
        var kebabCase = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            var character = name[i];
            if (character == '_')
            {
                AppendDash(kebabCase);
                continue;
            }

            if (i > 0 && char.IsUpper(character))
            {
                // A word starts after a lowercase letter, and an uppercase letter or a digit starts one before a lowercase letter
                var previous = name[i - 1];
                var isNextLowercase = i + 1 < name.Length && char.IsLower(name[i + 1]);
                if (char.IsLower(previous) || ((char.IsUpper(previous) || char.IsDigit(previous)) && isNextLowercase))
                {
                    AppendDash(kebabCase);
                }
            }

            kebabCase.Append(char.ToLowerInvariant(character));
        }

        return kebabCase.ToString().Trim('-');

        static void AppendDash(StringBuilder text)
        {
            if (text.Length > 0 && text[text.Length - 1] != '-')
            {
                text.Append('-');
            }
        }
    }

    private static bool IsMemberDeclaration(SyntaxNode node)
    {
        // Indexers only for their error
        return node is MethodDeclarationSyntax or PropertyDeclarationSyntax or IndexerDeclarationSyntax;
    }

    private static CommandMemberModel? CreateMember(
        GeneratorAttributeSyntaxContext context,
        bool isDeveloper,
        CancellationToken cancellationToken)
    {
        var member = context.TargetSymbol;
        var otherAttributeName = isDeveloper ? GameCommandAttributeName : DeveloperCommandAttributeName;
        var hasBothAttributes = member.GetAttributes().Any(x => IsAttribute(x, otherAttributeName));

        // The developer command reports it, and the game command isn't one
        if (hasBothAttributes && !isDeveloper)
        {
            return null;
        }

        var type = CreateType(member.ContainingType, cancellationToken);
        var location = member.Locations.FirstOrDefault();
        var lineSpan = location?.GetLineSpan() ?? default;
        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticModel>();
        var attribute = context.Attributes[0];
        var settings = CommandSettings.Read(attribute);
        var name = settings.Name ?? ToKebabCase(member.Name);
        var source = string.Empty;
        if (hasBothAttributes)
        {
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.BothCommandAttributes, location, member.Name));
            name = string.Empty;
        }
        else if (!IsValidName(name, out var reason))
        {
            var attributeLocation = attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation() ?? location;
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.InvalidCommandName, attributeLocation, name, reason));
            name = string.Empty;
        }
        else
        {
            var command = new CommandMember(
                name,
                settings,
                settings.Menu ?? member.ContainingType.Name,
                isDeveloper);
            source = member switch
            {
                IMethodSymbol method => CreateMethodSource(method, command, type, diagnostics),
                IPropertySymbol property => CreatePropertySource(property, command, type, diagnostics),
                _ => string.Empty
            };
        }

        return new CommandMemberModel(
            type,
            name,
            isDeveloper,
            lineSpan.Path ?? string.Empty,
            location?.SourceSpan ?? default,
            lineSpan.Span,
            source,
            new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
    }

    private static CommandTypeModel CreateType(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var typeName = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticModel>();
        if (type.TypeKind != TypeKind.Class || type.IsStatic)
        {
            diagnostics.Add(DiagnosticModel.Create(Diagnostics.CommandTypeNotClass, type.Locations.FirstOrDefault(), typeName));
        }

        for (var declaredType = type; declaredType != null; declaredType = declaredType.ContainingType)
        {
            var declaration = TypeDeclarations.FindNotPartial(declaredType, cancellationToken);
            if (declaration != null)
            {
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.CommandTypeNotPartial,
                    declaration.Identifier.GetLocation(),
                    declaredType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
            }
        }

        var hasBaseCommands = false;
        for (var baseType = type.BaseType; baseType != null && !hasBaseCommands; baseType = baseType.BaseType)
        {
            hasBaseCommands = baseType.GetMembers().Any(x => x is IMethodSymbol or IPropertySymbol && HasCommandAttribute(x));
        }

        return new CommandTypeModel(
            TypeDeclarations.HintName(type, "Commands"),
            type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            TypeDeclarations.ContainingTypeDeclarations(type),
            $"partial {TypeDeclarations.Keyword(type)} {typeName}",
            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            typeName,
            type.IsSealed,
            hasBaseCommands,
            new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
    }

    private static string CreateMethodSource(
        IMethodSymbol method,
        CommandMember command,
        CommandTypeModel type,
        ImmutableArray<DiagnosticModel>.Builder diagnostics)
    {
        var errorCount = diagnostics.Count;
        if (method.IsGenericMethod)
        {
            diagnostics.Add(Unsupported(method, "it's generic"));
        }

        if (method.ExplicitInterfaceImplementations.Length > 0)
        {
            diagnostics.Add(Unsupported(method, "it implements an interface's method explicitly, so it has no name of its own"));
        }

        if (IsRefLikeOrPointer(method.ReturnType))
        {
            diagnostics.Add(Unsupported(method, "it returns a ref struct or a pointer, which can't be written as text"));
        }

        // Only the last parameters are optional, as for the command, even with [Optional] before one that isn't
        var optionalStart = method.Parameters.Length;
        while (optionalStart > 0 && method.Parameters[optionalStart - 1].IsOptional)
        {
            optionalStart--;
        }

        var arguments = new List<string>();
        var parameters = new List<string>();
        foreach (var parameter in method.Parameters)
        {
            if (parameter.IsParams || parameter.RefKind is not (RefKind.None or RefKind.In))
            {
                var kind = parameter.IsParams ? "params" : "ref or out";
                diagnostics.Add(Unsupported(method, $"its parameter '{parameter.Name}' is {kind}"));
                continue;
            }

            var name = ToKebabCase(parameter.Name);
            var parameterType = Underlying(parameter.Type);
            var displayType = parameterType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
            var parse = ParseExpression(
                parameterType,
                $"{Arguments}[{arguments.Count}]",
                name,
                displayType,
                command.Settings);
            if (parse == null)
            {
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.UnsupportedCommandParameterType,
                    parameter.Locations.FirstOrDefault(),
                    parameter.Name,
                    parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                continue;
            }

            var isOptional = parameter.Ordinal >= optionalStart;
            arguments.Add(parse);
            parameters.Add(ParameterExpression(
                name,
                displayType,
                parameterType,
                isOptional,
                isOptional ? DefaultValue(parameter, parameterType) : null));
        }

        if (diagnostics.Count > errorCount)
        {
            return string.Empty;
        }

        var target = MemberAccess(method, type);
        return WriteCommand(command, WriteHandler, parameters, writeVariable: null);

        void WriteHandler(CodeWriter writer)
        {
            if (optionalStart == arguments.Count)
            {
                WriteCall(writer, arguments.Count);
                return;
            }

            // Without the optional arguments that aren't given
            writer.Line($"switch ({Arguments}.Length)");
            writer.Line("{");
            writer.Indent();
            for (var count = optionalStart; count <= arguments.Count; count++)
            {
                writer.Line(count < arguments.Count ? $"case {count}:" : "default:");
                writer.Indent();
                WriteCall(writer, count);
                writer.Unindent();
            }

            writer.Unindent();
            writer.Line("}");
        }

        void WriteCall(CodeWriter writer, int count)
        {
            var call = $"{target}({string.Join(", ", arguments.Take(count))})";
            if (method.ReturnsVoid)
            {
                writer.Line(call + ";");
                writer.Line("return string.Empty;");
            }
            else
            {
                writer.Line($"return {Parser}.Format({call});");
            }
        }
    }

    private static string CreatePropertySource(
        IPropertySymbol property,
        CommandMember command,
        CommandTypeModel type,
        ImmutableArray<DiagnosticModel>.Builder diagnostics)
    {
        if (property.IsIndexer)
        {
            diagnostics.Add(Unsupported(property, "it's an indexer, which a command can't give an index"));
            return string.Empty;
        }

        if (property.GetMethod == null)
        {
            diagnostics.Add(Unsupported(property, "it has no getter, so its value can't be shown"));
            return string.Empty;
        }

        if (property.ExplicitInterfaceImplementations.Length > 0)
        {
            diagnostics.Add(Unsupported(property, "it implements an interface's property explicitly, so it has no name of its own"));
            return string.Empty;
        }

        if (IsRefLikeOrPointer(property.Type))
        {
            diagnostics.Add(Unsupported(property, "its type is a ref struct or a pointer, which can't be written as text"));
            return string.Empty;
        }

        // An init-only property can't be set after it's made; a ref one is set through its reference
        var isSettable = property.SetMethod is { IsInitOnly: false } || property.ReturnsByRef;
        var valueType = Underlying(property.Type);
        var displayType = valueType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var parameters = new List<string>();
        string? parse = null;
        if (isSettable)
        {
            parse = ParseExpression(
                valueType,
                $"{Arguments}[0]",
                "value",
                displayType,
                command.Settings);
            if (parse == null)
            {
                diagnostics.Add(DiagnosticModel.Create(
                    Diagnostics.UnsupportedCommandPropertyType,
                    property.Locations.FirstOrDefault(),
                    property.Name,
                    property.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                return string.Empty;
            }

            parameters.Add(ParameterExpression(
                "value",
                displayType,
                valueType,
                isOptional: true,
                defaultValue: null));
        }

        var target = MemberAccess(property, type);
        return WriteCommand(command, WriteHandler, parameters, WriteVariable);

        void WriteHandler(CodeWriter writer)
        {
            if (parse != null)
            {
                writer.Line($"if ({Arguments}.Length > 0)");
                writer.Line("{");
                writer.Indent();
                writer.Line($"{target} = {parse};");
                writer.Unindent();
                writer.Line("}");
                writer.Line();
            }

            writer.Line($"return {Parser}.Format({target});");
        }

        void WriteVariable(CodeWriter writer)
        {
            var isReadOnly = isSettable ? "false" : "true";
            var propertyType = property.Type;
            if (propertyType.SpecialType == SpecialType.System_Boolean)
            {
                writer.Line($"Variable = {Engine}.CommandVariable.Boolean(() => {target}, isReadOnly: {isReadOnly}),");
                return;
            }

            if (propertyType.TypeKind == TypeKind.Enum)
            {
                writer.Line($"Variable = {Engine}.CommandVariable.Choice<{FullName(propertyType)}>(() => {target}, isReadOnly: {isReadOnly}),");
                return;
            }

            var format = $"(global::System.Span<char> {Destination}, out int {CharsWritten}) => {FormatExpression(propertyType, target)}";
            if (!IsNumber(propertyType))
            {
                writer.Line($"Variable = {Engine}.CommandVariable.Text(");
                writer.Indent();
                writer.Line(format + ",");
                writer.Line($"isReadOnly: {isReadOnly}),");
                writer.Unindent();
                return;
            }

            // The arguments of the range and the step that are set
            var settings = command.Settings;
            var arguments = new List<string>
            {
                $"() => double.CreateSaturating({target})",
                format,
                $"isInteger: {(IsInteger(propertyType) ? "true" : "false")}",
                $"isReadOnly: {isReadOnly}"
            };
            AddSetting(arguments, "minimum", settings.Minimum);
            AddSetting(arguments, "maximum", settings.Maximum);
            AddSetting(arguments, "step", settings.Step);
            writer.Line($"Variable = {Engine}.CommandVariable.Number(");
            writer.Indent();
            for (var i = 0; i < arguments.Count; i++)
            {
                writer.Line(arguments[i] + (i < arguments.Count - 1 ? "," : "),"));
            }

            writer.Unindent();
        }

        static void AddSetting(
            List<string> arguments,
            string name,
            double value)
        {
            if (!double.IsNaN(value))
            {
                arguments.Add($"{name}: {DoubleLiteral(value)}");
            }
        }
    }

    private static string WriteCommand(
        CommandMember command,
        Action<CodeWriter> writeHandler,
        List<string> parameters,
        Action<CodeWriter>? writeVariable)
    {
        var writer = new CodeWriter();
        writer.Line($"commands.Add(new {Engine}.Command(");
        writer.Indent();
        writer.Line(Literal(command.Name) + ",");
        writer.Line(Literal(command.Settings.Description) + ",");
        writer.Line($"{Arguments} =>");
        writer.Line("{");
        writer.Indent();
        writeHandler(writer);
        writer.Unindent();
        writer.Line("})");
        writer.Unindent();
        writer.Line("{");
        writer.Indent();
        writer.Line($"Menu = {Literal(command.Menu)},");
        if (command.IsDeveloper)
        {
            writer.Line("IsDeveloper = true,");
        }

        if (parameters.Count > 0)
        {
            writer.Line("Parameters =");
            writer.Line("[");
            writer.Indent();
            foreach (var parameter in parameters)
            {
                writer.Line(parameter + ",");
            }

            writer.Unindent();
            writer.Line("],");
        }

        writeVariable?.Invoke(writer);
        writer.Unindent();
        writer.Line("});");
        return writer.ToString();
    }

    private static ImmutableArray<CommandProviderModel> CreateProviders(ImmutableArray<CommandMemberModel?> members)
    {
        var membersByType = new Dictionary<string, List<CommandMemberModel>>(StringComparer.Ordinal);
        var typeNames = new List<string>();
        foreach (var member in members)
        {
            if (member == null)
            {
                continue;
            }

            var typeName = member.Type.FullyQualifiedTypeName;
            if (!membersByType.TryGetValue(typeName, out var typeMembers))
            {
                typeMembers = [];
                membersByType.Add(typeName, typeMembers);
                typeNames.Add(typeName);
            }

            typeMembers.Add(member);
        }

        var providers = ImmutableArray.CreateBuilder<CommandProviderModel>(typeNames.Count);
        foreach (var typeName in typeNames)
        {
            // In the order they're declared, which is the developer menu's
            var typeMembers = membersByType[typeName];
            typeMembers.Sort(static (x, y) =>
            {
                var comparison = string.CompareOrdinal(x.FilePath, y.FilePath);
                return comparison != 0 ? comparison : x.Span.Start.CompareTo(y.Span.Start);
            });

            var type = typeMembers[0].Type;
            var diagnostics = ImmutableArray.CreateBuilder<DiagnosticModel>();
            diagnostics.AddRange(type.Diagnostics.Items);
            var commands = ImmutableArray.CreateBuilder<CommandSourceModel>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var member in typeMembers)
            {
                diagnostics.AddRange(member.Diagnostics.Items);
                if (member.Name.Length == 0 || member.Source.Length == 0)
                {
                    continue;
                }

                // Names are the same in any case
                if (!names.Add(member.Name))
                {
                    diagnostics.Add(new DiagnosticModel(
                        Diagnostics.DuplicateCommandName.Id,
                        member.FilePath,
                        member.Span,
                        member.LineSpan,
                        new EquatableArray<string>([member.Name, type.Name])));
                    continue;
                }

                commands.Add(new CommandSourceModel(member.Source, member.IsDeveloper));
            }

            providers.Add(new CommandProviderModel(
                type,
                new EquatableArray<CommandSourceModel>(commands.ToImmutable()),
                new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable())));
        }

        return providers.MoveToImmutable();
    }

    private static void Emit(SourceProductionContext context, CommandProviderModel model)
    {
        foreach (var diagnostic in model.Diagnostics)
        {
            context.ReportDiagnostic(diagnostic.ToDiagnostic());
        }

        // A type that can't have commands: adding to it would only add more errors. Commands with errors are left out of one that can.
        var type = model.Type;
        if (type.Diagnostics.Count > 0)
        {
            return;
        }

        const string commandsType = Engine + ".Commands";
        var writer = new CodeWriter();
        writer.Line("// <auto-generated>");
        writer.Line("//     Generated by DNA Engine's CommandGenerator, for [DeveloperCommand] and [GameCommand].");
        writer.Line("// </auto-generated>");
        writer.Line();
        writer.Line("#nullable enable");
        writer.Line();
        if (type.Namespace != null)
        {
            writer.Line($"namespace {type.Namespace};");
            writer.Line();
        }

        foreach (var containingTypeDeclaration in type.ContainingTypeDeclarations)
        {
            writer.Line(containingTypeDeclaration);
            writer.Line("{");
            writer.Indent();
        }

        if (type.HasBaseCommands)
        {
            // Adds to the commands of its base class
            writer.Line(type.TypeDeclaration);
            writer.Line("{");
            writer.Indent();
            WriteAddCommandsDocumentation(writer);
            writer.Line($"protected override void __AddCommands({commandsType} commands)");
            writer.Line("{");
            writer.Indent();
            writer.Line("base.__AddCommands(commands);");
            WriteCommands(writer, model.Commands, isFirst: false);
        }
        else
        {
            writer.Line($"{type.TypeDeclaration} : {Engine}.ICommandProvider");
            writer.Line("{");
            writer.Indent();
            writer.Line($"void {Engine}.ICommandProvider.AddCommands({commandsType} commands)");
            writer.Line("{");
            writer.Indent();
            if (type.IsSealed)
            {
                WriteCommands(writer, model.Commands, isFirst: true);
            }
            else
            {
                // A class that derives from it can add to them
                writer.Line("this.__AddCommands(commands);");
                writer.Unindent();
                writer.Line("}");
                writer.Line();
                WriteAddCommandsDocumentation(writer);
                writer.Line($"protected virtual void __AddCommands({commandsType} commands)");
                writer.Line("{");
                writer.Indent();
                WriteCommands(writer, model.Commands, isFirst: true);
            }
        }

        writer.Unindent();
        writer.Line("}");
        writer.Unindent();
        writer.Line("}");
        foreach (var unused in type.ContainingTypeDeclarations)
        {
            writer.Unindent();
            writer.Line("}");
        }

        context.AddSource(type.HintName, writer.ToString());
    }

    private static void WriteAddCommandsDocumentation(CodeWriter writer)
    {
        writer.Line("/// <summary>");
        writer.Line("///     Adds the commands of the members with [DeveloperCommand] and [GameCommand], after those of the base class.");
        writer.Line("/// </summary>");
        writer.Line("/// <param name=\"commands\">Where to add them.</param>");
        writer.Line("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
    }

    private static void WriteCommands(
        CodeWriter writer,
        EquatableArray<CommandSourceModel> commands,
        bool isFirst)
    {
        foreach (var command in commands)
        {
            if (!isFirst)
            {
                writer.Line();
            }

            isFirst = false;
            if (!command.IsDeveloper)
            {
                writer.Lines(command.Source);
                continue;
            }

            // A constant where trimming knows the feature switch, so builds without developer commands leave out their code
            writer.Line($"if ({Engine}.Commands.IsEnabledDeveloperCommands)");
            writer.Line("{");
            writer.Indent();
            writer.Lines(command.Source);
            writer.Unindent();
            writer.Line("}");
        }
    }

    // How to read an argument of a type, or null if it can't be read
    private static string? ParseExpression(
        ITypeSymbol type,
        string argument,
        string name,
        string displayType,
        CommandSettings settings)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return argument;
        }

        if (type.SpecialType == SpecialType.System_Boolean)
        {
            return $"{Parser}.ParseBoolean({argument}, {Literal(name)})";
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return $"{Parser}.ParseEnum<{FullName(type)}>({argument}, {Literal(name)})";
        }

        // A number in its range, and without a separator of thousands
        if (IsNumber(type))
        {
            return $"{Parser}.ParseNumber<{FullName(type)}>({argument}, {Literal(name)}, {Literal(displayType)}, {DoubleLiteral(settings.Minimum)}, {DoubleLiteral(settings.Maximum)})";
        }

        return ImplementsSelf(type, "System", "ISpanParsable")
            ? $"{Parser}.Parse<{FullName(type)}>({argument}, {Literal(name)}, {Literal(displayType)})"
            : null;
    }

    // How to write a value into the destination, without garbage where its type can
    private static string FormatExpression(ITypeSymbol type, string value)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            var formatValue = FormatExpression(nullable.TypeArguments[0], Value);
            return $"{value} is {{ }} {Value} ? {formatValue} : {Parser}.TryFormat(string.Empty, {Destination}, out {CharsWritten})";
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return $"global::System.Enum.TryFormat({value}, {Destination}, out {CharsWritten})";
        }

        var isFormattable = type.SpecialType is SpecialType.System_Boolean or SpecialType.System_String ||
                            Interfaces(type).Any(x => IsInterface(x, "System", "ISpanFormattable", 0));
        return isFormattable
            ? $"{Parser}.TryFormat({value}, {Destination}, out {CharsWritten})"
            : $"{Parser}.TryFormatObject({value}, {Destination}, out {CharsWritten})";
    }

    private static string ParameterExpression(
        string name,
        string displayType,
        ITypeSymbol type,
        bool isOptional,
        string? defaultValue)
    {
        var properties = new List<string>();
        if (isOptional)
        {
            properties.Add("IsOptional = true");
        }

        if (defaultValue != null)
        {
            properties.Add($"DefaultValue = {Literal(defaultValue)}");
        }

        if (type.SpecialType == SpecialType.System_Boolean)
        {
            properties.Add("Choices = [\"true\", \"false\"]");
        }
        else if (type.TypeKind == TypeKind.Enum)
        {
            properties.Add($"Choices = [.. global::System.Enum.GetNames<{FullName(type)}>()]");
        }

        var parameter = $"new {Engine}.CommandParameter({Literal(name)}, {Literal(displayType)})";
        return properties.Count == 0 ? parameter : $"{parameter} {{ {string.Join(", ", properties)} }}";
    }

    // An optional parameter's default value, as it's typed, or null if it's null or not known
    private static string? DefaultValue(IParameterSymbol parameter, ITypeSymbol type)
    {
        var value = parameter.HasExplicitDefaultValue ? parameter.ExplicitDefaultValue : null;
        if (value == null)
        {
            return null;
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            var field = type.GetMembers()
                .OfType<IFieldSymbol>()
                .FirstOrDefault(x => x.HasConstantValue && Equals(x.ConstantValue, value));
            return field?.Name ?? Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        return value switch
        {
            bool boolean => boolean ? "true" : "false",
            float single => single.ToString("R", CultureInfo.InvariantCulture),
            double number => number.ToString("R", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
    }

    private static string MemberAccess(ISymbol member, CommandTypeModel type)
    {
        var name = TypeDeclarations.EscapeIdentifier(member.Name);
        return member.IsStatic ? $"{type.FullyQualifiedTypeName}.{name}" : $"this.{name}";
    }

    private static DiagnosticModel Unsupported(ISymbol member, string reason)
    {
        return DiagnosticModel.Create(Diagnostics.UnsupportedCommandMember, member.Locations.FirstOrDefault(), member.Name, reason);
    }

    private static bool IsValidName(string name, out string reason)
    {
        if (name.Length == 0)
        {
            reason = "it's empty";
            return false;
        }

        // As Command checks it
        foreach (var character in name)
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character) || character is '"' or '\'')
            {
                reason = "it has a space or a quote, which separate a command's name from its arguments";
                return false;
            }
        }

        if (string.Equals(name, "help", StringComparison.OrdinalIgnoreCase))
        {
            reason = "help is always there, to list the commands";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private static bool HasCommandAttribute(ISymbol member)
    {
        return member.GetAttributes().Any(x => IsAttribute(x, DeveloperCommandAttributeName) || IsAttribute(x, GameCommandAttributeName));
    }

    private static bool IsAttribute(AttributeData attribute, string metadataName)
    {
        return attribute.AttributeClass?.ToDisplayString() == metadataName;
    }

    private static ITypeSymbol Underlying(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;
    }

    private static bool IsRefLikeOrPointer(ITypeSymbol type)
    {
        return type.IsRefLikeType || type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer;
    }

    // A number has a range and a step in the developer menu; a char is one, but it's shown as text
    private static bool IsNumber(ITypeSymbol type)
    {
        return type.SpecialType != SpecialType.System_Char && ImplementsSelf(type, "System.Numerics", "INumberBase");
    }

    private static bool IsInteger(ITypeSymbol type)
    {
        return ImplementsSelf(type, "System.Numerics", "IBinaryInteger");
    }

    // Whether a type implements a generic interface of itself, such as ISpanParsable<float> for float
    private static bool ImplementsSelf(
        ITypeSymbol type,
        string interfaceNamespace,
        string interfaceName)
    {
        return Interfaces(type).Any(x =>
            IsInterface(x, interfaceNamespace, interfaceName, 1) && SymbolEqualityComparer.Default.Equals(x.TypeArguments[0], type));
    }

    // The interfaces of a type, and those of a type parameter's constraints, which Roslyn doesn't count as the type parameter's own
    private static ImmutableArray<INamedTypeSymbol> Interfaces(ITypeSymbol type, int depth = 0)
    {
        if (type is not ITypeParameterSymbol typeParameter)
        {
            return type.AllInterfaces;
        }

        // Constraints that are type parameters can go around in a circle in code with errors
        var interfaces = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var constraintType in typeParameter.ConstraintTypes)
        {
            if (constraintType is INamedTypeSymbol { TypeKind: TypeKind.Interface } constraintInterface)
            {
                interfaces.Add(constraintInterface);
            }

            if (depth < 8)
            {
                interfaces.AddRange(Interfaces(constraintType, depth + 1));
            }
        }

        return interfaces.ToImmutable();
    }

    private static bool IsInterface(
        INamedTypeSymbol type,
        string interfaceNamespace,
        string interfaceName,
        int arity)
    {
        return type.Name == interfaceName && type.Arity == arity && type.ContainingNamespace?.ToDisplayString() == interfaceNamespace;
    }

    private static string FullName(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    }

    private static string Literal(string text)
    {
        return SymbolDisplay.FormatLiteral(text, quote: true);
    }

    private static string DoubleLiteral(double value)
    {
        if (double.IsNaN(value))
        {
            return "double.NaN";
        }

        if (double.IsInfinity(value))
        {
            return value > 0 ? "double.PositiveInfinity" : "double.NegativeInfinity";
        }

        return value.ToString("R", CultureInfo.InvariantCulture) + "d";
    }

    /// <summary>
    ///     What a command's attribute says.
    /// </summary>
    /// <param name="Description">What the command does.</param>
    /// <param name="Name">The command's name, if it's not the member's.</param>
    /// <param name="Menu">The developer menu's page, if it's not the class's.</param>
    /// <param name="Minimum">The smallest a number can be, or NaN.</param>
    /// <param name="Maximum">The largest a number can be, or NaN.</param>
    /// <param name="Step">How much the developer menu changes a number, or NaN.</param>
    private readonly record struct CommandSettings(
        string Description,
        string? Name,
        string? Menu,
        double Minimum,
        double Maximum,
        double Step)
    {
        public static CommandSettings Read(AttributeData attribute)
        {
            var description = attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string : null;
            string? name = null;
            string? menu = null;
            var minimum = double.NaN;
            var maximum = double.NaN;
            var step = double.NaN;
            foreach (var argument in attribute.NamedArguments)
            {
                var value = argument.Value.Value;
                switch (argument.Key)
                {
                    case "Name":
                        name = value as string;
                        break;
                    case "Menu":
                        menu = value as string;
                        break;
                    case "Minimum":
                        minimum = value is double minimumValue ? minimumValue : double.NaN;
                        break;
                    case "Maximum":
                        maximum = value is double maximumValue ? maximumValue : double.NaN;
                        break;
                    case "Step":
                        step = value is double stepValue ? stepValue : double.NaN;
                        break;
                    default:
                        break;
                }
            }

            return new CommandSettings(
                description ?? string.Empty,
                name,
                menu,
                minimum,
                maximum,
                step);
        }
    }

    /// <summary>
    ///     A command that a member is.
    /// </summary>
    /// <param name="Name">Its name.</param>
    /// <param name="Settings">What its attribute says.</param>
    /// <param name="Menu">The developer menu's page that it's on.</param>
    /// <param name="IsDeveloper">Whether it's a developer command.</param>
    private sealed record CommandMember(
        string Name,
        CommandSettings Settings,
        string Menu,
        bool IsDeveloper);

    /// <summary>
    ///     Writes code, in lines, with four spaces for each indentation.
    /// </summary>
    private sealed class CodeWriter
    {
        private readonly StringBuilder _text = new();
        private int _indentation;

        public void Indent()
        {
            _indentation++;
        }

        public void Unindent()
        {
            _indentation--;
        }

        public void Line(string line = "")
        {
            if (line.Length > 0)
            {
                _text.Append(' ', _indentation * 4).Append(line);
            }

            _text.Append('\n');
        }

        // Code that's written already, each of its lines indented
        public void Lines(string code)
        {
            foreach (var line in code.TrimEnd('\n').Split('\n'))
            {
                Line(line);
            }
        }

        public override string ToString()
        {
            return _text.ToString();
        }
    }
}
