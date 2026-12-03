# Meditation

A lightweight, reflection-free alternative to [MediatR](https://github.com/jbogard/MediatR) for .NET. Meditation uses a Roslyn **incremental source generator** to discover your request/handler types at compile time and emit a fully-typed `Dispatcher` — no runtime reflection, no assembly scanning, no DI container magic required to resolve handlers.

## How it works

Meditation is split into two packages:

- **`Meditation.Abstractions`** — the tiny runtime contract your application code depends on:
  - `IRequest` / `IRequest<TResponse>` — marker interfaces for requests (commands/queries).
  - `IHandler<TRequest>` / `IHandler<TRequest, TResponse>` — implement one of these per request type to handle it.
  - `IInterceptor` — an optional pipeline hook with `OnRequestAsync` / `OnResponseAsync`, invoked around every dispatch (logging, validation, metrics, etc.).
- **`Meditation`** — a Roslyn analyzer/source generator package (`IsRoslynComponent`). At compile time it:
  1. Scans the compilation for every class implementing `IHandler<TRequest>` or `IHandler<TRequest, TResponse>`.
  2. Builds a model of request → handler mappings.
  3. Emits `Dispatcher.g.cs`, containing an `IDispatcher` interface and a `Dispatcher` class with:
     - A constructor parameter for every discovered handler type, plus `IEnumerable<IInterceptor>`.
     - `Dispatch(IRequest, CancellationToken)` and `Dispatch<TResponse>(IRequest<TResponse>, CancellationToken)` methods that `switch` on the request's runtime type and call straight into the matching handler's `HandleAsync` — no reflection, no `Activator.CreateInstance`, no generic cache dictionaries.
     - Interceptors run before dispatch (`OnRequestAsync`) and after (`OnResponseAsync`, including on exceptions, where the response is `null`).

Because the dispatcher is generated source, unmatched request types are only caught at runtime (`InvalidOperationException`), but every handler wire-up is plain generated C# you can read, step through, and that the JIT/AOT compiler sees like any other code — there's no hidden container resolution cost per request.

## Sample code

**Define a request and its handler:**

```csharp
using Meditation;

public class PingPongQuery : IRequest<string>
{
    public string Ping { get; set; }
}

public class PingPongQueryHandler : IHandler<PingPongQuery, string>
{
    public Task<string> HandleAsync(PingPongQuery request, CancellationToken cancellationToken)
    {
        return Task.FromResult($"Pong: {request.Ping}");
    }
}
```

A request with no return value just implements `IRequest` and its handler implements `IHandler<TRequest>` (single type parameter).

**Optionally add a cross-cutting interceptor:**

```csharp
using System.Text.Json;
using Meditation;

public class ConsoleInterceptor : IInterceptor
{
    public Task OnRequestAsync(object request)
    {
        Console.WriteLine($"Request: {JsonSerializer.Serialize(request)}");
        return Task.CompletedTask;
    }

    public Task OnResponseAsync(object request, object? response)
    {
        Console.WriteLine($"Response: {JsonSerializer.Serialize(response)}");
        return Task.CompletedTask;
    }
}
```

**Wire it up in DI and dispatch:**

```csharp
using Meditation;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddScoped<IInterceptor, ConsoleInterceptor>();
builder.Services.AddScoped<PingPongQueryHandler>();   // register every handler type
builder.Services.AddScoped<IDispatcher, Dispatcher>(); // generated types

var app = builder.Build();

app.MapGet("/ping", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
{
    var response = await dispatcher.Dispatch(new PingPongQuery { Ping = "Ping" }, cancellationToken);
    return Results.Ok(response);
});

app.Run();
```

`IDispatcher` and `Dispatcher` aren't hand-written — they come from `Dispatcher.g.cs`, generated during your build from whatever `IHandler<>` implementations exist in the compilation.

## Installing into a project

Meditation isn't runtime-reflective, so it needs to be wired into your build as a Roslyn analyzer rather than just a regular library reference.

1. **Reference the abstractions** (normal reference — this is what your request/handler/interceptor classes implement):

   ```xml
   <ItemGroup>
     <ProjectReference Include="..\Meditation.Abstractions\Meditation.Abstractions.csproj" />
   </ItemGroup>
   ```

2. **Reference the generator twice** — once as an analyzer (so it runs during compilation and emits `Dispatcher.g.cs`), and once as a normal reference (so the generated `Dispatcher` class can see the project's own handler types at compile time):

   ```xml
   <ItemGroup>
     <ProjectReference Include="..\Meditation\Meditation.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
     <ProjectReference Include="..\Meditation\Meditation.csproj" />
   </ItemGroup>
   ```

   If/when the packages are published to NuGet, the equivalent is:

   ```xml
   <ItemGroup>
     <PackageReference Include="Meditation.Abstractions" Version="x.y.z" />
     <PackageReference Include="Meditation" Version="x.y.z" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
     <PackageReference Include="Meditation" Version="x.y.z" />
   </ItemGroup>
   ```

3. **Write your requests, handlers, and (optional) interceptors** anywhere in the project — the generator discovers them automatically; no manual registration of types or `Assembly.GetTypes()` scans needed.

4. **Register everything in DI**: each handler class, each `IInterceptor` implementation, and `IDispatcher` → `Dispatcher` (both generated).

5. **Build** — the generator runs as part of compilation and produces `Dispatcher.g.cs`. If no request/handler contracts are found, it emits a `#warning` instead of failing the build.

See `Quickstart.Application` and `Quickstart.Api` in this repo for a complete, runnable example (minimal API exposing a `/ping` endpoint).

## License

Apache License 2.0 — see [LICENSE.md](LICENSE.md).
