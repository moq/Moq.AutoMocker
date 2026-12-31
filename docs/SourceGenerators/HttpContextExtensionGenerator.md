# HTTP Context Extension Generator

When ASP.NET Core's HTTP context types are available, this generator adds fluent `WithHttpContext` extensions to `AutoMocker` in the `Moq.AutoMock` namespace.

## Features

- Creates one `DefaultHttpContext` per setup, or uses the exact `HttpContext` you supply.
- Shares that instance between direct `HttpContext` injection and calls to `IHttpContextFactory.Create`.
- Optionally sets `HttpContext.User` to a supplied `ClaimsPrincipal`.

## Usage

```csharp
using Microsoft.AspNetCore.Http;
using Moq.AutoMock;

var mocker = new AutoMocker().WithHttpContext();
var context = mocker.Get<HttpContext>();
```

### Set the current user

```csharp
mocker.WithHttpContext(user: testUser);
```

### Supply a configured context

```csharp
var context = new DefaultHttpContext();
context.Request.Path = "/orders";
mocker.WithHttpContext(context);
```

## Generated Extension Methods

```csharp
/// <summary>Creates and registers a new DefaultHttpContext.</summary>
public static AutoMocker WithHttpContext(this AutoMocker mocker, ClaimsPrincipal? user = null);

/// <summary>Registers an existing HttpContext.</summary>
public static AutoMocker WithHttpContext(this AutoMocker mocker, HttpContext httpContext, ClaimsPrincipal? user = null);
```

## How It Works

Both overloads register the context as `HttpContext` and also as `DefaultHttpContext` when applicable. The registered `IHttpContextFactory` always returns that same instance.

## Advanced Usage

Set request properties or features on the supplied context before registering it. The factory's `Create` method does not replace existing features with the supplied feature collection, and `Dispose` does not reset the shared context. Omit `user` to preserve the supplied context's existing user, or pass `user: testUser` to replace it.

## Disabling the Generator

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <EnableMoqAutoMockerHttpContextGenerator>false</EnableMoqAutoMockerHttpContextGenerator>
  </PropertyGroup>
</Project>
```

## Troubleshooting

If the extension is missing, verify that the test project references ASP.NET Core (for example, via `<FrameworkReference Include="Microsoft.AspNetCore.App" />`), that the generator is enabled, and that `Moq.AutoMock` is in scope.

## Best Practices

Call the extension before resolving the subject under test. Use a fresh `AutoMocker` when a test needs another independent request.

## Analyzer: AMA0006

This informational diagnostic flags direct `AutoMocker.Use` instance registrations and `AutoMocker.With` calls that register `HttpContext` or `DefaultHttpContext`. It only reports when `WithHttpContext` is available. Replace `mocker.Use<HttpContext>(context)` with `mocker.WithHttpContext(context)` to preserve the instance and make it available via the factory as well.

Suppress the rule with `dotnet_diagnostic.AMA0006.severity = none` in `.editorconfig`.
