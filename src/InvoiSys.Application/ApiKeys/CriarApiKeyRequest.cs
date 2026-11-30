namespace InvoiSys.Application.ApiKeys;

/// <summary>Dados para criar uma chave de API.</summary>
/// <param name="Nome">Nome para identificar a integração (ex.: "ERP Financeiro").</param>
/// <param name="Escopos">Valores de <see cref="EscoposApiKey"/>. "leitura" é sempre incluído.</param>
/// <param name="ExpiraEm">Validade opcional; sem valor, a chave vale até ser revogada.</param>
public sealed record CriarApiKeyRequest(
    string Nome,
    IReadOnlyList<string> Escopos,
    DateTimeOffset? ExpiraEm);
