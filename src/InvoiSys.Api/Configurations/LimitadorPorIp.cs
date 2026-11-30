using System.Net;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace InvoiSys.Api.Configurations;

/// <summary>
/// Limite por IP das rotas públicas (<c>/api/v1</c> e <c>/mcp</c>), avaliado antes
/// da autenticação. Outros caminhos não são limitados. Janela fixa por IP.
/// </summary>
public sealed class LimitadorPorIp : IDisposable
{
    private const string ParticaoSemLimite = "fora-da-api-publica";

    private readonly PartitionedRateLimiter<HttpContext> _limiter;

    public LimitadorPorIp(IOptions<ApiPublicaOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var limite = options.Value.RateLimitPorIp;
        _limiter = PartitionedRateLimiter.Create<HttpContext, string>(
            httpContext => ObterParticao(httpContext, limite));
    }

    public RateLimitLease Adquirir(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        return _limiter.AttemptAcquire(httpContext);
    }

    public void Dispose() => _limiter.Dispose();

    /// <summary>
    /// Partição da requisição: uma por IP nas rotas públicas; as demais caem
    /// numa partição sem limite.
    /// </summary>
    public static RateLimitPartition<string> ObterParticao(
        HttpContext httpContext,
        ApiPublicaOptions.RateLimitPorIpOptions limite)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(limite);

        if (!EhRotaPublica(httpContext.Request.Path))
            return RateLimitPartition.GetNoLimiter(ParticaoSemLimite);

        var ip = httpContext.Connection.RemoteIpAddress ?? IPAddress.None;
        return RateLimitPartition.GetFixedWindowLimiter(
            $"ip:{ip}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limite.PermitLimit,
                Window = TimeSpan.FromSeconds(limite.WindowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    }

    public static bool EhRotaPublica(PathString caminho) =>
        caminho.StartsWithSegments("/api/v1", StringComparison.OrdinalIgnoreCase) ||
        caminho.StartsWithSegments("/mcp", StringComparison.OrdinalIgnoreCase);
}
