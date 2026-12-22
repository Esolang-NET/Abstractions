using Microsoft.CodeAnalysis;
using static Esolang.Generator.BindingError;

namespace Esolang.Generator;

/// <summary>
/// Provides utility methods for binding method signatures to <see cref="MethodSignatureBinding"/>.
/// </summary>
public static class MethodSignatureBinder
{
    /// <summary>
    /// Binds the specified method symbol to a <see cref="MethodSignatureBinding"/>.
    /// </summary>
    /// <param name="method">The method symbol to bind.</param>
    /// <param name="types">The known types for the compilation.</param>
    /// <returns>The result of the binding.</returns>
    public static MethodSignatureBinding Bind(
        IMethodSymbol method,
        KnownTypes types)
    {
        var returnKind = BindReturnKind(method.ReturnType, types);
        if (returnKind == MethodReturnKind.Invalid)
        {
            return new MethodSignatureBinding(returnKind, MethodInputKind.None, MethodOutputKind.None, "", "", null, null, false, method.Parameters, new UnsupportedReturnType(method.ReturnType, method.Locations.FirstOrDefault()));
        }

        var outputKind = BindDefaultOutputKind(returnKind);
        var inputKind = MethodInputKind.None;
        var inputExpr = "";
        var outputExpr = "";
        string? cancellationTokenName = null;
        string? loggerExpression = null;
        var isLoggerFromParameter = false;
        var unhandledParameters = new List<IParameterSymbol>();

        foreach (var p in method.Parameters)
        {
            if (p.RefKind != RefKind.None)
            {
                return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new InvalidParameterModifier(p, p.Locations.FirstOrDefault()));
            }

            if (types.IsString(p.Type, false))
            {
                if (inputKind != MethodInputKind.None)
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new DuplicateInput(p, inputKind, p.Locations.FirstOrDefault()));

                inputKind = MethodInputKind.String;
                inputExpr = EscapeIdentifier(p.Name);
                continue;
            }

            if (types.IsTextReader(p.Type))
            {
                if (inputKind != MethodInputKind.None)
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new DuplicateInput(p, inputKind, p.Locations.FirstOrDefault()));

