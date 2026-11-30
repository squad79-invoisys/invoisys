namespace InvoiSys.Application.ApiKeys;

/// <summary>Dados públicos de uma chave de API. Nunca inclui o segredo.</summary>
/// <param name="Prefixo">Identificador visível da chave (parte de <c>isk_&lt;prefixo&gt;_...</c>).</param>
public sealed record ApiKeyResponse(
    Guid Id,
    string Nome,
    string Prefixo,
    IReadOnlyList<string> Escopos,
    DateTimeOffset CriadaEm,
    Guid CriadaPorUsuarioId,
    DateTimeOffset? ExpiraEm,
    DateTimeOffset? RevogadaEm,
    DateTimeOffset? UltimoUsoEm);
