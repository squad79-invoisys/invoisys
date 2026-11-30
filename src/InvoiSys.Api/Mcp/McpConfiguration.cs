using InvoiSys.Api.Mcp.Tools;
using InvoiSys.Api.Security;
using Microsoft.AspNetCore.Cors;
using ModelContextProtocol.Protocol;

namespace InvoiSys.Api.Mcp;

/// <summary>
/// Servidor MCP (HTTP em /mcp, autenticado por API Key). Já ligado no Program.cs.
/// </summary>
public static class McpConfiguration
{
    public const string Rota = "/mcp";

    /// <summary>Nome da policy de rate limit registrada em ApiPublicaConfiguration.</summary>
    private const string PolicyRateLimit = "ApiPublica";

    public static IServiceCollection AddMcpConfiguration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddHttpContextAccessor();
        services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = "invoisys", Version = "1.0.0" };
                options.ServerInstructions =
                    "Servidor do InvoiSys, plataforma de coleta de documentos fiscais e tributários. " +
                    "Consulte documentos, anexos, fontes e coletas da sua empresa. " +
                    "As ferramentas criar_fonte, alterar_status_fonte e executar_coleta exigem " +
                    "uma API Key com escopo de escrita.";
            })
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<DocumentosTools>()
            .WithTools<FontesTools>()
            .WithTools<ColetasTools>();

        return services;
    }

    public static WebApplication MapMcpConfiguration(this WebApplication app)
    {
        // Integração servidor-a-servidor: o endpoint não usa a policy CORS com credenciais.
        app.MapMcp(Rota)
            .RequireAuthorization(PoliticasApiPublica.Leitura)
            .RequireRateLimiting(PolicyRateLimit)
            .WithMetadata(new DisableCorsAttribute());

        return app;
    }
}
