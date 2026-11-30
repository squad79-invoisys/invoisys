using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;

namespace InvoiSys.Domain.Repositories;

public interface IFonteRepository
{
    Task<IReadOnlyList<Guid>> ListarIdsAtivasVencidasAsync(
        DateTimeOffset agoraUtc,
        CancellationToken cancellationToken);
    Task AdicionarAsync(Fonte fonte, CancellationToken cancellationToken);
    Task<Fonte?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Fonte> Itens, int Total)> ListarAsync(
        int pagina,
        int tamanhoPagina,
        TipoFonte? tipo,
        StatusFonte? status,
        string? contexto,
        string? busca,
        CancellationToken cancellationToken);

    /// <summary>
    /// Lista as fontes do filtro sem paginação, para gerar o arquivo de exportação.
    /// </summary>
    Task<IReadOnlyList<Fonte>> ListarParaExportacaoAsync(
        TipoFonte? tipo,
        StatusFonte? status,
        string? contexto,
        string? busca,
        int limite,
        CancellationToken cancellationToken);
}
