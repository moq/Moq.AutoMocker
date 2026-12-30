using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

using VerifyCS = Moq.AutoMocker.Generators.Tests.CSharpSourceGeneratorVerifier<Moq.AutoMocker.Generators.FakeTimeProviderExtensionSourceGenerator>;

namespace Moq.AutoMocker.Generators.Tests;

[TestClass]
public class UseTimeProviderAnalyzerTests
{
    [TestMethod]
    [DataRow("mocker.Use(TimeProvider.System);", "WithSystemTimeProvider()")]
    [DataRow("mocker?.Use<TimeProvider>(TimeProvider.System);", "WithSystemTimeProvider()")]
    [DataRow("mocker.Use(service: TimeProvider.System, type: typeof(TimeProvider));", "WithSystemTimeProvider()")]
    [DataRow("mocker.Use(new FakeTimeProvider());", "WithFakeTimeProvider()")]
    [DataRow("mocker.Use<TimeProvider>(new FakeTimeProvider(DateTimeOffset.UnixEpoch));", "WithFakeTimeProvider(startDateTime)")]
    [DataRow("mocker.Use(typeof(TimeProvider), new FakeTimeProvider());", "WithFakeTimeProvider()")]
    public async Task DirectRegistration_SuggestsMatchingExtension(string body, string replacement)
    {
        var diagnostics = await RunAsync(body);

        Assert.HasCount(1, diagnostics);
        Assert.AreEqual("AMA0005", diagnostics[0].Id);
        StringAssert.Contains(diagnostics[0].GetMessage(), $"'{replacement}'");
        StringAssert.StartsWith(diagnostics[0].Location.SourceTree!.GetText().ToString(diagnostics[0].Location.SourceSpan), "Use");
    }

    [TestMethod]
    [DataRow("mocker.Use<TimeProvider>(new CustomTimeProvider());")]
    [DataRow("mocker.Use(CustomTimeProvider.System);")]
    [DataRow("mocker.Use<object>(TimeProvider.System);")]
    [DataRow("mocker.Use(typeof(object), new FakeTimeProvider());")]
    [DataRow("mocker.Use(() => new FakeTimeProvider());")]
    [DataRow("mocker.Use(new FakeTimeProvider { AutoAdvanceAmount = TimeSpan.FromSeconds(1) });")]
    [DataRow("var fake = new FakeTimeProvider(); fake.Advance(TimeSpan.FromSeconds(1)); mocker.Use<TimeProvider>(fake);")]
    [DataRow("Other.Use(TimeProvider.System);")]
    [DataRow("mocker.WithSystemTimeProvider().WithFakeTimeProvider();")]
    public async Task RegistrationWithoutDirectReplacement_DoesNotReport(string body)
    {
        Assert.IsEmpty(await RunAsync(body));
    }

    [TestMethod]
    public async Task SystemRegistration_WithoutTestingPackage_StillReports()
    {
        var diagnostics = await RunAsync("mocker.Use(TimeProvider.System);", referenceTestingPackage: false);

        Assert.HasCount(1, diagnostics);
        StringAssert.Contains(diagnostics[0].GetMessage(), "'WithSystemTimeProvider()'");
    }

    [TestMethod]
    public async Task FakeRegistration_WhenFakeGeneratorIsDisabled_DoesNotReport()
    {
        Assert.IsEmpty(await RunAsync("mocker.Use<TimeProvider>(new FakeTimeProvider());", fakeGeneratorEnabled: false));
    }

    [TestMethod]
    public async Task Registrations_WithoutGeneratedExtensions_DoNotReport()
    {
        Assert.IsEmpty(await RunAsync("""
            mocker.Use(TimeProvider.System);
            mocker.Use(new FakeTimeProvider());
            """, runGenerators: false));
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAsync(string body,
        bool runGenerators = true, bool fakeGeneratorEnabled = true, bool referenceTestingPackage = true)
    {
        string trusted = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        var references = trusted.Split(Path.PathSeparator)
            .Where(path => referenceTestingPackage || Path.GetFileName(path) != "Microsoft.Extensions.TimeProvider.Testing.dll")
            .Select(path => MetadataReference.CreateFromFile(path));
        string source = $$"""
            using System;
            using Moq.AutoMock;
            using Mocker = Moq.AutoMock.AutoMocker;
            {{(referenceTestingPackage ? "using Microsoft.Extensions.Time.Testing;" : "")}}

            public class Tests
            {
                public void Run(Mocker mocker)
                {
                    {{body}}
                }

                private sealed class CustomTimeProvider : TimeProvider
                {
                    public static new TimeProvider System => new CustomTimeProvider();
                }

                private static class Other
                {
                    public static void Use(TimeProvider provider) { }
                }
            }
            """;

        Compilation compilation = CSharpCompilation.Create("Test",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        if (runGenerators)
        {
            var options = new Dictionary<string, string>();
            if (!fakeGeneratorEnabled)
            {
                options.Add("build_property.EnableMoqAutoMockerFakeTimeProviderGenerator", "false");
            }
            GeneratorDriver driver = CSharpGeneratorDriver.Create(
                [new TimeProviderExtensionSourceGenerator().AsSourceGenerator(), new FakeTimeProviderExtensionSourceGenerator().AsSourceGenerator()],
                optionsProvider: new VerifyCS.TestAnalyzerConfigOptionsProvider(options));
            driver.RunGeneratorsAndUpdateCompilation(compilation, out compilation, out var diagnostics);
            Assert.IsEmpty(diagnostics);
        }

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors.Select(d => d.ToString())));
        return await compilation.WithAnalyzers([new UseTimeProviderAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}
