using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moq.AutoMocker.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class HttpContextExtensionSourceGenerator : IIncrementalGenerator
{
    internal const string HttpContextTypeName = "Microsoft.AspNetCore.Http.HttpContext";
    internal const string DefaultHttpContextTypeName = "Microsoft.AspNetCore.Http.DefaultHttpContext";
    internal const string ExtensionsTypeName = "Moq.AutoMock.AutoMockerHttpContextExtensions";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var isEnabled = context.AnalyzerConfigOptionsProvider
            .Select(static (provider, _) => IsGeneratorEnabled(provider));
        var hasRequiredTypes = context.CompilationProvider.Select(static (compilation, _) =>
            compilation.GetTypeByMetadataName("Moq.AutoMock.AutoMocker") is not null &&
            compilation.GetTypeByMetadataName(HttpContextTypeName) is not null &&
            compilation.GetTypeByMetadataName(DefaultHttpContextTypeName) is not null &&
            compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Http.IHttpContextFactory") is not null &&
            compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Http.Features.IFeatureCollection") is not null);

        context.RegisterSourceOutput(isEnabled.Combine(hasRequiredTypes), static (context, input) =>
        {
            if (input.Left && input.Right)
            {
                context.AddSource("AutoMockerHttpContextExtensions.g.cs", Extensions);
            }
        });
    }

    private static bool IsGeneratorEnabled(AnalyzerConfigOptionsProvider provider)
        => !provider.GlobalOptions.TryGetValue("build_property.EnableMoqAutoMockerHttpContextGenerator", out var value) ||
            !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);

    private const string Extensions = """
        #nullable enable
        using System;
        using System.Security.Claims;
        using Microsoft.AspNetCore.Http;
        using Microsoft.AspNetCore.Http.Features;

        namespace Moq.AutoMock
        {
            internal static class AutoMockerHttpContextExtensions
            {
                public static AutoMocker WithHttpContext(this AutoMocker mocker, ClaimsPrincipal? user = null)
                    => WithHttpContext(mocker, new DefaultHttpContext(), user);

                public static AutoMocker WithHttpContext(this AutoMocker mocker, HttpContext httpContext, ClaimsPrincipal? user = null)
                {
                    if (mocker is null) throw new ArgumentNullException(nameof(mocker));
                    if (httpContext is null) throw new ArgumentNullException(nameof(httpContext));

                    if (user != null)
                        httpContext.User = user;

                    mocker.Use(httpContext);
                    if (httpContext is DefaultHttpContext defaultHttpContext)
                        mocker.Use(defaultHttpContext);

                    return mocker.Use<IHttpContextFactory>(new TestHttpContextFactory(httpContext));
                }

                private sealed class TestHttpContextFactory : IHttpContextFactory
                {
                    private readonly HttpContext _httpContext;

                    public TestHttpContextFactory(HttpContext httpContext) => _httpContext = httpContext;

                    public HttpContext Create(IFeatureCollection featureCollection) => _httpContext;

                    public void Dispose(HttpContext httpContext) { }
                }
            }
        }
        """;
}
