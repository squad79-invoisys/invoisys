using InvoiSys.Application.Empresas;
using InvoiSys.Application.Empresas.AlterarStatusEmpresa;
using InvoiSys.Application.Empresas.CriarEmpresa;
using Refit;
using Responses = InvoiSys.Application.Common.Responses;

namespace InvoiSys.Web.Clients;

public interface IEmpresasClient
{
    [Get("/api/empresas")]
    Task<Responses.ApiResponse<IReadOnlyList<EmpresaResponse>>> ListarAsync(
        CancellationToken cancellationToken = default);

    [Post("/api/empresas")]
    Task<Responses.ApiResponse<EmpresaCriadaResponse>> CriarAsync(
        [Body] CriarEmpresaRequest request,
        CancellationToken cancellationToken = default);

    [Patch("/api/empresas/{id}/status")]
    Task<Responses.ApiResponse<EmpresaResponse>> AlterarStatusAsync(
        Guid id,
        [Body] AlterarStatusEmpresaRequest request,
        CancellationToken cancellationToken = default);
}
