using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

using VerifyCS = Moq.AutoMocker.Generators.Tests.CSharpSourceGeneratorVerifier<Moq.AutoMocker.Generators.FakeTimeProviderExtensionSourceGenerator>;

namespace Moq.AutoMocker.Generators.Tests;

[TestClass]
public class FakeTimeProviderGeneratorTests
{
    [TestMethod]
    public async Task WhenTimeProviderIsUnavailable_NoGenerationOccurs()
    {
        var references = await ReferenceAssemblies.NetStandard.NetStandard20
            .ResolveAsync(LanguageNames.CSharp, TestContext.CancellationToken);
        Assert.IsEmpty(Generate(references, "").GeneratedTrees);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("true")]
    public void WhenTestingPackageIsReferenced_GeneratesCompilableFakeExtensions(string? enabled)
    {
        var result = Generate(RuntimeReferences(referenceTestingPackage: true), """
            using Moq.AutoMock;
            using Microsoft.Extensions.Time.Testing;
            public class Consumer
            {
                public void Configure(AutoMocker mocker)
                {
                    System.Func<AutoMocker, AutoMocker> configure = AutoMockerFakeTimeProviderExtensions.WithFakeTimeProvider;
                    AutoMocker first = configure(mocker);
                    AutoMocker second = mocker.WithFakeTimeProvider(System.DateTimeOffset.UtcNow);
                    AutoMocker fluent = mocker.WithSystemTimeProvider().WithFakeTimeProvider();
                    FakeTimeProvider fake = mocker.Get<FakeTimeProvider>();
                }
            }
            """, enabled);

        Assert.HasCount(2, result.GeneratedTrees);
        Assert.IsTrue(result.GeneratedTrees.Any(tree => tree.FilePath.EndsWith("AutoMockerFakeTimeProviderExtensions.g.cs", StringComparison.Ordinal)));
        Assert.IsTrue(result.GeneratedTrees.Any(tree => tree.FilePath.EndsWith("AutoMockerTimeProviderExtensions.g.cs", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void WhenTestingPackageIsNotReferenced_OnlySystemExtensionIsGenerated()
    {
        var result = Generate(RuntimeReferences(referenceTestingPackage: false), Consumer);

        Assert.HasCount(1, result.GeneratedTrees);
        Assert.IsTrue(result.GeneratedTrees.Single().FilePath.EndsWith("AutoMockerTimeProviderExtensions.g.cs", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhenFakeGeneratorIsDisabled_OnlySystemExtensionIsGenerated(bool referenceTestingPackage)
    {
        var result = Generate(RuntimeReferences(referenceTestingPackage), "", "false");

        Assert.HasCount(1, result.GeneratedTrees);
        Assert.IsTrue(result.GeneratedTrees.Single().FilePath.EndsWith("AutoMockerTimeProviderExtensions.g.cs", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task WhenBackportIsReferenced_OnlySystemExtensionIsGenerated()
    {
        var references = await ReferenceAssemblies.NetStandard.NetStandard20
            .AddPackages(ImmutableArray.Create(new PackageIdentity("Microsoft.Bcl.TimeProvider", "8.0.1")))
            .ResolveAsync(LanguageNames.CSharp, TestContext.CancellationToken);

        var result = Generate(references, LegacyAutoMocker + Consumer);

        Assert.HasCount(1, result.GeneratedTrees);
        Assert.IsTrue(result.GeneratedTrees.Single().FilePath.EndsWith("AutoMockerTimeProviderExtensions.g.cs", StringComparison.Ordinal));
    }

    private static GeneratorDriverRunResult Generate(IEnumerable<MetadataReference> references, string source, string? enabled = null)
    {
        var options = new Dictionary<string, string>();
        if (enabled is not null)
        {
            options.Add("build_property.EnableMoqAutoMockerFakeTimeProviderGenerator", enabled);
        }
        Compilation compilation = CSharpCompilation.Create("Consumer",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new FakeTimeProviderExtensionSourceGenerator().AsSourceGenerator(), new TimeProviderExtensionSourceGenerator().AsSourceGenerator()],
            optionsProvider: new VerifyCS.TestAnalyzerConfigOptionsProvider(options));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

        Assert.IsEmpty(diagnostics);
        Assert.IsEmpty(output.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning),
            string.Join(Environment.NewLine, output.GetDiagnostics()));
        foreach (string typeName in new[] { "AutoMockerFakeTimeProviderExtensions", "AutoMockerTimeProviderExtensions" })
        {
            var type = output.GetTypeByMetadataName("Moq.AutoMock." + typeName);
            if (type is null) continue;
            foreach (var method in type.GetMembers().OfType<IMethodSymbol>().Where(method => method.IsExtensionMethod))
            {
                Assert.IsTrue(method.Name.StartsWith("With", StringComparison.Ordinal));
                Assert.IsTrue(SymbolEqualityComparer.Default.Equals(
                    output.GetTypeByMetadataName("Moq.AutoMock.AutoMocker"), method.ReturnType));
            }
        }
        using var stream = new MemoryStream();
        var emitted = output.Emit(stream);
        Assert.IsTrue(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        return driver.GetRunResult();
    }

    private static IEnumerable<MetadataReference> RuntimeReferences(bool referenceTestingPackage)
    {
        string trusted = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return trusted.Split(Path.PathSeparator)
            .Where(path => referenceTestingPackage || Path.GetFileName(path) != "Microsoft.Extensions.TimeProvider.Testing.dll")
            .Select(path => MetadataReference.CreateFromFile(path));
    }

    private const string Consumer = """
        public class Consumer
        {
            public void Configure(Moq.AutoMock.AutoMocker mocker)
            {
                Moq.AutoMock.AutoMocker system = Moq.AutoMock.AutoMockerTimeProviderExtensions.WithSystemTimeProvider(mocker);
            }
        }
        """;

    private const string LegacyAutoMocker = """
        namespace Moq.AutoMock
        {
            public class AutoMocker
            {
                public System.Collections.Generic.IReadOnlyDictionary<System.Type, object?> ResolvedObjects { get; }
                    = new System.Collections.Generic.Dictionary<System.Type, object?>();
                public AutoMocker Use<T>(T value) => this;
            }
        }
        """;

    public TestContext TestContext { get; set; }
}
