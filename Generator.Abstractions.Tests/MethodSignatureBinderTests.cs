using Basic.Reference.Assemblies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Esolang.Generator.Tests;

public class MethodSignatureBinderTests
{
    readonly Compilation baseCompilation = default!;

    public MethodSignatureBinderTests()
    {
        IEnumerable<PortableExecutableReference> references =
#if NET10_0_OR_GREATER
            Net100.References.All;
#elif NET9_0_OR_GREATER
            Net90.References.All;
#elif NET472_OR_GREATER
            Net472.References.All;
#else
            throw new InvalidOperationException("Unsupported target framework for generator tests.");
#endif

        var referenceList = references.ToList();
        var extraTypes = new[] {
            typeof(System.IO.Pipelines.PipeReader),
            typeof(Microsoft.Extensions.Logging.ILogger),
#if NET472_OR_GREATER
            typeof(ValueTask),
            typeof(IAsyncEnumerable<>)
#endif
        };

        foreach (var type in extraTypes)
        {
            var location = type.Assembly.Location;
            if (!string.IsNullOrWhiteSpace(location) && !referenceList.Any(r => Path.GetFileName(r.FilePath) == Path.GetFileName(location)))
            {
                referenceList.Add(MetadataReference.CreateFromFile(location));
            }
        }

        baseCompilation = CSharpCompilation.Create("generatortest",
            references: referenceList,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    (IMethodSymbol, Compilation) GetMethodAndCompilation(string code, string methodName, CancellationToken CancellationToken)
    {
        var tree = CSharpSyntaxTree.ParseText("#nullable enable\n" + code, cancellationToken: CancellationToken);
        var compilation = baseCompilation.AddSyntaxTrees(tree);
        var classC = compilation.GetTypeByMetadataName("C");
        Assert.NotNull(classC, "Failed to get symbol for class C");
        var methodSymbol = classC.GetMembers(methodName).OfType<IMethodSymbol>().FirstOrDefault();
        Assert.NotNull(methodSymbol, $"Failed to get symbol for method {methodName}");
        return (methodSymbol, compilation);
    }

    [Test]
    public async Task Bind_VoidMethod_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("class C { void M() {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.ReturnKind).IsEqualTo(MethodReturnKind.Void).Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_TaskMethod_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.Threading.Tasks; class C { Task M() => Task.CompletedTask; }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        await Assert.That(knownTypes.Task).IsNotNull().Because($"KnownTypes.Task is null");

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.ReturnKind).IsEqualTo(MethodReturnKind.Task).Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_ValueTaskMethod_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.Threading.Tasks; class C { ValueTask M() => default; }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.ReturnKind).IsEqualTo(MethodReturnKind.ValueTask).Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_TaskTMethod_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.Threading.Tasks; class C { Task<int> M() => Task.FromResult(0); }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.ReturnKind).IsEqualTo(MethodReturnKind.TaskInt32).Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_ValueTaskTMethod_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.Threading.Tasks; class C { ValueTask<int> M() => default; }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.ReturnKind).IsEqualTo(MethodReturnKind.ValueTaskInt32).Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_StringInput_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("class C { void M(string s) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.InputKind).IsEqualTo(MethodInputKind.String).Because($"binding: {binding}");
        await Assert.That(binding.InputExpression).IsEqualTo("s").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_TextReaderInput_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO; class C { void M(TextReader r) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.InputKind).IsEqualTo(MethodInputKind.TextReader).Because($"binding: {binding}");
        await Assert.That(binding.InputExpression).IsEqualTo("r").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_TextWriterOutput_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO; class C { void M(TextWriter w) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.OutputKind).IsEqualTo(MethodOutputKind.TextWriter).Because($"binding: {binding}");
        await Assert.That(binding.OutputExpression).IsEqualTo("w").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInField_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                ILogger _logger;
                C(ILogger logger) => _logger = logger;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInBaseClass_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger _logger; }
            class C : B { void M() {} }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInPrimaryConstructorParameter_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C(ILogger logger) {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInRecordPrimaryConstructorParameter_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record C(ILogger logger) {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInRegularConstructorParameter_IsNotFound(CancellationToken CancellationToken)
    {
        // A regular constructor parameter is not in scope in a method body,
        // so binding it would emit an out-of-scope reference (CS0103).
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                C(ILogger logger) { }
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_StaticMethodWithPrimaryConstructorLoggerParameter_IsNotFound(CancellationToken CancellationToken)
    {
        // A primary constructor parameter cannot be used from a static member (CS9105).
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C(ILogger logger) {
                static void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerAutoPropertyBackingField_IsNotFound(CancellationToken CancellationToken)
    {
        // The compiler-generated backing field of an ILogger auto-property
        // cannot be referenced by name, so it must not be bound.
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                public ILogger Logger { get; }
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInStructPrimaryConstructorParameter_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            struct C(ILogger logger) {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_DerivedNonLoggerFieldShadowsBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger _logger; }
            class C : B {
                int _logger;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_DerivedInstanceFieldShadowsBaseStaticLoggerFieldForStaticMethod_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected static ILogger _logger; }
            class C : B {
                int _logger;
                static void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_BaseNonLoggerFieldShadowsPrimaryConstructorLoggerParameter_IsNotFound(CancellationToken CancellationToken)
    {
        // A base-type member shadows a primary constructor parameter (CS9179).
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected int logger; }
            class C(ILogger logger) : B {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    [Arguments("public")]
    [Arguments("protected internal")]
    [Arguments("internal")]
    [Arguments("private protected")]
    public async Task Bind_AccessibleLoggerFieldInBaseClass_ReturnsValidBinding(string accessibility, CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation(
            "using Microsoft.Extensions.Logging; class B { " + accessibility + " ILogger _logger; } class C : B { void M() {} }",
            "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
    }

    [Test]
    [Arguments("internal", false, false)]
    [Arguments("private protected", false, false)]
    [Arguments("protected internal", false, true)]
    [Arguments("internal", true, true)]
    [Arguments("private protected", true, true)]
    public async Task Bind_LoggerFieldInBaseClassInAnotherAssembly_AccessibilityIsRespected(string accessibility, bool internalsVisible, bool expectedFound, CancellationToken CancellationToken)
    {
        var baseTree = CSharpSyntaxTree.ParseText(
            "using Microsoft.Extensions.Logging; "
            + (internalsVisible ? "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"generatortest\")] " : "")
            + "public class B { " + accessibility + " ILogger _logger; }",
            cancellationToken: CancellationToken);
        var baseAssembly = CSharpCompilation.Create("BaseAssembly",
            [baseTree],
            baseCompilation.References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var emitResult = baseAssembly.Emit(stream, cancellationToken: CancellationToken);
        await Assert.That(emitResult.Success).IsTrue();

        var tree = CSharpSyntaxTree.ParseText("class C : B { void M() {} }", cancellationToken: CancellationToken);
        var compilation = baseCompilation
            .AddReferences(MetadataReference.CreateFromImage(stream.ToArray()))
            .AddSyntaxTrees(tree);
        var classC = compilation.GetTypeByMetadataName("C");
        Assert.NotNull(classC, "Failed to get symbol for class C");
        var method = classC.GetMembers("M").OfType<IMethodSymbol>().First();
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        if (expectedFound)
        {
            await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
        }
        else
        {
            await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        }
    }

    [Test]
    public async Task Bind_RefKindPrimaryConstructorLoggerParameter_IsNotFound(CancellationToken CancellationToken)
    {
        // A ref-kind primary constructor parameter cannot be used in a
        // method body (CS9108).
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C(in ILogger logger) {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_DerivedPropertyShadowsBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger _logger; }
            class C : B {
                int _logger => 0;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_DerivedMethodShadowsBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger _logger; }
            class C : B {
                void _logger() {}
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_MethodParameterShadowsLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                ILogger _logger;
                void M(int _logger) {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_MethodTypeParameterShadowsLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                ILogger _logger;
                void M<_logger>() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PropertyShadowsPrimaryConstructorLoggerParameter_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C(ILogger logger) {
                int logger => 0;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_RecordNonLoggerPositionalPropertyShadowsBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record B { protected ILogger _logger; }
            record C(int _logger) : B {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_StaticMethodInRecordWithPositionalLogger_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record C(ILogger logger) {
                static void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInRecordStructPrimaryConstructorParameter_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record struct C(ILogger logger) {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInPartialClassPrimaryConstructorParameter_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            partial class C(ILogger logger) {}
            partial class C {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PrivateFieldInMiddleClassDoesNotShadowGrandBaseLoggerField_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class A { protected ILogger _logger; }
            class B : A { private int _logger; }
            class C : B {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_RegularConstructorLoggerParameterWithEmptyPrimaryConstructor_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C() {
                C(ILogger logger) : this() {}
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_BaseLoggerFieldTakesPriorityOverPrimaryConstructorLoggerParameter(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger _logger; }
            class C(ILogger logger) : B {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_NonLoggerPrimaryConstructorParameterShadowsBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger _logger; }
            class C(int _logger) : B {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_RefKindPrimaryConstructorLoggerParameterShadowsBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger _logger; }
            class C(in ILogger _logger) : B {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_LoggerInPartialClassPrimaryConstructorParameterAcrossSyntaxTrees_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var methodTree = CSharpSyntaxTree.ParseText("""
            partial class C {
                void M() {}
            }
            """, cancellationToken: CancellationToken);
        var constructorTree = CSharpSyntaxTree.ParseText("""
            using Microsoft.Extensions.Logging;
            partial class C(ILogger logger) {}
            """, cancellationToken: CancellationToken);
        var compilation = baseCompilation.AddSyntaxTrees(methodTree, constructorTree);
        var classC = compilation.GetTypeByMetadataName("C");
        Assert.NotNull(classC, "Failed to get symbol for class C");
        var method = classC.GetMembers("M").OfType<IMethodSymbol>().First();
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_CancellationToken_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.Threading; class C { void M(CancellationToken ct) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.CancellationTokenName).IsEqualTo("ct").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_UnhandledParameters_AddedToUnhandledList(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("class C { void M(int i, string s) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.UnhandledParameters).Count().IsEqualTo(1).Because($"binding: {binding}");
        await Assert.That(binding.UnhandledParameters[0].Name).IsEqualTo("i").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_Integrated_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.Extensions.Logging;
            class C {
                ILogger _logger;
                C(ILogger logger) { _logger = logger; }
                Task<int> M(string input, CancellationToken ct) => Task.FromResult(0);
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);

        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.ReturnKind).IsEqualTo(MethodReturnKind.TaskInt32);
        await Assert.That(binding.InputKind).IsEqualTo(MethodInputKind.String);
        await Assert.That(binding.InputExpression).IsEqualTo("input");
        await Assert.That(binding.CancellationTokenName).IsEqualTo("ct");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse();
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger");
    }

    [Test]
    public async Task Bind_InvalidReturnKind_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("class C { float M() => 0.0f; }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.UnsupportedReturnType); // invalidReturnTypeErrorId
    }

    [Test]
    public async Task Bind_PipeReaderInput_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO.Pipelines; class C { void M(PipeReader r) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue();
        await Assert.That(binding.InputKind).IsEqualTo(MethodInputKind.PipeReader);
        await Assert.That(binding.InputExpression).IsEqualTo("r");
    }

    [Test]
    public async Task Bind_PipeWriterOutput_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO.Pipelines; class C { void M(PipeWriter w) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue();
        await Assert.That(binding.OutputKind).IsEqualTo(MethodOutputKind.PipeWriter);
        await Assert.That(binding.OutputExpression).IsEqualTo("w");
    }

    [Test]
    public async Task Bind_RefParameter_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("class C { void M(ref string s) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.InvalidParameterModifier); // invalidParameterErrorId
    }

    [Test]
    public async Task Bind_DuplicateStringInput_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("class C { void M(string s1, string s2) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.DuplicateInput); // DuplicateParameterErrorId
    }

    [Test]
    public async Task Bind_DuplicateTextReaderInput_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO; class C { void M(TextReader r1, TextReader r2) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.DuplicateInput); // DuplicateParameterErrorId
    }

    [Test]
    public async Task Bind_DuplicateTextWriterOutput_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO; class C { void M(TextWriter w1, TextWriter w2) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.DuplicateOutput); // DuplicateParameterErrorId
    }

    [Test]
    public async Task Bind_ReturnOutputConflict_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO; class C { string M(TextWriter w) => \"\"; }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.ReturnOutputConflict); // ReturnOutputConflictErrorId
    }

    [Test]
    public async Task Bind_DuplicateLoggerParameter_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                void M(ILogger l1, ILogger l2) {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.DuplicateLogger); // DuplicateParameterErrorId
    }

    [Test]
    public async Task Bind_LoggerInField_CanBeReferencedByName_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                public ILogger loggerField;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue();
        await Assert.That(binding.IsLoggerFromParameter).IsFalse();
        await Assert.That(binding.LoggerExpression).IsEqualTo("loggerField");
    }

    [Test]
    public async Task Bind_DuplicatePipeReaderInput_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO.Pipelines; class C { void M(PipeReader r1, PipeReader r2) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.DuplicateInput);
    }

    [Test]
    public async Task Bind_DuplicatePipeWriterOutput_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO.Pipelines; class C { void M(PipeWriter w1, PipeWriter w2) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.DuplicateOutput);
    }

    [Test]
    public async Task Bind_PipeWriterReturnOutputConflict_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.IO.Pipelines; class C { string M(PipeWriter w) => \"\"; }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.ReturnOutputConflict);
    }

    [Test]
    public async Task Bind_DuplicateCancellationToken_ReturnsInvalidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("using System.Threading; class C { void M(CancellationToken ct1, CancellationToken ct2) {} }", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsFalse();
        await Assert.That(binding.Error!.Kind).IsEqualTo(BindingErrorKind.DuplicateCancellationToken);
    }

    [Test]
    [Arguments("class C { int M() => 0; }", MethodReturnKind.Int32, MethodOutputKind.None)]
    [Arguments("class C { string M() => \"\"; }", MethodReturnKind.String, MethodOutputKind.ReturnString)]
    [Arguments("class C { string? M() => null; }", MethodReturnKind.NullableString, MethodOutputKind.ReturnString)]
    [Arguments("using System.Threading.Tasks; class C { Task<string> M() => Task.FromResult(\"\"); }", MethodReturnKind.TaskString, MethodOutputKind.ReturnString)]
    [Arguments("using System.Threading.Tasks; class C { Task<string?> M() => Task.FromResult<string?>(null); }", MethodReturnKind.TaskNullableString, MethodOutputKind.ReturnString)]
    [Arguments("using System.Threading.Tasks; class C { ValueTask<string> M() => new(\"\"); }", MethodReturnKind.ValueTaskString, MethodOutputKind.ReturnString)]
    [Arguments("using System.Threading.Tasks; class C { ValueTask<string?> M() => new((string?)null); }", MethodReturnKind.ValueTaskNullableString, MethodOutputKind.ReturnString)]
    [Arguments("using System.Collections.Generic; class C { IEnumerable<byte> M() => []; }", MethodReturnKind.IEnumerableByte, MethodOutputKind.ReturnIEnumerable)]
    [Arguments("using System.Collections.Generic; class C { IAsyncEnumerable<byte> M() => null!; }", MethodReturnKind.IAsyncEnumerableByte, MethodOutputKind.ReturnIAsyncEnumerable)]
    public async Task Bind_ReturnKind_ReturnsValidBinding(string code, MethodReturnKind returnKind, MethodOutputKind outputKind, CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation(code, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.ReturnKind).IsEqualTo(returnKind).Because($"binding: {binding}");
        await Assert.That(binding.OutputKind).IsEqualTo(outputKind).Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PrivateLoggerFieldInBaseClass_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { ILogger _logger; }
            class C : B { void M() {} }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue();
        await Assert.That(binding.LoggerExpression).IsNull();
        await Assert.That(binding.IsLoggerFromParameter).IsFalse();
    }

    [Test]
    public async Task Bind_NonLoggerFieldShadowsConstructorLoggerParameter_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C(ILogger logger) {
                int logger;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue();
        await Assert.That(binding.LoggerExpression).IsNull();
        await Assert.That(binding.IsLoggerFromParameter).IsFalse();
    }

    [Test]
    public async Task Bind_NonLoggerConstructorParameter_LoggerIsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            class C(int value) {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue();
        await Assert.That(binding.LoggerExpression).IsNull();
        await Assert.That(binding.IsLoggerFromParameter).IsFalse();
    }

    [Test]
    public async Task Bind_StaticMethodWithInstanceLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                ILogger _logger;
                static void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue();
        await Assert.That(binding.LoggerExpression).IsNull();
    }

    [Test]
    public async Task Bind_StaticMethodWithStaticLoggerField_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                static ILogger _logger;
                static void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue();
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse();
    }

    async Task AssertGeneratedCodeCompiles(string code, CancellationToken CancellationToken)
    {
        var tree = CSharpSyntaxTree.ParseText("#nullable enable\n" + code, cancellationToken: CancellationToken);
        var compilation = baseCompilation.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics(CancellationToken)
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        await Assert.That(errors.Count).IsEqualTo(0).Because(string.Join("\n", errors));
    }

    [Test]
    public async Task Bind_KeywordLoggerField_ReturnsEscapedExpression(CancellationToken CancellationToken)
    {
        // A field declared as @event has the symbol name "event"; embedding
        // that bare name in generated code does not compile, so the binder
        // must return the escaped identifier.
        var code = """
            using Microsoft.Extensions.Logging;
            partial class C {
                ILogger @event;
                void M() {}
            }
            """;
        var (method, compilation) = GetMethodAndCompilation(code, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("@event").Because($"binding: {binding}");
        await AssertGeneratedCodeCompiles(
            code + "\npartial class C { Microsoft.Extensions.Logging.ILogger Impl() => " + binding.LoggerExpression + "; }",
            CancellationToken);
    }

    [Test]
    public async Task Bind_KeywordLoggerFieldInBaseClass_ReturnsEscapedExpression(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger @event; }
            class C : B { void M() {} }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("@event").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_KeywordPrimaryConstructorLoggerParameter_ReturnsEscapedExpression(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C(ILogger @event) {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("@event").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_KeywordRecordPositionalLoggerParameter_ReturnsEscapedExpression(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record C(ILogger @event) {
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("@event").Because($"binding: {binding}");
    }

    [Test]
    [Arguments("class C { void M(string @event) {} }", MethodInputKind.String)]
    [Arguments("using System.IO; class C { void M(TextReader @event) {} }", MethodInputKind.TextReader)]
    [Arguments("using System.IO.Pipelines; class C { void M(PipeReader @event) {} }", MethodInputKind.PipeReader)]
    public async Task Bind_KeywordInputParameter_ReturnsEscapedExpression(string code, MethodInputKind inputKind, CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation(code, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.InputKind).IsEqualTo(inputKind).Because($"binding: {binding}");
        await Assert.That(binding.InputExpression).IsEqualTo("@event").Because($"binding: {binding}");
    }

    [Test]
    [Arguments("using System.IO; class C { void M(TextWriter @event) {} }", MethodOutputKind.TextWriter)]
    [Arguments("using System.IO.Pipelines; class C { void M(PipeWriter @event) {} }", MethodOutputKind.PipeWriter)]
    public async Task Bind_KeywordOutputParameter_ReturnsEscapedExpression(string code, MethodOutputKind outputKind, CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation(code, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.OutputKind).IsEqualTo(outputKind).Because($"binding: {binding}");
        await Assert.That(binding.OutputExpression).IsEqualTo("@event").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_KeywordMethodParameters_ReturnEscapedExpressions(CancellationToken CancellationToken)
    {
        var code = """
            using System.IO;
            using System.Threading;
            using Microsoft.Extensions.Logging;
            partial class C {
                void M(string @namespace, TextWriter @event, CancellationToken @lock, ILogger @void) {}
            }
            """;
        var (method, compilation) = GetMethodAndCompilation(code, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.InputExpression).IsEqualTo("@namespace").Because($"binding: {binding}");
        await Assert.That(binding.OutputExpression).IsEqualTo("@event").Because($"binding: {binding}");
        await Assert.That(binding.CancellationTokenName).IsEqualTo("@lock").Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("@void").Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
        await AssertGeneratedCodeCompiles(
            code + "\npartial class C { void Impl(string @namespace, System.IO.TextWriter @event, System.Threading.CancellationToken @lock, Microsoft.Extensions.Logging.ILogger @void) { var input = "
            + binding.InputExpression + "; var output = " + binding.OutputExpression + "; "
            + binding.CancellationTokenName + ".ThrowIfCancellationRequested(); var logger = " + binding.LoggerExpression + "; } }",
            CancellationToken);
    }

    [Test]
    public async Task Bind_AwaitLoggerField_ReturnsEscapedExpression(CancellationToken CancellationToken)
    {
        // await is only a contextual keyword, but a bare reference does not
        // compile inside an async method body (CS1525), and the generated
        // method may be async, so it is escaped like a reserved keyword.
        var code = """
            using System.Threading.Tasks;
            using Microsoft.Extensions.Logging;
            partial class C {
                ILogger @await;
                async Task M() { await Task.Yield(); }
            }
            """;
        var (method, compilation) = GetMethodAndCompilation(code, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("@await").Because($"binding: {binding}");
        await AssertGeneratedCodeCompiles(
            code + "\npartial class C { async System.Threading.Tasks.Task Impl() { await System.Threading.Tasks.Task.Yield(); var logger = " + binding.LoggerExpression + "; } }",
            CancellationToken);
    }

    [Test]
    public async Task Bind_ContextualKeywordLoggerField_ReturnsBareExpression(CancellationToken CancellationToken)
    {
        // Contextual keywords other than await are valid bare identifiers in
        // expression position, so they are returned unchanged.
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                ILogger @record;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("record").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_KeywordParameterShadowsKeywordLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                ILogger @event;
                void M(int @event) {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    (IMethodSymbol, Compilation) GetNestedMethodAndCompilation(string code, string metadataName, string methodName, CancellationToken CancellationToken)
    {
        var tree = CSharpSyntaxTree.ParseText("#nullable enable\n" + code, cancellationToken: CancellationToken);
        var compilation = baseCompilation.AddSyntaxTrees(tree);
        var type = compilation.GetTypeByMetadataName(metadataName);
        Assert.NotNull(type, $"Failed to get symbol for type {metadataName}");
        var methodSymbol = type.GetMembers(methodName).OfType<IMethodSymbol>().FirstOrDefault();
        Assert.NotNull(methodSymbol, $"Failed to get symbol for method {methodName}");
        return (methodSymbol, compilation);
    }

    [Test]
    public async Task Bind_PrivateLoggerFieldInEnclosingBaseClass_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        // A type nested in its base type can access the base type's private
        // members, so the private logger field is in scope in the method.
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B {
                private ILogger _logger;
                public class C : B { void M() {} }
            }
            """, "B+C", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PrivateLoggerFieldInEnclosingGrandBaseClass_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class A {
                private ILogger _logger;
                public class B : A {
                    public class C : B { void M() {} }
                }
            }
            """, "A+B+C", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PrivateFieldInEnclosingMiddleClassShadowsGrandBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        // The middle class's private field is accessible from the nested
        // derived class, so it hides the grand-base logger field; binding
        // the logger would emit a reference to the int field.
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class A { protected ILogger _logger; }
            class B : A {
                private int _logger;
                public class C : B { void M() {} }
            }
            """, "B+C", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_DefaultKnownTypes_DoesNotThrowAndFindsNoLogger(CancellationToken CancellationToken)
    {
        // A default KnownTypes carries no compilation or resolved types;
        // binding must still complete (with no logger found) instead of
        // dereferencing the missing compilation.
        var (method, _) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger _logger; }
            class C : B { void M() {} }
            """, "M", CancellationToken);

        var binding = MethodSignatureBinder.Bind(method, default);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_ContainingTypeTypeParameterShadowsBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        // A bare reference to T resolves to the type parameter, not the
        // base field (CS0119), so the field must not be bound.
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger T; }
            class C<T> : B { void M() {} }
            """, "C`1", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_BaseRecordWriteOnlyLoggerPropertyShadowsGrandBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        // The write-only property hides the grand-base field, but a bare
        // reference to it does not compile (CS0154).
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record A { protected ILogger logger; }
            record B : A { public ILogger logger { set {} } }
            record C : B { void M() {} }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_DerivedRecordWriteOnlyLoggerPropertyShadowsBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record B { protected ILogger logger; }
            record C : B {
                public ILogger logger { set {} }
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_BaseRecordPrivateGetLoggerPropertyShadowsGrandBaseLoggerField_IsNotFound(CancellationToken CancellationToken)
    {
        // The property hides the grand-base field, but its getter is not
        // accessible from the derived record (CS0271).
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record A { protected ILogger logger; }
            record B : A { public ILogger logger { private get; set; } }
            record C : B { void M() {} }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_BaseRecordReadableLoggerProperty_DoesNotShadowGrandBaseLoggerField(CancellationToken CancellationToken)
    {
        // A bare reference resolves to the readable logger property, so
        // returning the name is correct even though the field it was
        // found through is hidden by the property.
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record A { protected ILogger logger; }
            record B : A { public ILogger logger { get; set; } }
            record C : B { void M() {} }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PrivateFieldInEnclosingBaseClassShadowsPrimaryConstructorLoggerParameter_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B {
                private int logger;
                public class C(ILogger logger) : B { void M() {} }
            }
            """, "B+C", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PrivateStaticLoggerFieldInEnclosingBaseClass_StaticMethod_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B {
                private static ILogger _logger;
                public class C : B { static void M() {} }
            }
            """, "B+C", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PrivateInstanceLoggerFieldInEnclosingBaseClass_StaticMethod_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B {
                private ILogger _logger;
                public class C : B { static void M() {} }
            }
            """, "B+C", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_PrivateLoggerFieldInSiblingNestedBaseClass_IsNotFound(CancellationToken CancellationToken)
    {
        // The derived class is nested in Outer, not in B, so B's private
        // field is not accessible from it.
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class Outer {
                class B { private ILogger _logger; }
                class C : B { void M() {} }
            }
            """, "Outer+C", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_UndocumentedKeywordLoggerField_ReturnsEscapedExpression(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                ILogger @__arglist;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("@__arglist").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_AwaitLoggerParameter_ReturnsEscapedExpression(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C {
                void M(ILogger @await) {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("@await").Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsTrue().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_OwnLoggerFieldSameNameAsNonLoggerPrimaryConstructorParameter_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        // The type's own field hides the primary constructor parameter, so
        // a bare reference resolves to the field.
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C(int logger) {
                ILogger logger;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_OwnLoggerFieldSameNameAsRefKindPrimaryConstructorLoggerParameter_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C(in ILogger _logger) {
                ILogger _logger;
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_BaseLoggerFieldSameNameAsPrimaryConstructorLoggerParameter_ReturnsFieldBinding(CancellationToken CancellationToken)
    {
        // A bare reference resolves to the base field (the parameter is
        // shadowed, CS9179 warning in the user's declaration), so the
        // field binding is the correct one.
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected ILogger logger; }
            class C(ILogger logger) : B { void M() {} }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_BaseStaticLoggerFieldSameNameAsPrimaryConstructorParameter_StaticMethod_ReturnsValidBinding(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class B { protected static ILogger _logger; }
            class C(int _logger) : B { static void M() {} }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("_logger").Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_ContainingTypeTypeParameterShadowsPrimaryConstructorLoggerParameter_IsNotFound(CancellationToken CancellationToken)
    {
        var (method, compilation) = GetNestedMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            class C<T>(ILogger T) { void M() {} }
            """, "C`1", "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsNull().Because($"binding: {binding}");
        await Assert.That(binding.IsLoggerFromParameter).IsFalse().Because($"binding: {binding}");
    }

    [Test]
    public async Task Bind_RecordSetOnlyOverrideLoggerProperty_DoesNotShadowGrandBaseLoggerField(CancellationToken CancellationToken)
    {
        // The override inherits the base getter, so the property is
        // readable and a bare reference resolves to it.
        var (method, compilation) = GetMethodAndCompilation("""
            using Microsoft.Extensions.Logging;
            record A { protected ILogger logger; }
            record B : A { public virtual ILogger logger { get; set; } }
            record C : B {
                public override ILogger logger { set { base.logger = value; } }
                void M() {}
            }
            """, "M", CancellationToken);
        var knownTypes = new KnownTypes(compilation);

        var binding = MethodSignatureBinder.Bind(method, knownTypes);
        await Assert.That(binding.IsValid).IsTrue().Because($"binding: {binding}");
        await Assert.That(binding.LoggerExpression).IsEqualTo("logger").Because($"binding: {binding}");
    }
}
