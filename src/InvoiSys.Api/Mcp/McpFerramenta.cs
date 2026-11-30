using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using InvoiSys.Api.Security;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Domain.Exceptions;
using ModelContextProtocol;

namespace InvoiSys.Api.Mcp;

/// <summary>
/// Apoio comum das ferramentas MCP: serialização JSON compacta, tradução de
/// exceções em <see cref="McpException"/> e checagem do escopo de escrita.
/// </summary>
public static class McpFerramenta
{
    private static readonly JsonSerializerOptions OpcoesJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ParaJson<T>(T valor) => JsonSerializer.Serialize(valor, OpcoesJson);

    /// <summary>Executa o caso de uso traduzindo exceções de negócio em erro de ferramenta.</summary>
    public static async Task<string> ExecutarAsync<T>(Func<Task<T>> acao)
    {
        try
        {
            return ParaJson(await acao());
        }
        catch (Exception exception) when (Traduzir(exception) is { } mcp)
        {
            throw mcp;
        }
    }

    /// <summary>
    /// Converte as exceções conhecidas (mesmas do ApiExceptionFilter) em
    /// <see cref="McpException"/> com a mensagem amigável; nulo para as demais.
    /// </summary>
    public static McpException? Traduzir(Exception exception) => exception switch
    {
        McpException mcp => mcp,
        ValidationException validacao => new McpException(string.Join(
            " ",
            validacao.Errors.Select(erro => erro.ErrorMessage).Distinct())),
        InvoiSysException projeto => new McpException(string.Join(" ", projeto.GetErrors())),
        DomainException dominio => new McpException(dominio.Message),
        _ => null
    };

    /// <summary>Exige a claim scope=escrita; chaves só de leitura recebem erro claro.</summary>
    public static void ExigirEscrita(ClaimsPrincipal? usuario)
    {
        if (usuario?.HasClaim(InvoiSysClaims.Scope, InvoiSysClaims.EscopoEscrita) == true)
            return;

        throw new McpException(
            "Esta ferramenta exige uma API Key com o escopo 'escrita'. " +
            "A chave atual tem apenas o escopo 'leitura'.");
    }

    public static TEnum? ParseEnum<TEnum>(string? valor, string parametro)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(valor))
            return null;

        if (Enum.TryParse<TEnum>(valor, ignoreCase: true, out var resultado)
            && Enum.IsDefined(resultado))
            return resultado;

        throw new McpException(
            $"Valor inválido para '{parametro}': '{valor}'. " +
            $"Valores aceitos: {string.Join(", ", Enum.GetNames<TEnum>())}.");
    }
}
