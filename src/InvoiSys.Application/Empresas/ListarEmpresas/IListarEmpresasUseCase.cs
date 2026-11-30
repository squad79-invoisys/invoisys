namespace InvoiSys.Application.Empresas.ListarEmpresas;

/// <summary>Lista todas as empresas da plataforma. Uso exclusivo do papel AdministradorPlataforma.</summary>
public interface IListarEmpresasUseCase
{
    Task<IReadOnlyList<EmpresaResponse>> ExecutarAsync(CancellationToken cancellationToken);
}
