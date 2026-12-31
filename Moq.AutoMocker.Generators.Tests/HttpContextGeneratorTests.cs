using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

using VerifyCS = Moq.AutoMocker.Generators.Tests.CSharpSourceGeneratorVerifier<Moq.AutoMocker.Generators.HttpContextExtensionSourceGenerator>;

namespace Moq.AutoMocker.Generators.Tests;

[TestClass]
public class HttpContextGeneratorTests
{
    [TestMethod]
    public void GeneratedExtension_SharesOneContextWithFactoryAndPreservesState()
    {
        var (compilation, result) = Generate("""
            using System.Security.Claims;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Http.Features;
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            using Moq.AutoMock;

            public static class Test
            {
                public static void Run()
                {
                    var mocker = new AutoMocker();
                    Assert.AreSame(mocker, mocker.WithHttpContext());
                    var consumer = mocker.CreateInstance<Consumer>();
                    Assert.IsInstanceOfType<DefaultHttpContext>(consumer.Context);
                    Assert.AreSame(consumer.Context, mocker.Get<DefaultHttpContext>());
                    Assert.AreSame(consumer.Context, consumer.Factory.Create(new FeatureCollection()));
                    consumer.Factory.Dispose(consumer.Context);
                    Assert.AreSame(consumer.Context, consumer.Factory.Create(new FeatureCollection()));

                    var originalUser = new ClaimsPrincipal(new ClaimsIdentity("original"));
                    var configured = new DefaultHttpContext { User = originalUser };
                    configured.Request.Path = "/orders";
                    var customMocker = new AutoMocker().WithHttpContext(configured);
                    Assert.AreSame(configured, customMocker.Get<HttpContext>());
                    Assert.AreSame(configured, customMocker.Get<IHttpContextFactory>().Create(new FeatureCollection()));
                    Assert.AreEqual("/orders", configured.Request.Path.Value);
                    Assert.AreSame(originalUser, configured.User);
                    Assert.AreNotSame(consumer.Context, configured);

                    var user = new ClaimsPrincipal(new ClaimsIdentity("override"));
                    var userMocker = new AutoMocker().WithHttpContext(user: user);
                    Assert.AreSame(user, userMocker.Get<HttpContext>().User);
                    Assert.AreNotSame(consumer.Context, userMocker.Get<HttpContext>());
                    Assert.AreSame(user, new AutoMocker().WithHttpContext(configured, user).Get<HttpContext>().User);
                }
            }

            public record Consumer(HttpContext Context, IHttpContextFactory Factory);
            """);

        Assert.HasCount(1, result.GeneratedTrees);
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream);
        Assert.IsTrue(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        stream.Position = 0;
        var assembly = AssemblyLoadContext.Default.LoadFromStream(stream);
        assembly.GetType("Test")!.GetMethod("Run")!.CreateDelegate<Action>()();
    }

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public void GeneratorRequiresAspNetCoreAndCanBeDisabled(bool referenceAspNetCore, bool enabled)
    {
        var (_, result) = Generate("", referenceAspNetCore, enabled);
        Assert.IsEmpty(result.GeneratedTrees);
    }

    [TestMethod]
    [DataRow("mocker.Use(new DefaultHttpContext());", "Use")]
    [DataRow("mocker?.Use<HttpContext>(new DefaultHttpContext());", "Use")]
    [DataRow("mocker.Use(service: context, type: typeof(HttpContext));", "Use")]
    [DataRow("mocker.With<HttpContext>();", "With")]
    [DataRow("mocker.With<DefaultHttpContext>();", "With")]
    [DataRow("mocker.With<HttpContext, DefaultHttpContext>();", "With")]
    [DataRow("mocker.With(typeof(DefaultHttpContext));", "With")]
    [DataRow("mocker.With(implementationType: typeof(DefaultHttpContext), serviceType: typeof(HttpContext));", "With")]
    public async Task DirectRegistration_SuggestsGeneratedExtension(string body, string methodName)
    {
        var (compilation, _) = Generate(Wrap(body));
        var diagnostics = await compilation.WithAnalyzers([new UseHttpContextAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        Assert.HasCount(1, diagnostics);
        Assert.AreEqual("AMA0006", diagnostics[0].Id);
        StringAssert.Contains(diagnostics[0].GetMessage(), "WithHttpContext");
        StringAssert.StartsWith(diagnostics[0].Location.SourceTree!.GetText().ToString(diagnostics[0].Location.SourceSpan), methodName);
    }

    [TestMethod]
    [DataRow("mocker.Use<HttpContext>(context);", false)]
    [DataRow("mocker.Use<HttpContext>(() => context);", true)]
    [DataRow("mocker.Use<HttpContext>(service: null);", true)]
    [DataRow("mocker.Use<object>(context);", true)]
    [DataRow("mocker.Use(typeof(System.Type), typeof(HttpContext));", true)]
    [DataRow("mocker.With<object, DefaultHttpContext>();", true)]
    [DataRow("Other.Use(context);", true)]
    [DataRow("mocker.WithHttpContext(context);", true)]
    public async Task NonMatchingRegistration_DoesNotReport(string body, bool enabled)
    {
        var (compilation, _) = Generate(Wrap(body), enabled: enabled);
        Assert.IsEmpty(await compilation.WithAnalyzers([new UseHttpContextAnalyzer()]).GetAnalyzerDiagnosticsAsync());
    }

    private static string Wrap(string body) => $$"""
        using Microsoft.AspNetCore.Http;
        using Moq.AutoMock;

        public static class Test
        {
            public static void Run(AutoMocker mocker, HttpContext context)
            {
                {{body}}
            }

            private static class Other
            {
                public static void Use(HttpContext context) { }
            }
        }
        """;

    private static (Compilation Compilation, GeneratorDriverRunResult Result) Generate(
        string source, bool referenceAspNetCore = true, bool enabled = true)
    {
        string trusted = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        var references = trusted.Split(Path.PathSeparator)
            .Where(path => referenceAspNetCore || !Path.GetFileName(path).StartsWith("Microsoft.AspNetCore.", StringComparison.Ordinal))
            .Select(path => MetadataReference.CreateFromFile(path));
        var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp9);
        var compilation = CSharpCompilation.Create("HttpContextGeneratorConsumer",
            [CSharpSyntaxTree.ParseText(source, parseOptions)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var options = new Dictionary<string, string>();
        if (!enabled)
            options.Add("build_property.EnableMoqAutoMockerHttpContextGenerator", "false");

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new HttpContextExtensionSourceGenerator().AsSourceGenerator()],
            parseOptions: parseOptions,
            optionsProvider: new VerifyCS.TestAnalyzerConfigOptionsProvider(options));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);

        Assert.IsEmpty(diagnostics);
        var errors = output.GetDiagnostics().Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning);
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
        return (output, driver.GetRunResult());
    }
}
