using Microsoft.CodeAnalysis;

namespace Moq.AutoMocker.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class TimeProviderExtensionSourceGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var shouldGenerate = context.CompilationProvider.Select(static (compilation, _) =>
            compilation.GetTypeByMetadataName("System.TimeProvider") is not null);

        context.RegisterSourceOutput(shouldGenerate, static (context, enabled) =>
        {
            if (enabled)
            {
                context.AddSource("AutoMockerTimeProviderExtensions.g.cs", Source);
            }
        });
    }

    private const string Source = """
        #nullable enable
        using System;

        namespace Moq.AutoMock
        {
            internal static class AutoMockerTimeProviderExtensions
            {
                public static AutoMocker WithSystemTimeProvider(this AutoMocker mocker)
                {
                    if (mocker is null) throw new ArgumentNullException(nameof(mocker));
                    TimeProvider provider = TimeProvider.System;
                    if (!mocker.ResolvedObjects.TryGetValue(typeof(TimeProvider), out object? current) ||
                        !ReferenceEquals(current, provider))
                    {
                        mocker.Use(provider);
                    }
                    return mocker;
                }
            }
        }
        """;
}
