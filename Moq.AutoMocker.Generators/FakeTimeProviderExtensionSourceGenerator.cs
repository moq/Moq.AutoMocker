using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moq.AutoMocker.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class FakeTimeProviderExtensionSourceGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var isEnabled = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) => IsGeneratorEnabled(provider));
        var hasRequiredTypes = context.CompilationProvider.Select(static (compilation, _) =>
            compilation.GetTypeByMetadataName("System.TimeProvider") is not null &&
            compilation.GetTypeByMetadataName("Microsoft.Extensions.Time.Testing.FakeTimeProvider") is not null);

        context.RegisterSourceOutput(isEnabled.Combine(hasRequiredTypes), static (context, input) =>
        {
            if (input.Left && input.Right)
            {
                context.AddSource("AutoMockerFakeTimeProviderExtensions.g.cs", Extensions);
            }
        });
    }

    private static bool IsGeneratorEnabled(AnalyzerConfigOptionsProvider provider)
        => !provider.GlobalOptions.TryGetValue("build_property.EnableMoqAutoMockerFakeTimeProviderGenerator", out var value) ||
            !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);

    private const string Extensions = """
        #nullable enable
        using System;
        using FakeTimeProvider = global::Microsoft.Extensions.Time.Testing.FakeTimeProvider;

        namespace Moq.AutoMock
        {
            internal static partial class AutoMockerFakeTimeProviderExtensions
            {
                public static AutoMocker WithFakeTimeProvider(this AutoMocker mocker)
                {
                    if (mocker is null) throw new ArgumentNullException(nameof(mocker));
                    return Register(mocker, new FakeTimeProvider());
                }

                public static AutoMocker WithFakeTimeProvider(this AutoMocker mocker, DateTimeOffset startDateTime)
                {
                    if (mocker is null) throw new ArgumentNullException(nameof(mocker));
                    return Register(mocker, new FakeTimeProvider(startDateTime));
                }

                private static AutoMocker Register(AutoMocker mocker, FakeTimeProvider provider)
                {
                    mocker.Use<TimeProvider>(provider);
                    mocker.Use(provider);
                    return mocker;
                }
            }
        }
        """;
}
