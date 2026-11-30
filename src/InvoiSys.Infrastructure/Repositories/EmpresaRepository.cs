using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Repositories;
using InvoiSys.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InvoiSys.Infrastructure.Repositories;

public sealed class EmpresaRepository(
    ApplicationDbContext dbContext) : IEmpresaRepository
{
    public Task<Empresa?> ObterPorIdAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        dbContext.Empresas.FirstOrDefaultAsync(
            empresa => empresa.Id == id,
            cancellationToken);

    public async Task<IReadOnlyList<Empresa>> ListarAsync(
        CancellationToken cancellationToken) =>
        await dbContext.Empresas
            .AsNoTracking()
            .OrderBy(empresa => empresa.Nome)
            .ToListAsync(cancellationToken);

    public Task<bool> ExisteComDocumentoAsync(
        string documento,
        CancellationToken cancellationToken) =>
        dbContext.Empresas
            .AsNoTracking()
            .AnyAsync(empresa => empresa.Documento == documento, cancellationToken);

    public Task AdicionarAsync(
        Empresa empresa,
        CancellationToken cancellationToken) =>
        dbContext.Empresas.AddAsync(empresa, cancellationToken).AsTask();
}
