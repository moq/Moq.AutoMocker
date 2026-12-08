using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Moq.AutoMocker.Generators.Tests;

[TestClass]
public class UseFakeLoggingAnalyzerTests
{
    private static readonly ImmutableArray<MetadataReference> References =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToImmutableArray();

    private static async Task<ImmutableArray<Diagnostic>> RunAsync(string source,
        bool referenceFakeLogging = false, string? enabled = null)
    {
        var references = References.Where(reference => referenceFakeLogging
            || Path.GetFileNameWithoutExtension(reference.Display) != "Microsoft.Extensions.Diagnostics.Testing");
        Compilation compilation = CSharpCompilation.Create("Test",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var globalOptions = new Dictionary<string, string>();
        if (enabled is not null)
        {
            globalOptions.Add("build_property.EnableMoqAutoMockerFakeLoggingGenerator", enabled);
        }
        var optionsProvider = new CSharpSourceGeneratorVerifier<FakeLoggingExtensionSourceGenerator>
            .TestAnalyzerConfigOptionsProvider(globalOptions);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new FakeLoggingExtensionSourceGenerator().AsSourceGenerator()],
            optionsProvider: optionsProvider);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out compilation, out _);

        Assert.AreEqual(referenceFakeLogging && !string.Equals(enabled, "false", StringComparison.OrdinalIgnoreCase),
            compilation.GetTypeByMetadataName("Moq.AutoMock.AutoMockerFakeLoggingExtensions") is not null);
        Assert.IsEmpty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        return await compilation.WithAnalyzers([new UseFakeLoggingAnalyzer()],
            new AnalyzerOptions([], optionsProvider)).GetAnalyzerDiagnosticsAsync();
    }

    private static string Wrap(string body) => $$"""
        using System;
        using Microsoft.Extensions.Logging;
        using Microsoft.Extensions.Logging.Abstractions;
        using Moq;
        using Moq.AutoMock;

        public class Tests
        {
            public void Run()
            {
                var mocker = new AutoMocker();
                ILogger logger = NullLogger.Instance;
                {{body}}
            }
        }
        """;

    [TestMethod]
    [DataRow("mocker.Use(logger);")]
    [DataRow("mocker.Use<ILogger>(logger);")]
    [DataRow("mocker.Use<ILogger<Tests>>(NullLogger<Tests>.Instance);")]
    [DataRow("mocker.Use<ILoggerFactory>(NullLoggerFactory.Instance);")]
    [DataRow("mocker.Use<ILoggerProvider>(NullLoggerProvider.Instance);")]
    [DataRow("mocker.Use(NullLogger<Tests>.Instance);")]
    [DataRow("mocker.Use(new Logger<Tests>(NullLoggerFactory.Instance));")]
    [DataRow("mocker.Use((object)logger);")]
    [DataRow("mocker.Use(() => logger);")]
    [DataRow("mocker.Use(_ => logger);")]
    [DataRow("mocker.Use<ILogger, NullLogger>();")]
    [DataRow("mocker.Use(typeof(ILogger), (object)logger);")]
    [DataRow("mocker.Use(service: (object)logger, type: typeof(ILogger));")]
    [DataRow("mocker.With<ILogger>();")]
    [DataRow("mocker.With<ILogger<Tests>>();")]
    [DataRow("mocker.With<ILoggerFactory>();")]
    [DataRow("mocker.With<ILoggerProvider>();")]
    [DataRow("mocker.With<ILogger, NullLogger>();")]
    [DataRow("mocker.With<NullLogger>();")]
    [DataRow("mocker.With(typeof(ILogger));")]
    [DataRow("mocker.With(typeof(ILogger), typeof(NullLogger));")]
    [DataRow("mocker.With(implementationType: typeof(NullLogger), serviceType: typeof(ILogger));")]
    [DataRow("mocker.Use(new Mock<ILogger>());")]
    [DataRow("mocker.Use<ILogger>(x => x.IsEnabled(LogLevel.Debug));")]
    public async Task LoggingRegistration_WithoutTestingPackage_Reports(string body)
    {
        var diagnostics = await RunAsync(Wrap(body));

        Assert.HasCount(1, diagnostics);
        Diagnostic diagnostic = diagnostics[0];
        Assert.AreEqual(Diagnostics.PreferWithFakeLogging.DiagnosticId, diagnostic.Id);
        Assert.AreEqual(DiagnosticSeverity.Info, diagnostic.Severity);
        StringAssert.Contains(diagnostic.GetMessage(), "Microsoft.Extensions.Diagnostics.Testing");
        StringAssert.Contains(diagnostic.GetMessage(), "WithFakeLogging()");
        string methodName = body.Contains(".With", StringComparison.Ordinal) ? "With" : "Use";
        StringAssert.Contains(diagnostic.GetMessage(), $"'{methodName}'");
        StringAssert.StartsWith(diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan), methodName);
        Assert.AreEqual("https://github.com/moq/Moq.AutoMocker/blob/master/docs/SourceGenerators/FakeLoggingExtensionGenerator.md",
            diagnostic.Descriptor.HelpLinkUri);
        StringAssert.Contains(diagnostic.GetMessage(), diagnostic.Descriptor.HelpLinkUri);
    }

    [TestMethod]
    [DataRow("mocker.Use(logger);")]
    [DataRow("mocker.With<ILoggerFactory>();")]
    [DataRow("mocker.With(typeof(ILogger<Tests>));")]
    [DataRow("mocker.WithFakeLogging();")]
    public async Task TestingPackageReferenced_DoesNotReport(string body)
    {
        var diagnostics = await RunAsync(Wrap(body), referenceFakeLogging: true);
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    [DataRow("false", false)]
    [DataRow("FALSE", false)]
    [DataRow("False", true)]
    public async Task GeneratorExplicitlyDisabled_DoesNotReport(string enabled, bool referenceFakeLogging)
    {
        var diagnostics = await RunAsync(Wrap("mocker.Use(logger);"), referenceFakeLogging, enabled);
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    [DataRow("true")]
    [DataRow("TRUE")]
    [DataRow("")]
    public async Task GeneratorNotDisabled_WithoutTestingPackage_Reports(string enabled)
    {
        var diagnostics = await RunAsync(Wrap("mocker.Use(logger);"), enabled: enabled);
        Assert.HasCount(1, diagnostics);
    }

    [TestMethod]
    [DataRow("mocker.Use(new object());")]
    [DataRow("mocker.With<Tests>();")]
    [DataRow("mocker.With(typeof(Tests));")]
    [DataRow("mocker.Use<Type>(typeof(ILogger));")]
    [DataRow("mocker.Use(typeof(Type), typeof(ILogger));")]
    [DataRow("mocker.Get<ILogger>();")]
    [DataRow("new Other().Use(logger);")]
    [DataRow("new Other().With<ILogger>();")]
    [DataRow("mocker.Use(new Other.ILogger());")]
    public async Task UnrelatedRegistration_DoesNotReport(string body)
    {
        var diagnostics = await RunAsync(Wrap(body) + """

            public class Other
            {
                public class ILogger { }
                public void Use<T>(T value) { }
                public void With<T>() { }
            }
            """);
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task GeneratedCode_DoesNotReport()
    {
        var diagnostics = await RunAsync("// <auto-generated/>\n" + Wrap("mocker.Use(logger);"));
        Assert.IsEmpty(diagnostics);
    }
}
