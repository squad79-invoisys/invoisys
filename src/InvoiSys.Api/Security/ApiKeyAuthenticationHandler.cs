using System.Security.Claims;
using System.Text.Encodings.Web;
using InvoiSys.Application.ApiKeys;
using InvoiSys.Application.Common.Responses;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace InvoiSys.Api.Security;

/// <summary>
/// Autentica requisições da API pública e do MCP pela chave de API, enviada em
/// <c>X-Api-Key: isk_...</c> ou <c>Authorization: Bearer isk_...</c> (formato
/// usado pelos clientes MCP). Sem chave na requisição não opina (NoResult),
/// para não interferir no JWT, que continua sendo o esquema padrão.
/// </summary>
public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IApiKeyService apiKeyService)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string HeaderApiKey = "X-Api-Key";
    public const string PrefixoChave = "isk_";

    private const string PrefixoBearer = "Bearer ";
    private const string MensagemNaoAutenticado =
        "Chave de API ausente, inválida, revogada ou expirada.";
    private const string MensagemSemEscopo =
        "A chave de API não tem o escopo necessário para esta operação.";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!TentarLerChave(Request.Headers, out var chave, out var erro))
            return erro is null ? AuthenticateResult.NoResult() : AuthenticateResult.Fail(erro);

        var validada = await apiKeyService.ValidarAsync(chave, Context.RequestAborted);
        if (validada is null)
            return AuthenticateResult.Fail(MensagemNaoAutenticado);

        var principal = CriarPrincipal(validada, Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.Append(HeaderNames.WWWAuthenticate, $"{Scheme.Name} header=\"{HeaderApiKey}\"");
        await Response.WriteAsJsonAsync(
            ApiResponse<object?>.Erro(MensagemNaoAutenticado),
            Context.RequestAborted);
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        await Response.WriteAsJsonAsync(
            ApiResponse<object?>.Erro(MensagemSemEscopo),
            Context.RequestAborted);
    }

    /// <summary>
    /// Lê a chave dos headers. Devolve falso com <paramref name="erro"/> nulo
    /// quando não há chave (o pedido não é para este esquema) e com mensagem
    /// quando há uma tentativa malformada.
    /// </summary>
    private static bool TentarLerChave(
        IHeaderDictionary headers,
        out string chave,
        out string? erro)
    {
        chave = string.Empty;
        erro = null;

        if (headers.TryGetValue(HeaderApiKey, out var valores))
        {
            if (valores.Count != 1 || string.IsNullOrWhiteSpace(valores[0]))
            {
                erro = "Header X-Api-Key inválido.";
                return false;
            }

            var valor = valores[0]!.Trim();
            if (!valor.StartsWith(PrefixoChave, StringComparison.Ordinal))
            {
                erro = MensagemNaoAutenticado;
                return false;
            }

            chave = valor;
            return true;
        }

        // Bearer com outro conteúdo é um JWT: fica para o esquema padrão.
        var authorization = headers.Authorization;
        if (authorization.Count != 1)
            return false;

        var cabecalho = authorization[0];
        if (cabecalho is null ||
            !cabecalho.StartsWith(PrefixoBearer, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var token = cabecalho[PrefixoBearer.Length..].Trim();
        if (!token.StartsWith(PrefixoChave, StringComparison.Ordinal))
            return false;

        chave = token;
        return true;
    }

    private static ClaimsPrincipal CriarPrincipal(ApiKeyValidada validada, string esquema)
    {
        // NameIdentifier é o criador da chave: as invariantes de Fonte e
        // ExecucaoColeta exigem um usuário, e a auditoria mostra "API: <nome>".
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, validada.CriadaPorUsuarioId.ToString()),
            new(ClaimTypes.Email, $"API: {validada.Nome}"),
            new(ClaimTypes.Name, validada.Nome),
            new(InvoiSysClaims.EmpresaId, validada.EmpresaId.ToString()),
            new(InvoiSysClaims.ApiKeyId, validada.Id.ToString())
        };

        claims.AddRange(validada.Escopos
            .Distinct(StringComparer.Ordinal)
            .Select(escopo => new Claim(InvoiSysClaims.Scope, escopo)));

        return new ClaimsPrincipal(new ClaimsIdentity(
            claims,
            esquema,
            ClaimTypes.Name,
            ClaimTypes.Role));
    }
}