                inputKind = MethodInputKind.TextReader;
                inputExpr = EscapeIdentifier(p.Name);
                continue;
            }

            if (types.IsPipeReader(p.Type))
            {
                if (inputKind != MethodInputKind.None)
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new DuplicateInput(p, inputKind, p.Locations.FirstOrDefault()));

                inputKind = MethodInputKind.PipeReader;
                inputExpr = EscapeIdentifier(p.Name);
                continue;
            }

            if (types.IsTextWriter(p.Type))
            {
                if (IsOutputReturning(returnKind))
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new ReturnOutputConflict(p, p.Locations.FirstOrDefault()));

                if (outputKind != MethodOutputKind.None)
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new DuplicateOutput(p, outputKind, p.Locations.FirstOrDefault()));

                outputKind = MethodOutputKind.TextWriter;
                outputExpr = EscapeIdentifier(p.Name);
                continue;
            }

            if (types.IsPipeWriter(p.Type))
            {
                if (IsOutputReturning(returnKind))
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new ReturnOutputConflict(p, p.Locations.FirstOrDefault()));

                if (outputKind != MethodOutputKind.None)
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new DuplicateOutput(p, outputKind, p.Locations.FirstOrDefault()));

                outputKind = MethodOutputKind.PipeWriter;
                outputExpr = EscapeIdentifier(p.Name);
                continue;
            }

            if (types.IsCancellationToken(p.Type))
            {
                if (cancellationTokenName != null)
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new DuplicateCancellationToken(p, p.Locations.FirstOrDefault()));

                cancellationTokenName = EscapeIdentifier(p.Name);
                continue;
            }

            if (types.IsLogger(p.Type))
            {
                if (loggerExpression != null)
                    return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, method.Parameters, new DuplicateLogger(p, p.Locations.FirstOrDefault()));

                loggerExpression = EscapeIdentifier(p.Name);
                isLoggerFromParameter = true;
                continue;
            }

            unhandledParameters.Add(p);
        }

        loggerExpression ??= FindLoggerInContainingType(method, types, out isLoggerFromParameter);

        return new MethodSignatureBinding(returnKind, inputKind, outputKind, inputExpr, outputExpr, cancellationTokenName, loggerExpression, isLoggerFromParameter, unhandledParameters);
    }

    /// <summary>
    /// Binds the return type symbol to a <see cref="MethodReturnKind"/>.
    /// </summary>
    /// <param name="returnType">The return type symbol to bind.</param>
    /// <param name="types">The known types for the compilation.</param>
    /// <returns>The bound return kind, or <see cref="MethodReturnKind.Invalid"/> when unsupported.</returns>
    public static MethodReturnKind BindReturnKind(ITypeSymbol returnType, KnownTypes types)
    {
        if (returnType.SpecialType == SpecialType.System_Void) return MethodReturnKind.Void;
        if (returnType.SpecialType == SpecialType.System_Int32) return MethodReturnKind.Int32;
        if (types.IsString(returnType, false)) return MethodReturnKind.String;
        if (types.IsString(returnType, true)) return MethodReturnKind.NullableString;
        if (types.IsTask(returnType)) return MethodReturnKind.Task;
        if (types.IsTaskInt32(returnType)) return MethodReturnKind.TaskInt32;
        if (types.IsTaskString(returnType, false)) return MethodReturnKind.TaskString;
        if (types.IsTaskString(returnType, true)) return MethodReturnKind.TaskNullableString;
        if (types.IsValueTask(returnType)) return MethodReturnKind.ValueTask;
        if (types.IsValueTaskInt32(returnType)) return MethodReturnKind.ValueTaskInt32;
        if (types.IsValueTaskString(returnType, false)) return MethodReturnKind.ValueTaskString;
        if (types.IsValueTaskString(returnType, true)) return MethodReturnKind.ValueTaskNullableString;
        if (types.IsIEnumerableByte(returnType)) return MethodReturnKind.IEnumerableByte;
        if (types.IsIAsyncEnumerableByte(returnType)) return MethodReturnKind.IAsyncEnumerableByte;

        return MethodReturnKind.Invalid;
    }

    /// <summary>
    /// Gets the default output kind based on the return kind.
    /// </summary>
    static MethodOutputKind BindDefaultOutputKind(MethodReturnKind returnKind) => returnKind switch
    {
        MethodReturnKind.String or MethodReturnKind.NullableString or MethodReturnKind.TaskString or MethodReturnKind.TaskNullableString or MethodReturnKind.ValueTaskString or MethodReturnKind.ValueTaskNullableString => MethodOutputKind.ReturnString,
        MethodReturnKind.IEnumerableByte => MethodOutputKind.ReturnIEnumerable,
        MethodReturnKind.IAsyncEnumerableByte => MethodOutputKind.ReturnIAsyncEnumerable,
        _ => MethodOutputKind.None
    };

    /// <summary>
    /// Gets a value indicating whether the return kind implies output is returned.
    /// </summary>
    static bool IsOutputReturning(MethodReturnKind returnKind) => returnKind switch
    {
        MethodReturnKind.String or MethodReturnKind.NullableString or MethodReturnKind.TaskString or MethodReturnKind.TaskNullableString or MethodReturnKind.ValueTaskString or MethodReturnKind.ValueTaskNullableString or MethodReturnKind.IEnumerableByte or MethodReturnKind.IAsyncEnumerableByte => true,
        _ => false
    };

    /// <summary>
    /// Searches for a logger in the containing type: first fields (including base-type
    /// fields), then primary constructor parameters. Only expressions that are actually
    /// in scope in the target method body are returned, so generated code never
    /// references an out-of-scope or shadowed name: regular constructor parameters are
    /// never in scope in a method body, primary constructor parameters are in scope
    /// only in instance members and not when declared with a ref kind, and
    /// compiler-generated backing fields cannot be referenced by name at all.
    /// </summary>
    /// <param name="method">The target method.</param>
    /// <param name="types">The known types for the compilation.</param>
    /// <param name="isFromParameter">Output: Whether the logger was found in a constructor parameter.</param>
    /// <returns>The expression to access the logger, or <c>null</c> if not found.</returns>
    static string? FindLoggerInContainingType(IMethodSymbol method, KnownTypes types, out bool isFromParameter)
    {
        isFromParameter = false;
        // A default KnownTypes carries no compilation (and no resolved
        // logger types, so nothing could be bound anyway).
        if (types.SourceCompilation is not { } compilation) return null;

        ITypeSymbol? type = method.ContainingType;
        var currentType = type;
        // Names that hide a same-named field or primary constructor
        // parameter from a bare reference in the generated method body:
        // the method's own parameters and type parameters, plus members
        // declared in more-derived types. Base-type member names are
        // added as the search ascends, because they also hide a primary
        // constructor parameter of the same name (CS9179).
        var shadowedNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var parameter in method.Parameters)
        {
            shadowedNames.Add(parameter.Name);
        }
        foreach (var typeParameter in method.TypeParameters)
        {
            shadowedNames.Add(typeParameter.Name);
        }
        // The containing type's own type parameters also hide a same-named
        // base field: a bare reference resolves to the type (CS0119).
        // GetMembers does not return type parameters, so they are added
        // explicitly here.
        if (type is INamedTypeSymbol containingNamedType)
        {
            foreach (var typeParameter in containingNamedType.TypeParameters)
            {
                shadowedNames.Add(typeParameter.Name);
            }
        }
        // Primary constructor parameters are in scope in instance members
        // and hide same-named base fields, except a bindable logger
        // parameter itself, which is a candidate below. They do not hide
        // the containing type's own fields: an own member hides the
        // parameter, so these names only shadow at base-type levels and
        // are kept in a separate set.
        var primaryConstructorShadowNames = new HashSet<string>(StringComparer.Ordinal);
        if (!method.IsStatic && type is INamedTypeSymbol namedContainingType)
        {
            foreach (var constructor in namedContainingType.InstanceConstructors)
            {
                if (!IsPrimaryConstructor(constructor, namedContainingType)) continue;

                foreach (var parameter in constructor.Parameters)
                {
                    if (parameter.RefKind != RefKind.None || !types.IsLogger(parameter.Type))
                    {
                        primaryConstructorShadowNames.Add(parameter.Name);
                    }
                }
            }
        }
        var isBaseType = false;

        while (currentType != null)
        {
            var members = currentType.GetMembers();
            var levelNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in members)
            {
                if (!member.CanBeReferencedByName) continue;

                // A base-type member that is not accessible from the
                // containing type neither is bound nor hides members of
                // further base types.
                if (isBaseType && !IsAccessibleFromDerivedType(member, type!, compilation)) continue;

                // A record logger property does not hide a same-named
                // primary constructor parameter or base field: a bare
                // reference resolves to the property, which is itself a
                // logger. (The synthesized property of a record
                // positional parameter is not implicitly declared, so it
                // cannot be told apart from an explicit property here;
                // both are safe for the same reason.) An instance
                // property still hides the name from a static method,
                // where referencing it would not compile, and so does a
                // write-only property or one whose getter is not
                // accessible from the containing type (CS0154/CS0271).
                if (currentType.IsRecord && member is IPropertySymbol property && types.IsLogger(property.Type) && (!method.IsStatic || property.IsStatic)
                    && GetEffectiveGetter(property) is { } getter && IsAccessibleFromDerivedType(getter, type!, compilation)) continue;

                levelNames.Add(member.Name);
            }

            foreach (var field in members.OfType<IFieldSymbol>())
            {
                // Compiler-generated backing fields (for example of an
                // ILogger auto-property or a record positional parameter)
                // have names that are not valid references.
                if (!field.CanBeReferencedByName) continue;
                if (shadowedNames.Contains(field.Name)) continue;
                if (isBaseType && primaryConstructorShadowNames.Contains(field.Name)) continue;
                if (isBaseType && !IsAccessibleFromDerivedType(field, type!, compilation)) continue;
                if (method.IsStatic && !field.IsStatic) continue;

                if (types.IsLogger(field.Type))
                {
                    return EscapeIdentifier(field.Name);
                }
            }
            shadowedNames.UnionWith(levelNames);
            currentType = currentType.BaseType;
            isBaseType = true;
        }

        // Only primary constructor parameters are in scope in instance
        // members. A regular constructor parameter is never in scope in a
        // method body, a primary constructor parameter cannot be used
        // from a static member, and a ref-kind primary constructor
        // parameter cannot be used in a method body at all (CS9108), so
        // none of those may be bound here.
        if (!method.IsStatic && type is INamedTypeSymbol namedType)
        {
            foreach (var constructor in namedType.InstanceConstructors)
            {
                if (!IsPrimaryConstructor(constructor, namedType)) continue;

                foreach (var parameter in constructor.Parameters)
                {
                    if (parameter.RefKind == RefKind.None && types.IsLogger(parameter.Type) && !shadowedNames.Contains(parameter.Name))
                    {
                        isFromParameter = true;
                        return EscapeIdentifier(parameter.Name);
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the getter that a bare reference to the property would use,
    /// following overrides: an override that declares only a setter
    /// inherits the base getter, which <see cref="IPropertySymbol.GetMethod"/>
    /// does not report.
    /// </summary>
    static IMethodSymbol? GetEffectiveGetter(IPropertySymbol property)
    {
        for (var current = property; current != null; current = current.OverriddenProperty)
        {
            if (current.GetMethod is { } getter) return getter;
        }
        return null;
    }

    /// <summary>
    /// Gets a value indicating whether a base-type member is accessible from
    /// generated code in the derived containing type. This is delegated to
    /// <c>Compilation.IsSymbolAccessibleWithin</c> so that, for example, a
    /// private member of a base type is recognized as accessible when the
    /// containing type is nested inside that base type, which the declared
    /// accessibility alone cannot express.
    /// </summary>
    static bool IsAccessibleFromDerivedType(ISymbol member, ITypeSymbol containingType, Compilation compilation) =>
        compilation.IsSymbolAccessibleWithin(member, containingType);

    /// <summary>
    /// Escapes an identifier for embedding in generated code: a symbol
    /// declared as <c>@event</c> has the name <c>event</c>, which does not
    /// compile as a bare reference. Reserved keywords are escaped, and so
    /// is <c>await</c>, whose bare reference does not compile inside an
    /// async method body. Other contextual keywords are valid bare
    /// identifiers in expression position and are returned unchanged. The
    /// keyword list is spelled out instead of using
    /// <c>Microsoft.CodeAnalysis.CSharp.SyntaxFacts</c> so that this
    /// assembly does not depend on C# syntax types at the consumer's
    /// compiler host.
    /// </summary>
    static string EscapeIdentifier(string name) =>
        Keywords.Contains(name) ? "@" + name : name;

    static readonly HashSet<string> Keywords =
    [
        with(StringComparer.Ordinal),
        "__arglist", "__makeref", "__reftype", "__refvalue",
        "abstract", "as", "await", "base", "bool", "break", "byte", "case",
        "catch", "char", "checked", "class", "const", "continue", "decimal",
        "default", "delegate", "do", "double", "else", "enum", "event",
        "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface",
        "internal", "is", "lock", "long", "namespace", "new", "null",
        "object", "operator", "out", "override", "params", "private",
        "protected", "public", "readonly", "ref", "return", "sbyte",
        "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof",
        "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
        "virtual", "void", "volatile", "while",
    ];

    /// <summary>
    /// Gets a value indicating whether the constructor is a primary constructor,
    /// whose parameters are in scope throughout the type body. There is no public
    /// symbol API for this, so it is determined from the declaring syntax
    /// references: a primary constructor is declared by the type declaration
    /// itself, so its syntax reference spans the whole type declaration, while a
    /// regular constructor spans only its own declaration and an implicit
    /// constructor has no declaring syntax. Comparing spans avoids depending on
    /// C# syntax types, which would tie this assembly to a minimum Roslyn
    /// version at the consumer's compiler host.
    /// </summary>
    static bool IsPrimaryConstructor(IMethodSymbol constructor, INamedTypeSymbol type) =>
        constructor.Parameters.Length > 0 &&
        constructor.DeclaringSyntaxReferences.Any(reference =>
            type.DeclaringSyntaxReferences.Any(typeReference =>
                reference.SyntaxTree == typeReference.SyntaxTree && reference.Span == typeReference.Span));
}
