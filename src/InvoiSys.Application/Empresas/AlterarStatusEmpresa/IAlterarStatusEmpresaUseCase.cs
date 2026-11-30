namespace InvoiSys.Application.Empresas.AlterarStatusEmpresa;

/// <summary>
/// Ativa ou desativa uma empresa. Empresa inativa não faz login nem usa
/// chaves de API. Uso exclusivo do papel AdministradorPlataforma.
/// </summary>
public interface IAlterarStatusEmpresaUseCase
{
    Task<EmpresaResponse> ExecutarAsync(
        Guid empresaId,
        AlterarStatusEmpresaRequest request,
        CancellationToken cancellationToken);
}
