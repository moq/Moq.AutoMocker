using Microsoft.CodeAnalysis;

namespace Moq.AutoMocker.Generators;

public static class Diagnostics
{
    private const string Category = "AutoMocker.Generators";
    public static class TestClassesMustBePartial
    {
        public const string DiagnosticId = "AMG0001";
        private const string Title = "Test class must be partial";
        private const string MessageFormat = $"Class {{0}} is decorated with {AutoMock.ConstructorTestsAttribute} attribute but is not declared as a partial class";
        private const string Description = "To generate constructor tests, the test class must be declared as partial. The tests are then generated into the partial class.";

        //NB: Do not make a property or use target-typed new expression
        //https://github.com/dotnet/roslyn-analyzers/issues/5890?msclkid=db74545bc13811ecac296aa1a3a09b53
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true, description: Description);

        public static Diagnostic Create(Location? location, string className)
            => Diagnostic.Create(Rule, location, className);
    }

    public static class MustReferenceAutoMock
    {
        public const string DiagnosticId = "AMG0002";
        private const string Title = $"Test projects must reference {AutoMock.AssemblyName}";
        private const string MessageFormat = $"To use Moq.AutoMocker.Generators, your test project must also reference {AutoMock.AssemblyName}";
        private const string Description = $"Add a reference to the {AutoMock.AssemblyName} assembly or reference the {AutoMock.NuGetPackageName} NuGet package by running \"Install-Package Moq.AutoMock\".";

        //NB: Do not make a property or use target-typed new expression
        //https://github.com/dotnet/roslyn-analyzers/issues/5890?msclkid=db74545bc13811ecac296aa1a3a09b53
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, description: Description);

        public static Diagnostic Create()
            => Diagnostic.Create(Rule, null);
    }

    public static class MustSpecifyTargetType
    {
        public const string DiagnosticId = "AMG0003";
        private const string Title = $"{AutoMock.ConstructorTestsAttribute} must specify a {AutoMock.TargetTypePropertyName}";
        private const string MessageFormat = $"Class {{0}} is decorated with {AutoMock.ConstructorTestsAttribute} attribute but it does not specify a {AutoMock.TargetTypePropertyName}. Set this property to the type you want to generate tests for: [Moq.AutoMock.ConstructorTests(TargetType = typeof(TypeToGenerateTestsFor))].";
        private const string Description = $"Add the {AutoMock.TargetTypePropertyName} to the {AutoMock.ConstructorTestsAttribute} attribute.";

        //NB: Do not make a property or use target-typed new expression
        //https://github.com/dotnet/roslyn-analyzers/issues/5890?msclkid=db74545bc13811ecac296aa1a3a09b53
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            Category, DiagnosticSeverity.Error, isEnabledByDefault: true, description: Description);

        public static Diagnostic Create(Location? location, string className)
            => Diagnostic.Create(Rule, location, className);
    }

    public static class PreferWithOptions
    {
        public const string DiagnosticId = "AMA0001";
        private const string UsageCategory = "AutoMocker.Usage";
        private const string HelpLink = "https://github.com/moq/Moq.AutoMocker/blob/master/docs/SourceGenerators/OptionsExtensionGenerator.md";
        private const string Title = "Use WithOptions instead of Use or With with IOptions";
        private const string MessageFormat = "Use the source generated 'WithOptions<{0}>()' extension method instead of registering IOptions<{0}> with '{1}' (see {2})";
        private const string Description = "The generated WithOptions extension registers IOptions<T>, IOptionsSnapshot<T>, IOptionsMonitor<T> and the options value consistently, instead of only a single IOptions<T> instance.";

        //NB: Do not make a property or use target-typed new expression
        internal static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            UsageCategory, DiagnosticSeverity.Info, isEnabledByDefault: true, description: Description, helpLinkUri: HelpLink);

        public static Diagnostic Create(Location? location, string optionsTypeName, string methodName)
            => Diagnostic.Create(Rule, location, optionsTypeName, methodName, HelpLink);
    }

    public static class PreferWith
    {
        public const string DiagnosticId = "AMA0002";
        private const string UsageCategory = "AutoMocker.Usage";
        private const string Title = "Use With instead of Use(CreateInstance)";
        private const string MessageFormat = "Use 'With' instead of passing the result of 'CreateInstance' to 'Use'";
        private const string Description = "AutoMocker.With creates an instance and registers it in a single call, equivalent to Use(CreateInstance()).";

        //NB: Do not make a property or use target-typed new expression
        internal static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            UsageCategory, DiagnosticSeverity.Info, isEnabledByDefault: true, description: Description);

        public static Diagnostic Create(Location? location)
            => Diagnostic.Create(Rule, location);
    }

    public static class RedundantUse
    {
        public const string DiagnosticId = "AMA0003";
        private const string Title = "Unnecessary test double registration";
        private const string MessageFormat = "'Use' is unnecessary: {0}";
        private const string Description = "Use WithMock to create and register an unconfigured mock in one call. AutoMocker retains mocks returned by GetMock, so do not re-register a mock retrieved from the same AutoMocker.";

        internal static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            "AutoMocker.Usage", DiagnosticSeverity.Info, isEnabledByDefault: true, description: Description);

        public static Diagnostic Create(Location? location, bool retained)
            => Diagnostic.Create(Rule, location, retained
                ? "this AutoMocker already retains the mock returned by GetMock"
                : "use WithMock<T>() to create and register the mock in one call");
    }

    public static class PreferWithFakeLogging
    {
        public const string DiagnosticId = "AMA0004";
        private const string HelpLink = "https://github.com/moq/Moq.AutoMocker/blob/master/docs/SourceGenerators/FakeLoggingExtensionGenerator.md";
        private const string Title = "Enable the fake logging source generator";
        private const string MessageFormat = "Install 'Microsoft.Extensions.Diagnostics.Testing' to use the source generated 'WithFakeLogging()' extension instead of registering logging services with '{0}' (see {1})";
        private const string Description = "WithFakeLogging configures fake loggers and a logger factory for capturing and verifying log messages. Install Microsoft.Extensions.Diagnostics.Testing to enable the source generator.";

        internal static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            "AutoMocker.Usage", DiagnosticSeverity.Info, isEnabledByDefault: true, description: Description, helpLinkUri: HelpLink);

        public static Diagnostic Create(Location? location, string methodName)
            => Diagnostic.Create(Rule, location, methodName, HelpLink);
    }

    internal static class PreferWithTimeProvider
    {
        public const string DiagnosticId = "AMA0005";
        private const string HelpLink = "https://github.com/moq/Moq.AutoMocker/blob/master/docs/SourceGenerators/FakeTimeProviderExtensionGenerator.md#analyzer-ama0005";
        private const string Title = "Use the generated time provider extension";
        private const string MessageFormat = "Use the source generated '{0}' extension method instead of registering the time provider with 'Use'";
        private const string Description = "WithSystemTimeProvider registers TimeProvider.System. WithFakeTimeProvider registers the same fake as both TimeProvider and FakeTimeProvider.";

        internal static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            "AutoMocker.Usage", DiagnosticSeverity.Info, isEnabledByDefault: true, description: Description, helpLinkUri: HelpLink);

        public static Diagnostic Create(Location? location, string replacement)
            => Diagnostic.Create(Rule, location, replacement);
    }

    internal static class PreferWithHttpContext
    {
        public const string DiagnosticId = "AMA0006";
        private const string HelpLink = "https://github.com/moq/Moq.AutoMocker/blob/master/docs/SourceGenerators/HttpContextExtensionGenerator.md#analyzer-ama0006";
        private const string Title = "Use the generated HTTP context extension";
        private const string MessageFormat = "Use the source-generated 'WithHttpContext' extension instead of registering the HTTP context with '{0}'";
        private const string Description = "WithHttpContext registers an HTTP context and a factory that always returns that same context.";

        internal static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            "AutoMocker.Usage", DiagnosticSeverity.Info, isEnabledByDefault: true, description: Description, helpLinkUri: HelpLink);

        public static Diagnostic Create(Location? location, string methodName)
            => Diagnostic.Create(Rule, location, methodName);
    }

    public static class DuplicateTargetType
    {
        public const string DiagnosticId = "AMG0004";
        private const string Title = "Duplicate target type detected";
        private const string MessageFormat = "The target type '{0}' is already being tested by another test class. Multiple test classes targeting the same type may cause confusion.";
        private const string Description = "Avoid having multiple test classes with ConstructorTestsAttribute targeting the same type.";

        //NB: Do not make a property or use target-typed new expression
        //https://github.com/dotnet/roslyn-analyzers/issues/5890?msclkid=db74545bc13811ecac296aa1a3a09b53
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(DiagnosticId, Title, MessageFormat,
            Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, description: Description);

        public static Diagnostic Create(Location? location, string targetTypeName)
            => Diagnostic.Create(Rule, location, targetTypeName);
    }
}
