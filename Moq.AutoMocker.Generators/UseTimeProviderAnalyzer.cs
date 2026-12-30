using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moq.AutoMocker.Generators;

/// <summary>
/// Recommends the generated time provider extensions for direct registrations.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseTimeProviderAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Diagnostics.PreferWithTimeProvider.Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext =>
        {
            Compilation compilation = compilationContext.Compilation;
            INamedTypeSymbol? autoMocker = compilation.GetTypeByMetadataName("Moq.AutoMock.AutoMocker");
            INamedTypeSymbol? timeProvider = compilation.GetTypeByMetadataName("System.TimeProvider");
            if (autoMocker is null || timeProvider is null) return;

            bool hasSystemExtension = compilation.GetTypeByMetadataName("Moq.AutoMock.AutoMockerTimeProviderExtensions") is not null;
            INamedTypeSymbol? fakeTimeProvider = compilation.GetTypeByMetadataName("Moq.AutoMock.AutoMockerFakeTimeProviderExtensions") is not null
                ? compilation.GetTypeByMetadataName("Microsoft.Extensions.Time.Testing.FakeTimeProvider")
                : null;
            if (!hasSystemExtension && fakeTimeProvider is null) return;

            compilationContext.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, autoMocker, timeProvider, hasSystemExtension, fakeTimeProvider),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, INamedTypeSymbol autoMocker,
        INamedTypeSymbol timeProvider, bool hasSystemExtension, INamedTypeSymbol? fakeTimeProvider)
    {
        var invocation = (IInvocationOperation)context.Operation;
        IMethodSymbol method = invocation.TargetMethod;
        if (method.Name != "Use" || !SymbolEqualityComparer.Default.Equals(method.ContainingType, autoMocker)) return;

        ITypeSymbol? registrationType = method.TypeArguments.Length switch
        {
            1 => method.TypeArguments[0],
            0 => (GetArgumentValue(invocation, 0) as ITypeOfOperation)?.TypeOperand,
            _ => null,
        };
        bool registersTimeProvider = SymbolEqualityComparer.Default.Equals(registrationType, timeProvider);
        bool registersFakeTimeProvider = fakeTimeProvider is not null
            && SymbolEqualityComparer.Default.Equals(registrationType, fakeTimeProvider);
        if (!registersTimeProvider && !registersFakeTimeProvider) return;

        IOperation? value = GetArgumentValue(invocation, method.IsGenericMethod ? 0 : 1);
        string? replacement = value switch
        {
            IPropertyReferenceOperation { Property: { Name: "System", IsStatic: true } property }
                when hasSystemExtension && registersTimeProvider
                    && SymbolEqualityComparer.Default.Equals(property.ContainingType, timeProvider)
                => "WithSystemTimeProvider()",
            IObjectCreationOperation { Initializer: null } creation
                when fakeTimeProvider is not null && SymbolEqualityComparer.Default.Equals(creation.Type, fakeTimeProvider)
                => creation.Arguments.Length switch
                {
                    0 => "WithFakeTimeProvider()",
                    1 => "WithFakeTimeProvider(startDateTime)",
                    _ => null,
                },
            _ => null,
        };
        if (replacement is null) return;

        Location location = (invocation.Syntax as InvocationExpressionSyntax)?.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.GetLocation(),
            MemberBindingExpressionSyntax memberBinding => memberBinding.Name.GetLocation(),
            SimpleNameSyntax name => name.GetLocation(),
            _ => invocation.Syntax.GetLocation(),
        };
        context.ReportDiagnostic(Diagnostics.PreferWithTimeProvider.Create(location, replacement));
    }

    private static IOperation? GetArgumentValue(IInvocationOperation invocation, int ordinal)
    {
        IOperation? value = invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == ordinal)?.Value;
        while (value is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion)
        {
            value = conversion.Operand;
        }
        return value;
    }
}
