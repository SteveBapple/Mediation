using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace System.Meditation;

[Generator]
sealed public class DispatcherGenerator : IIncrementalGenerator
{
    private const string RequestNs = "Meditation";
    private const string IRequestNoResponse = RequestNs + ".IRequest";
    private const string IRequestWithResponse = RequestNs + ".IRequest`1";
    private const string HandlerNoResponse = RequestNs + ".IHandler`1";
    private const string HandlerWithResponse = RequestNs + ".IHandler`2";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var classSymbols =
            context.SyntaxProvider.CreateSyntaxProvider(
                    predicate: static (node, _) =>
                        node is ClassDeclarationSyntax cds && cds.BaseList is not null,

                    transform: static (ctx, _) =>
                        ctx.SemanticModel.GetDeclaredSymbol(ctx.Node) is INamedTypeSymbol nts
                            ? nts
                            : null
                )
                .Where(static s => s is not null)!;

        var compilationAndClasses =
            context.CompilationProvider.Combine(classSymbols.Collect());

        context.RegisterSourceOutput(
            compilationAndClasses,
            static (spc, pair) =>
            {
                var (compilation, classes) = pair;
                var model = BuildModel(compilation, classes);
                var source = GenerateDispatcherSource(model);
                spc.AddSource("Dispatcher.g.cs", source);
            });
    }

    private static DispatchModel BuildModel(Compilation compilation, ImmutableArray<INamedTypeSymbol> classes)
    {
        var requestNoResp = compilation.GetTypeByMetadataName(IRequestNoResponse);
        var requestWithResp = compilation.GetTypeByMetadataName(IRequestWithResponse);
        var handlerNoResp = compilation.GetTypeByMetadataName(HandlerNoResponse);
        var handlerWithResp = compilation.GetTypeByMetadataName(HandlerWithResponse);

        if (requestNoResp is null || requestWithResp is null || handlerNoResp is null || handlerWithResp is null)
        {
            return DispatchModel.Empty("Dispatch contracts not found. Ensure Meditation.IRequest and Meditation.IRequestHandler are referenced.");
        }

        var noRespHandlers = new List<NoResponseHandlerInfo>();
        var respHandlers = new List<ResponseHandlerInfo>();

        foreach (var cls in classes.Distinct(SymbolEqualityComparer.Default))
        {
            if (cls is null || cls is not INamedTypeSymbol named) continue;

            foreach (var iface in named.AllInterfaces)
            {
                if (!iface.IsGenericType) continue;

                var ifaceDef = iface.OriginalDefinition;

                if (SymbolEqualityComparer.Default.Equals(ifaceDef, handlerNoResp))
                {
                    var tReq = iface.TypeArguments[0] as INamedTypeSymbol;
                    if (tReq is null) continue;

                    if (!ImplementsInterfaceOrIs(tReq, requestNoResp)) continue;

                    noRespHandlers.Add(new NoResponseHandlerInfo(
                        HandlerType: named,
                        RequestType: tReq
                    ));
                }
                else if (SymbolEqualityComparer.Default.Equals(ifaceDef, handlerWithResp))
                {
                    var tReq = iface.TypeArguments[0] as INamedTypeSymbol;
                    var tResp = iface.TypeArguments[1];

                    if (tReq is null) continue;

                    if (!ImplementsGenericRequest(tReq, requestWithResp)) continue;

                    respHandlers.Add(new ResponseHandlerInfo(
                        HandlerType: named,
                        RequestType: tReq,
                        ResponseType: tResp
                    ));
                }
            }
        }

        noRespHandlers = noRespHandlers
            .GroupBy(h => h.RequestType, SymbolEqualityComparer.Default)
            .Select(g => g.First())
            .ToList();

        respHandlers = respHandlers
            .GroupBy(h => h.RequestType, SymbolEqualityComparer.Default)
            .Select(g => g.First())
            .ToList();

        return new DispatchModel(
            EmptyReason: null,
            NoResponseHandlers: noRespHandlers,
            ResponseHandlers: respHandlers
        );
    }

    private static bool ImplementsInterfaceOrIs(INamedTypeSymbol type, INamedTypeSymbol targetInterface)
    {
        if (SymbolEqualityComparer.Default.Equals(type, targetInterface)) return true;

        foreach (var i in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(i, targetInterface))
                return true;
        }

        return false;
    }

    private static bool ImplementsGenericRequest(INamedTypeSymbol requestType, INamedTypeSymbol requestGenericDef)
    {
        foreach (var i in requestType.AllInterfaces)
        {
            if (i.IsGenericType && SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, requestGenericDef))
                return true;
        }

        return false;
    }

    private static string GenerateDispatcherSource(DispatchModel model)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using global::System;");
        sb.AppendLine("using global::System.Threading;");
        sb.AppendLine("using global::System.Threading.Tasks;");
        sb.AppendLine("using global::System.Collections.Generic;");
        sb.AppendLine("using global::System.Linq;");
        sb.AppendLine();
        sb.AppendLine("namespace Meditation");
        sb.AppendLine("{");

        if (model.EmptyReason is not null)
        {
            sb.AppendLine("#warning " + model.EmptyReason.Replace("\n", " "));
            sb.AppendLine("}");
            return sb.ToString();
        }

        sb.AppendLine("  public interface IDispatcher");
        sb.AppendLine("  {");
        sb.AppendLine("    Task Dispatch(global::Meditation.IRequest request, CancellationToken ct = default);");
        sb.AppendLine("    Task<TResponse> Dispatch<TResponse>(global::Meditation.IRequest<TResponse> request, global::System.Threading.CancellationToken ct = default);");
        sb.AppendLine("  }");
        sb.AppendLine();

        sb.AppendLine("  sealed public class Dispatcher : global::Meditation.IDispatcher");
        sb.AppendLine("  {");

        sb.AppendLine("    private readonly global::Meditation.IInterceptor[] _interceptors;");

        var allHandlers = model.NoResponseHandlers
            .Select(h => h.HandlerType)
            .Concat(model.ResponseHandlers.Select(h => h.HandlerType))
            .Distinct(SymbolEqualityComparer.Default)
            .ToList();

        foreach (var ht in allHandlers)
        {
            if (ht is null || ht is not INamedTypeSymbol named) continue;

            var fieldName = "_" + ToCamel(SafeName(named));
            sb.Append("    private readonly ");
            sb.Append(FullyQualified(ht));
            sb.Append(" ");
            sb.Append(fieldName);
            sb.AppendLine(";");
        }

        sb.AppendLine();

        sb.Append("    public Dispatcher(global::System.Collections.Generic.IEnumerable<global::Meditation.IInterceptor>? interceptors");
        if (allHandlers.Count > 0)
        {
            sb.Append(", ");
            sb.Append(string.Join(", ", allHandlers.Select(ht => $"{FullyQualified(ht)} {ToCamel(SafeName(ht as INamedTypeSymbol))}")));
        }
        sb.AppendLine(")");
        sb.AppendLine("    {");
        sb.AppendLine("      _interceptors = interceptors?.ToArray() ?? global::System.Array.Empty<global::Meditation.IInterceptor>();");

        foreach (var ht in allHandlers)
        {
            if (ht is null || ht is not INamedTypeSymbol named) continue;

            var camel = ToCamel(SafeName(named));
            var fieldName = "_" + camel;
            sb.Append("      ");
            sb.Append(fieldName);
            sb.Append(" = ");
            sb.Append(camel);
            sb.AppendLine(" ?? throw new ArgumentNullException(nameof(" + camel + "));");
        }
        sb.AppendLine("    }");
        sb.AppendLine();
        
        sb.AppendLine("    private async Task Before(object request)");
        sb.AppendLine("    {");
        sb.AppendLine("      for (var i = 0; i < _interceptors.Length; i++) await _interceptors[i].OnRequestAsync(request);");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    private async Task After(object request, object? response)");
        sb.AppendLine("    {");
        sb.AppendLine("      for (var i = 0; i < _interceptors.Length; i++) await _interceptors[i].OnResponseAsync(request, response);");
        sb.AppendLine("    }");
        sb.AppendLine();
        
        sb.AppendLine("    public async Task Dispatch(global::Meditation.IRequest request, global::System.Threading.CancellationToken ct = default)");
        sb.AppendLine("    {");
        sb.AppendLine("      if (request is null) throw new ArgumentNullException(nameof(request));");
        sb.AppendLine("      await Before(request);");
        sb.AppendLine("      try");
        sb.AppendLine("      {");
        sb.AppendLine("        await (request switch");
        sb.AppendLine("        {");

        var hasNoResponseHandlers = false;
        foreach (var h in model.NoResponseHandlers.OrderBy(h => SafeName(h.RequestType), StringComparer.Ordinal))
        {
            hasNoResponseHandlers = true;
            var req = FullyQualified(h.RequestType);
            var handlerField = "_" + ToCamel(SafeName(h.HandlerType));

            sb.Append("          ");
            sb.Append(req);
            sb.Append(" typed => ");
            sb.Append(handlerField);
            sb.Append(".HandleAsync(typed, ct),");
            sb.AppendLine();
        }

        if (hasNoResponseHandlers)
        {
            sb.AppendLine("          _ => throw new InvalidOperationException($\"No handler registered for request type {request.GetType().FullName}.\")");
            sb.AppendLine("        }).ConfigureAwait(false);");
        }
        else
        {
            sb.AppendLine("          _ => Task.FromException(new InvalidOperationException($\"No handler registered for request type {request.GetType().FullName}.\"))");
            sb.AppendLine("        }).ConfigureAwait(false);");
        }
        sb.AppendLine("      }");
        sb.AppendLine("      finally");
        sb.AppendLine("      {");
        sb.AppendLine("        await After(request, null);");
        sb.AppendLine("      }");
        sb.AppendLine("    }");
        sb.AppendLine();
        
        sb.AppendLine("    public async Task<TResponse> Dispatch<TResponse>(global::Meditation.IRequest<TResponse> request, global::System.Threading.CancellationToken ct = default)");
        sb.AppendLine("    {");
        sb.AppendLine("      if (request is null) throw new ArgumentNullException(nameof(request));");
        sb.AppendLine("      await Before(request);");
        sb.AppendLine("      try");
        sb.AppendLine("      {");
        sb.AppendLine("        var result = await (request switch");
        sb.AppendLine("        {");

        var hasResponseHandlers = false;
        foreach (var h in model.ResponseHandlers.OrderBy(h => SafeName(h.RequestType), StringComparer.Ordinal))
        {
            hasResponseHandlers = true;
            var req = FullyQualified(h.RequestType);
            var handlerField = "_" + ToCamel(SafeName(h.HandlerType));

            sb.Append("          ");
            sb.Append(req);
            sb.Append(" typed => (Task<TResponse>)(object)");
            sb.Append(handlerField);
            sb.Append(".HandleAsync(typed, ct),");
            sb.AppendLine();
        }

        if (hasResponseHandlers)
        {
            sb.AppendLine("          _ => throw new InvalidOperationException($\"No handler registered for request type {request.GetType().FullName}.\")");
            sb.AppendLine("        }).ConfigureAwait(false);");
        }
        else
        {
            sb.AppendLine("          _ => Task.FromException<TResponse>(new InvalidOperationException($\"No handler registered for request type {request.GetType().FullName}.\"))");
            sb.AppendLine("        }).ConfigureAwait(false);");
        }
        sb.AppendLine();
        sb.AppendLine("        await After(request, result);");
        sb.AppendLine("        return result;");
        sb.AppendLine("      }");
        sb.AppendLine("      catch");
        sb.AppendLine("      {");
        sb.AppendLine("        // NOTE: still call After even on exceptions, with null response");
        sb.AppendLine("        await After(request, null);");
        sb.AppendLine("        throw;");
        sb.AppendLine("      }");
        sb.AppendLine("    }");

        sb.AppendLine("  }"); // class
        sb.AppendLine("}");   // namespace

        return sb.ToString();
    }

    private static string FullyQualified(ISymbol symbol)
    {
        return "global::" + symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", "");
    }

    private static string SafeName(INamedTypeSymbol symbol) => symbol.Name;

    private static string ToCamel(string name)
        => string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);

    sealed private record DispatchModel(
        string? EmptyReason,
        List<NoResponseHandlerInfo> NoResponseHandlers,
        List<ResponseHandlerInfo> ResponseHandlers)
    {
        public static DispatchModel Empty(string reason) => new(reason, new(), new());
    }

    sealed private record NoResponseHandlerInfo(INamedTypeSymbol HandlerType, INamedTypeSymbol RequestType);

    sealed private record ResponseHandlerInfo(INamedTypeSymbol HandlerType, INamedTypeSymbol RequestType, ITypeSymbol ResponseType);
}
