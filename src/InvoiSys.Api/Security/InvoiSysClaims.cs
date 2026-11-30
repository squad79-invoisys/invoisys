using InvoiSys.Application.ApiKeys;

namespace InvoiSys.Api.Security;

/// <summary>Nomes das claims próprias do InvoiSys (JWT de usuário e API Key).</summary>
public static class InvoiSysClaims
{
    /// <summary>Empresa (tenant) do usuário ou da chave. Base do isolamento de dados.</summary>
    public const string EmpresaId = "empresa_id";

    /// <summary>Id da chave de API usada na requisição. Ausente em JWT de usuário.</summary>
    public const string ApiKeyId = "api_key_id";

    /// <summary>Escopo concedido à chave de API. Uma claim por escopo.</summary>
    public const string Scope = "scope";

    /// <summary>Escopo de consulta. Toda chave tem.</summary>
    public const string EscopoLeitura = EscoposApiKey.Leitura;

    /// <summary>Escopo de cadastro de fontes e disparo de coletas.</summary>
    public const string EscopoEscrita = EscoposApiKey.Escrita;
}
