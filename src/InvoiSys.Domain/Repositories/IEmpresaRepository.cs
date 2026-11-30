using InvoiSys.Domain.Entities;

namespace InvoiSys.Domain.Repositories;

public interface IEmpresaRepository
{
    Task<Empresa?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Empresa>> ListarAsync(CancellationToken cancellationToken);

    Task<bool> ExisteComDocumentoAsync(string documento, CancellationToken cancellationToken);

    Task AdicionarAsync(Empresa empresa, CancellationToken cancellationToken);
}
