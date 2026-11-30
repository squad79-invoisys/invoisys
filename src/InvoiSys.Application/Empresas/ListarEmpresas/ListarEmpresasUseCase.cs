using InvoiSys.Domain.Repositories;

namespace InvoiSys.Application.Empresas.ListarEmpresas;

public sealed class ListarEmpresasUseCase(
    IEmpresaRepository empresaRepository) : IListarEmpresasUseCase
{
    public async Task<IReadOnlyList<EmpresaResponse>> ExecutarAsync(
        CancellationToken cancellationToken)
    {
        var empresas = await empresaRepository.ListarAsync(cancellationToken);

        return empresas.Select(EmpresaResponse.FromEntity).ToList();
    }
}
