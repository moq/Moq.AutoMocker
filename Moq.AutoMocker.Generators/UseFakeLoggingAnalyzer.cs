using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moq.AutoMocker.Generators;

/// <summary>
/// Recommends enabling the fake logging generator for manual logging registrations.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseFakeLoggingAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Diagnostics.PreferWithFakeLogging.Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext =>
        {
            if (compilationContext.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(
                "build_property.EnableMoqAutoMockerFakeLoggingGenerator", out var enabled)
                && string.Equals(enabled, "false", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Compilation compilation = compilationContext.Compilation;
            if (compilation.ReferencedAssemblyNames.Any(static assembly =>
                assembly.Name.Equals("Microsoft.Extensions.Diagnostics.Testing", StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            INamedTypeSymbol? autoMocker = compilation.GetTypeByMetadataName("Moq.AutoMock.AutoMocker");
            if (autoMocker is null) return;

            var loggingTypes = ImmutableArray.Create(
                compilation.GetTypeByMetadataName("Microsoft.Extensions.Logging.ILogger"),
                compilation.GetTypeByMetadataName("Microsoft.Extensions.Logging.ILogger`1"),
                compilation.GetTypeByMetadataName("Microsoft.Extensions.Logging.ILoggerFactory"),
                compilation.GetTypeByMetadataName("Microsoft.Extensions.Logging.ILoggerProvider"));

            compilationContext.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, autoMocker, loggingTypes),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, INamedTypeSymbol autoMocker,
        ImmutableArray<INamedTypeSymbol?> loggingTypes)
    {
        var invocation = (IInvocationOperation)context.Operation;
        IMethodSymbol method = invocation.TargetMethod;
        if (method.Name is not ("Use" or "With")
            || !SymbolEqualityComparer.Default.Equals(method.ContainingType, autoMocker))
        {
            return;
        }

        bool registersLogging = method.TypeArguments.Any(type => IsLoggingType(type, loggingTypes));
        if (!registersLogging)
        {
            foreach (IArgumentOperation argument in invocation.Arguments)
            {
                IOperation value = argument.Value;
                while (value is IConversionOperation conversion)
                {
                    value = conversion.Operand;
                }

                ITypeSymbol? type = !method.IsGenericMethod
                    && (method.Name == "With" || argument.Parameter?.Ordinal == 0)
                    && value is ITypeOfOperation typeOf
                    ? typeOf.TypeOperand
                    : value.Type;
                if (type is not null && IsLoggingType(type, loggingTypes))
                {
                    registersLogging = true;
                    break;
                }
            }
        }

        if (!registersLogging) return;

        Location location = invocation.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax memberAccess }
            ? memberAccess.Name.GetLocation()
            : invocation.Syntax.GetLocation();
        context.ReportDiagnostic(Diagnostics.PreferWithFakeLogging.Create(location, method.Name));
    }

    private static bool IsLoggingType(ITypeSymbol type, ImmutableArray<INamedTypeSymbol?> loggingTypes)
    {
        return loggingTypes.Any(loggingType => loggingType is not null
            && (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, loggingType)
                || type.AllInterfaces.Any(@interface =>
                    SymbolEqualityComparer.Default.Equals(@interface.OriginalDefinition, loggingType))));
    }
}
