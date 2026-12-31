using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Moq.AutoMocker.Generators;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseHttpContextAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Diagnostics.PreferWithHttpContext.Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static compilationContext =>
        {
            Compilation compilation = compilationContext.Compilation;
            INamedTypeSymbol? autoMocker = compilation.GetTypeByMetadataName("Moq.AutoMock.AutoMocker");
            INamedTypeSymbol? httpContext = compilation.GetTypeByMetadataName(HttpContextExtensionSourceGenerator.HttpContextTypeName);
            INamedTypeSymbol? defaultHttpContext = compilation.GetTypeByMetadataName(HttpContextExtensionSourceGenerator.DefaultHttpContextTypeName);
            if (autoMocker is null || httpContext is null || defaultHttpContext is null
                || compilation.Assembly.GetTypeByMetadataName(HttpContextExtensionSourceGenerator.ExtensionsTypeName) is null)
            {
                return;
            }

            compilationContext.RegisterOperationAction(
                operationContext => AnalyzeInvocation(operationContext, autoMocker, httpContext, defaultHttpContext),
                OperationKind.Invocation);
        });
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context, INamedTypeSymbol autoMocker,
        INamedTypeSymbol httpContext, INamedTypeSymbol defaultHttpContext)
    {
        var invocation = (IInvocationOperation)context.Operation;
        IMethodSymbol method = invocation.TargetMethod;
        var symbols = SymbolEqualityComparer.Default;
        if (method.Name is not ("Use" or "With") || !symbols.Equals(method.ContainingType, autoMocker))
            return;

        if (method.Name == "Use")
        {
            int valueOrdinal = method.IsGenericMethod ? 0 : 1;
            IOperation? value = GetArgumentValue(invocation, valueOrdinal);
            if (value is null || value.ConstantValue is { HasValue: true, Value: null })
                return;

            if (method.IsGenericMethod && !symbols.Equals(method.Parameters[0].Type, method.TypeArguments[0]))
                return;
        }

        ITypeSymbol? registrationType = method.IsGenericMethod
            ? method.TypeArguments[0]
            : (GetArgumentValue(invocation, 0) as ITypeOfOperation)?.TypeOperand;

        if (!symbols.Equals(registrationType, httpContext) && !symbols.Equals(registrationType, defaultHttpContext))
            return;

        Location location = (invocation.Syntax as InvocationExpressionSyntax)?.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.GetLocation(),
            MemberBindingExpressionSyntax memberBinding => memberBinding.Name.GetLocation(),
            SimpleNameSyntax name => name.GetLocation(),
            _ => invocation.Syntax.GetLocation(),
        };
        context.ReportDiagnostic(Diagnostics.PreferWithHttpContext.Create(location, method.Name));
    }

    private static IOperation? GetArgumentValue(IInvocationOperation invocation, int ordinal)
        => invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == ordinal)?.Value;
}
