namespace InvoiSys.Api.Security;

/// <summary>Esquema de autenticação e policies de autorização da API pública e do MCP.</summary>
public static class PoliticasApiPublica
{
    /// <summary>Esquema de autenticação por chave de API (X-Api-Key ou Bearer isk_...).</summary>
    public const string Esquema = "ApiKey";

    /// <summary>Exige chave de API válida com o escopo de leitura.</summary>
    public const string Leitura = "ApiPublicaLeitura";

    /// <summary>Exige chave de API válida com o escopo de escrita.</summary>
    public const string Escrita = "ApiPublicaEscrita";
}
