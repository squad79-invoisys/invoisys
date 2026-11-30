namespace InvoiSys.Application.Empresas.CriarEmpresa;

/// <summary>
/// Cria uma empresa e o primeiro usuário Administrador dela. Uso exclusivo do
/// papel AdministradorPlataforma.
/// </summary>
public interface ICriarEmpresaUseCase
{
    Task<EmpresaCriadaResponse> ExecutarAsync(
        CriarEmpresaRequest request,
        CancellationToken cancellationToken);
}
