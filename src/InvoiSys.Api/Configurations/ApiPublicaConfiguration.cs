using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using InvoiSys.Api.Security;
using InvoiSys.Application.Common.Responses;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace InvoiSys.Api.Configurations;

/// <summary>
/// Configuração da API pública (/api/v1) e do MCP: rate limiting por chave de
/// API. A autenticação por chave e as policies ficam em
/// <see cref="AuthenticationConfiguration"/>. Já ligado no Program.cs.
/// </summary>
public static class ApiPublicaConfiguration
{
    /// <summary>
    /// Policy de rate limit dos endpoints públicos. Use
    /// <c>[EnableRateLimiting(ApiPublicaConfiguration.PoliticaRateLimit)]</c> nos
    /// controllers públicos e <c>.RequireRateLimiting(...)</c> no MCP.
    /// </summary>
    public const string PoliticaRateLimit = "ApiPublica";

    public static IServiceCollection AddApiPublica(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<ApiPublicaOptions>()
            .Bind(configuration.GetSection(ApiPublicaOptions.SectionName))
            .Validate(
                options => options.RateLimit.PermitLimit > 0 &&
                    options.RateLimit.WindowSeconds > 0,
                "ApiPublica:RateLimit:PermitLimit e WindowSeconds devem ser positivos.")
            .Validate(
                options => options.RateLimitPorIp.PermitLimit > 0 &&
                    options.RateLimitPorIp.WindowSeconds > 0,
                "ApiPublica:RateLimitPorIp:PermitLimit e WindowSeconds devem ser positivos.")
            .ValidateOnStart();

        services.AddSingleton<LimitadorPorIp>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = ResponderLimiteExcedidoAsync;

            options.AddPolicy(PoliticaRateLimit, httpContext =>
            {
                var limite = httpContext.RequestServices
                    .GetRequiredService<IOptions<ApiPublicaOptions>>()
                    .Value.RateLimit;

                return RateLimitPartition.GetFixedWindowLimiter(
                    ObterParticao(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limite.PermitLimit,
                        Window = TimeSpan.FromSeconds(limite.WindowSeconds),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
        });

        return services;
    }

    /// <summary>
    /// Limite por IP das rotas públicas (<c>/api/v1</c> e <c>/mcp</c>). Deve ser
    /// chamado antes de <c>UseAuthentication</c>: assim chaves inválidas, que
    /// nunca chegam ao limite por chave, também gastam a cota do IP e não dá
    /// para varrer prefixos de chave sem ser contido.
    /// </summary>
    public static WebApplication UseApiPublicaPreAutenticacao(this WebApplication app)
    {
        var limitador = app.Services.GetRequiredService<LimitadorPorIp>();

        app.Use(async (httpContext, next) =>
        {
            using var lease = limitador.Adquirir(httpContext);
            if (!lease.IsAcquired)
            {
                await EscreverLimiteExcedidoAsync(
                    httpContext.Response,
                    lease,
                    "Limite de requisições por IP excedido. Tente novamente em instantes.",
                    httpContext.RequestAborted);
                return;
            }

            await next(httpContext);
        });

        return app;
    }

    /// <summary>
    /// Middlewares da API pública por chave. Roda depois de UseAuthentication/UseAuthorization,
    /// porque o rate limiter particiona pela chave autenticada.
    /// </summary>
    public static WebApplication UseApiPublica(this WebApplication app)
    {
        app.UseRateLimiter();
        return app;
    }

    /// <summary>
    /// Cada chave tem a sua cota. Sem chave autenticada (não deveria chegar
    /// aqui, já que a autorização roda antes), a cota é por IP.
    /// </summary>
    public static string ObterParticao(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var apiKeyId = httpContext.User.FindFirstValue(InvoiSysClaims.ApiKeyId);
        if (!string.IsNullOrEmpty(apiKeyId))
            return $"chave:{apiKeyId}";

        var ip = httpContext.Connection.RemoteIpAddress ?? IPAddress.None;
        return $"ip:{ip}";
    }

    private static ValueTask ResponderLimiteExcedidoAsync(
        OnRejectedContext context,
        CancellationToken cancellationToken) =>
        EscreverLimiteExcedidoAsync(
            context.HttpContext.Response,
            context.Lease,
            "Limite de requisições da chave de API excedido. Tente novamente em instantes.",
            cancellationToken);

    private static async ValueTask EscreverLimiteExcedidoAsync(
        HttpResponse response,
        RateLimitLease lease,
        string mensagem,
        CancellationToken cancellationToken)
    {
        response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds))
                .ToString(CultureInfo.InvariantCulture);
        }

        await response.WriteAsJsonAsync(
            ApiResponse<object?>.Erro(mensagem),
            cancellationToken);
    }
}

/// <summary>Seção <c>ApiPublica</c> do appsettings.</summary>
public sealed class ApiPublicaOptions
{
    public const string SectionName = "ApiPublica";

    public RateLimitOptions RateLimit { get; set; } = new();

    public RateLimitPorIpOptions RateLimitPorIp { get; set; } = new();

    /// <summary>
    /// Teto por IP nas rotas públicas, aplicado antes da autenticação. É bem
    /// mais alto que o limite por chave: serve para conter tentativas de chave
    /// inválida e abuso, não para a cota normal de um cliente.
    /// </summary>
    public sealed class RateLimitPorIpOptions
    {
        public int PermitLimit { get; set; } = 300;

        public int WindowSeconds { get; set; } = 60;
    }

    public sealed class RateLimitOptions
    {
        /// <summary>Requisições permitidas por chave em cada janela.</summary>
        public int PermitLimit { get; set; } = 120;

        /// <summary>Tamanho da janela fixa, em segundos.</summary>
        public int WindowSeconds { get; set; } = 60;
    }
}
