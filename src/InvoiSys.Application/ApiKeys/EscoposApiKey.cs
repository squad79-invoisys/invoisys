namespace InvoiSys.Application.ApiKeys;

/// <summary>Escopos que uma chave de API pode receber.</summary>
public static class EscoposApiKey
{
    /// <summary>Consulta de documentos, fontes, coletas e resumo. Toda chave tem.</summary>
    public const string Leitura = "leitura";

    /// <summary>Cadastro e alteração de fontes e disparo de coletas.</summary>
    public const string Escrita = "escrita";

    public static readonly IReadOnlyList<string> Todos = [Leitura, Escrita];
}
