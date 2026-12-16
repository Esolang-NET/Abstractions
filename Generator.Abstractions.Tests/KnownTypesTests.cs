using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Esolang.Generator.Tests;

public class KnownTypesTests
{
    static Compilation CreateCompilation(string code)
    {
        var assemblies = new[]
        {
            typeof(object).Assembly,
            typeof(System.Threading.Tasks.Task).Assembly,
            typeof(System.Linq.Enumerable).Assembly
        }.ToList();
#if NET472_OR_GREATER
        assemblies.Add(typeof(System.Threading.Tasks.ValueTask).Assembly);
#endif
        var references = assemblies
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .ToList();

        return CSharpCompilation.Create("TestCompilation",
            [CSharpSyntaxTree.ParseText(code)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    [Test]
    public async Task Constructor_ResolvesSpecialTypes()
    {
        var compilation = CreateCompilation("class C {}");
        var knownTypes = new KnownTypes(compilation);

        Assert.NotNull(knownTypes.String);
        await Assert.That(knownTypes.String.SpecialType).IsEqualTo(SpecialType.System_String);
        Assert.NotNull(knownTypes.Byte);
        await Assert.That(knownTypes.Byte.SpecialType).IsEqualTo(SpecialType.System_Byte);
        Assert.NotNull(knownTypes.Int32);
        await Assert.That(knownTypes.Int32.SpecialType).IsEqualTo(SpecialType.System_Int32);
    }

    [Test]
    public async Task IsByte_ChecksCorrectly()
    {
        var compilation = CreateCompilation("class C { byte b; }");
        var knownTypes = new KnownTypes(compilation);
        var byteType = compilation.GetSpecialType(SpecialType.System_Byte);
        var intType = compilation.GetSpecialType(SpecialType.System_Int32);

        await Assert.That(knownTypes.IsByte(byteType)).IsTrue();
        await Assert.That(knownTypes.IsByte(intType)).IsFalse();
        await Assert.That(knownTypes.IsByte(null)).IsFalse();
    }

    [Test]
    public async Task IsInt32_ChecksCorrectly()
    {
        var compilation = CreateCompilation("class C { int i; }");
        var knownTypes = new KnownTypes(compilation);
        var intType = compilation.GetSpecialType(SpecialType.System_Int32);
        var byteType = compilation.GetSpecialType(SpecialType.System_Byte);

        await Assert.That(knownTypes.IsInt32(intType)).IsTrue();
        await Assert.That(knownTypes.IsInt32(byteType)).IsFalse();
        await Assert.That(knownTypes.IsInt32(null)).IsFalse();
    }

    [Test]
    public async Task IsTask_ChecksCorrectly()
    {
        var compilation = CreateCompilation("using System.Threading.Tasks; class C { Task T() => Task.CompletedTask; }");
        var knownTypes = new KnownTypes(compilation);
        var taskType = knownTypes.Task;

        Assert.NotNull(taskType);
        await Assert.That(knownTypes.IsTask(taskType)).IsTrue();
        await Assert.That(knownTypes.IsTask(compilation.GetSpecialType(SpecialType.System_String))).IsFalse();
        await Assert.That(knownTypes.IsTask(null)).IsFalse();
    }

    [Test]
    public async Task IsString_NullableEnabledChecksCorrectly()
    {
        var compilation = CreateCompilation("""
            #nullable enable
            class C { string? s; }
            """);
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var field = classC?.GetMembers("s").OfType<IFieldSymbol>().FirstOrDefault();

        Assert.NotNull(field);
        await Assert.That(knownTypes.IsString(field.Type, isNullable: true)).IsTrue();
        await Assert.That(knownTypes.IsString(field.Type, isNullable: false)).IsFalse();
    }

    [Test]
    public async Task IsString_NullableDisabledChecksCorrectly()
    {
        var compilation = CreateCompilation("""
            #nullable disable
            class C { string s; }
            """);
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var field = classC?.GetMembers("s").OfType<IFieldSymbol>().FirstOrDefault();

        Assert.NotNull(field);
        await Assert.That(knownTypes.IsString(field.Type, isNullable: false)).IsTrue();
        await Assert.That(knownTypes.IsString(field.Type, isNullable: true)).IsFalse();
    }

    [Test]
    public async Task IsTaskT_NullableChecksCorrectly()
    {
        var compilation = CreateCompilation("""
            #nullable enable
            using System.Threading.Tasks;
            class C {
                Task<string> T1() => Task.FromResult("");
                Task<string?> T2() => Task.FromResult<string?>(null);
            }
            """);
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var method1 = classC?.GetMembers("T1").OfType<IMethodSymbol>().FirstOrDefault();
        var method2 = classC?.GetMembers("T2").OfType<IMethodSymbol>().FirstOrDefault();

        Assert.NotNull(method1);
        Assert.NotNull(method2);

        await Assert.That(knownTypes.IsTaskT(method1.ReturnType, isNullable: false)).IsTrue();
        await Assert.That(knownTypes.IsTaskT(method1.ReturnType, isNullable: true)).IsFalse();

        await Assert.That(knownTypes.IsTaskT(method2.ReturnType, isNullable: true)).IsTrue();
        await Assert.That(knownTypes.IsTaskT(method2.ReturnType, isNullable: false)).IsFalse();
    }

    [Test]
    public async Task IsValueTaskT_NullableChecksCorrectly()
    {
        var compilation = CreateCompilation("""
            #nullable enable
            using System.Threading.Tasks;
            class C {
                ValueTask<string> T1() => new ValueTask<string>("");
                ValueTask<string?> T2() => new ValueTask<string?>(null);
            }
            """);
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var method1 = classC?.GetMembers("T1").OfType<IMethodSymbol>().FirstOrDefault();
        var method2 = classC?.GetMembers("T2").OfType<IMethodSymbol>().FirstOrDefault();

        Assert.NotNull(method1);
        Assert.NotNull(method2);

        await Assert.That(knownTypes.IsValueTaskT(method1.ReturnType, isNullable: false)).IsTrue();
        await Assert.That(knownTypes.IsValueTaskT(method1.ReturnType, isNullable: true)).IsFalse();

        await Assert.That(knownTypes.IsValueTaskT(method2.ReturnType, isNullable: true)).IsTrue();
        await Assert.That(knownTypes.IsValueTaskT(method2.ReturnType, isNullable: false)).IsFalse();
    }

    [Test]
    public async Task IsString_NullAndNonString_ChecksCorrectly()
    {
        var compilation = CreateCompilation("#nullable enable\nclass C { string[] a; string? s; }");
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var field = classC?.GetMembers("a").OfType<IFieldSymbol>().FirstOrDefault();

        Assert.NotNull(field);
        await Assert.That(knownTypes.IsString(null)).IsFalse();
        await Assert.That(knownTypes.IsString(field.Type)).IsFalse();
        await Assert.That(knownTypes.IsString(compilation.GetSpecialType(SpecialType.System_Int32))).IsFalse();
        // Without an isNullable argument any string annotation matches.
        await Assert.That(knownTypes.IsString(compilation.GetSpecialType(SpecialType.System_String))).IsTrue();
        var nullableField = classC?.GetMembers("s").OfType<IFieldSymbol>().FirstOrDefault();
        Assert.NotNull(nullableField);
        await Assert.That(knownTypes.IsString(nullableField.Type)).IsTrue();
    }

    [Test]
    public async Task IsTaskT_NullAndNonTask_ChecksCorrectly()
    {
        var compilation = CreateCompilation("using System.Threading.Tasks; class C { Task<string> T() => Task.FromResult(\"\"); ValueTask<string> V() => new ValueTask<string>(\"\"); Task<string?> N() => Task.FromResult<string?>(null); }");
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var method = classC?.GetMembers("T").OfType<IMethodSymbol>().FirstOrDefault();

        var valueTaskMethod = classC?.GetMembers("V").OfType<IMethodSymbol>().FirstOrDefault();

        Assert.NotNull(method);
        Assert.NotNull(valueTaskMethod);
        await Assert.That(knownTypes.IsTaskT(null)).IsFalse();
        await Assert.That(knownTypes.IsTaskT(valueTaskMethod.ReturnType)).IsFalse();
        await Assert.That(knownTypes.IsTaskT(compilation.GetSpecialType(SpecialType.System_Int32))).IsFalse();
        await Assert.That(knownTypes.IsTaskT(method.ReturnType)).IsTrue();
        var nullableMethod = classC?.GetMembers("N").OfType<IMethodSymbol>().FirstOrDefault();
        Assert.NotNull(nullableMethod);
        await Assert.That(knownTypes.IsTaskT(nullableMethod.ReturnType)).IsTrue();
    }

    [Test]
    public async Task IsValueTaskT_NullAndNonValueTask_ChecksCorrectly()
    {
        var compilation = CreateCompilation("using System.Threading.Tasks; class C { ValueTask<string> T() => new ValueTask<string>(\"\"); Task<string> U() => Task.FromResult(\"\"); ValueTask<string?> N() => new ValueTask<string?>(null); }");
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var method = classC?.GetMembers("T").OfType<IMethodSymbol>().FirstOrDefault();

        var taskMethod = classC?.GetMembers("U").OfType<IMethodSymbol>().FirstOrDefault();

        Assert.NotNull(method);
        Assert.NotNull(taskMethod);
        await Assert.That(knownTypes.IsValueTaskT(null)).IsFalse();
        await Assert.That(knownTypes.IsValueTaskT(taskMethod.ReturnType)).IsFalse();
        await Assert.That(knownTypes.IsValueTaskT(compilation.GetSpecialType(SpecialType.System_Int32))).IsFalse();
        await Assert.That(knownTypes.IsValueTaskT(method.ReturnType)).IsTrue();
        var nullableMethod = classC?.GetMembers("N").OfType<IMethodSymbol>().FirstOrDefault();
        Assert.NotNull(nullableMethod);
        await Assert.That(knownTypes.IsValueTaskT(nullableMethod.ReturnType)).IsTrue();
    }

    [Test]
    public async Task IsTaskT_NullableDisabledChecksCorrectly()
    {
        // With nullable annotations disabled the type argument annotation
        // is None rather than NotAnnotated.
        var compilation = CreateCompilation("""
            #nullable disable
            using System.Threading.Tasks;
            class C { Task<string> T() => Task.FromResult(""); }
            """);
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var method = classC?.GetMembers("T").OfType<IMethodSymbol>().FirstOrDefault();

        Assert.NotNull(method);
        await Assert.That(knownTypes.IsTaskT(method.ReturnType, isNullable: false)).IsTrue();
        await Assert.That(knownTypes.IsTaskT(method.ReturnType, isNullable: true)).IsFalse();
    }

    [Test]
    public async Task IsValueTaskT_NullableDisabledChecksCorrectly()
    {
        var compilation = CreateCompilation("""
            #nullable disable
            using System.Threading.Tasks;
            class C { ValueTask<string> T() => new ValueTask<string>(""); }
            """);
        var knownTypes = new KnownTypes(compilation);
        var classC = compilation.GetTypeByMetadataName("C");
        var method = classC?.GetMembers("T").OfType<IMethodSymbol>().FirstOrDefault();

        Assert.NotNull(method);
        await Assert.That(knownTypes.IsValueTaskT(method.ReturnType, isNullable: false)).IsTrue();
        await Assert.That(knownTypes.IsValueTaskT(method.ReturnType, isNullable: true)).IsFalse();
    }

    [Test]
    public async Task IsIEnumerableT_Null_ReturnsFalse()
    {
        var compilation = CreateCompilation("class C {}");
        var knownTypes = new KnownTypes(compilation);

        await Assert.That(knownTypes.IsIEnumerableT(null)).IsFalse();
    }

    [Test]
    public async Task IsLogger_Null_ReturnsFalse()
    {
        var compilation = CreateCompilation("class C {}");
        var knownTypes = new KnownTypes(compilation);

        await Assert.That(knownTypes.IsLogger(null)).IsFalse();
    }

    [Test]
    public async Task IsLogger_WhenLoggerTypesUnresolved_ReturnsFalse()
    {
        // CreateCompilation does not reference the logging abstractions,
        // so both logger symbols stay unresolved.
        var compilation = CreateCompilation("class C {}");
        var knownTypes = new KnownTypes(compilation);

        Assert.Null(knownTypes.ILogger);
        Assert.Null(knownTypes.ILoggerT);
        await Assert.That(knownTypes.IsLogger(compilation.GetSpecialType(SpecialType.System_Int32))).IsFalse();
    }

    [Test]
    public async Task IsLogger_CustomImplementations_ChecksCorrectly()
    {
        var compilation = CreateCompilation("""
            namespace Microsoft.Extensions.Logging
            {
                public interface ILogger {}
                public interface ILogger<T> : ILogger {}
            }
            class GenericLogger : Microsoft.Extensions.Logging.ILogger<string> {}
            class PlainLogger : Microsoft.Extensions.Logging.ILogger {}
            class NotLogger : System.IDisposable { public void Dispose() {} }
            class Empty {}
            class Holder { public Microsoft.Extensions.Logging.ILogger<string> Logger; }
            """);
        var knownTypes = new KnownTypes(compilation);

        Assert.NotNull(knownTypes.ILogger);
        Assert.NotNull(knownTypes.ILoggerT);
        await Assert.That(knownTypes.IsLogger(knownTypes.ILogger)).IsTrue();
        await Assert.That(knownTypes.IsLogger(compilation.GetTypeByMetadataName("GenericLogger"))).IsTrue();
        await Assert.That(knownTypes.IsLogger(compilation.GetTypeByMetadataName("PlainLogger"))).IsTrue();
        await Assert.That(knownTypes.IsLogger(compilation.GetTypeByMetadataName("NotLogger"))).IsFalse();
        await Assert.That(knownTypes.IsLogger(compilation.GetTypeByMetadataName("Empty"))).IsFalse();
        var holder = compilation.GetTypeByMetadataName("Holder");
        var loggerField = holder?.GetMembers("Logger").OfType<IFieldSymbol>().FirstOrDefault();
        Assert.NotNull(loggerField);
        await Assert.That(knownTypes.IsLogger(loggerField.Type)).IsTrue();
        await Assert.That(knownTypes.IsLogger(compilation.GetSpecialType(SpecialType.System_Int32))).IsFalse();
    }

    [Test]
    public async Task GetBestTypeByMetadataName_AmbiguousType_FallsBackToReferencedAssemblies()
    {
        // Two referenced assemblies define the same metadata name, so
        // Compilation.GetTypeByMetadataName cannot pick one and returns
        // null; the fallback returns a referenced assembly's type.
        var dup1 = EmitReference("Dup1", "namespace Dup { public class Thing {} }");
        var dup2 = EmitReference("Dup2", "namespace Dup { public class Thing {} }");
        var compilation = CSharpCompilation.Create("TestCompilation",
            references:
            [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                dup1,
                dup2,
            ],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        Assert.Null(compilation.GetTypeByMetadataName("Dup.Thing"));
        var found = compilation.GetBestTypeByMetadataName("Dup.Thing");
        Assert.NotNull(found);
        // Which duplicate wins depends on referenced-assembly order;
        // either is a valid fallback result.
        await Assert.That(found.ContainingAssembly.Name is "Dup1" or "Dup2").IsTrue();
        Assert.Null(compilation.GetBestTypeByMetadataName("Dup.Missing"));
    }

    static MetadataReference EmitReference(string assemblyName, string code)
    {
        var compilation = CSharpCompilation.Create(assemblyName,
            [CSharpSyntaxTree.ParseText(code)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new System.IO.MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success) throw new System.InvalidOperationException(string.Join("\n", result.Diagnostics));
        return MetadataReference.CreateFromImage(stream.ToArray());
    }
}
