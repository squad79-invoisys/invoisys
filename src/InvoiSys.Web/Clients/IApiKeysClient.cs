using InvoiSys.Application.ApiKeys;
using Refit;
using Responses = InvoiSys.Application.Common.Responses;

namespace InvoiSys.Web.Clients;

public interface IApiKeysClient
{
    [Get("/api/api-keys")]
    Task<Responses.ApiResponse<IReadOnlyList<ApiKeyResponse>>> ListarAsync(
        CancellationToken cancellationToken = default);

    [Post("/api/api-keys")]
    Task<Responses.ApiResponse<ApiKeyCriadaResponse>> CriarAsync(
        [Body] CriarApiKeyRequest request,
        CancellationToken cancellationToken = default);

    [Delete("/api/api-keys/{id}")]
    Task<Responses.ApiResponse<ApiKeyResponse>> RevogarAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
