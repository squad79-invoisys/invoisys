using InvoiSys.Application.ApiKeys;
using InvoiSys.Application.Common.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace InvoiSys.Api.Controllers;

/// <summary>
/// Gerenciamento das chaves de API da empresa pela interface web. Autenticado
/// por JWT de usuário (esquema padrão); uma chave de API não acessa estas rotas.
/// </summary>
[ApiController]
[Route("api/api-keys")]
[Authorize(Roles = "Administrador")]
public sealed class ApiKeysController(
    IApiKeyService apiKeyService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(
        Summary = "Lista as chaves de API",
        Description = "Lista as chaves de API da empresa do usuário, sem o segredo.",
        OperationId = "ListarApiKeys",
        Tags = ["Chaves de API"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Chaves listadas com sucesso.",
        typeof(ApiResponse<IReadOnlyList<ApiKeyResponse>>))]
    public async Task<IActionResult> ListarAsync(CancellationToken cancellationToken)
    {
        var response = await apiKeyService.ListarAsync(cancellationToken);

        return Ok(ApiResponse<IReadOnlyList<ApiKeyResponse>>.Ok(
            "Chaves listadas com sucesso.",
            response));
    }

    [HttpPost]
    [SwaggerOperation(
        Summary = "Cria uma chave de API",
        Description = "Cria uma chave para a empresa do usuário. O escopo de leitura é sempre " +
                      "incluído. A chave completa aparece só nesta resposta e não pode ser " +
                      "recuperada depois.",
        OperationId = "CriarApiKey",
        Tags = ["Chaves de API"])]
    [SwaggerResponse(
        StatusCodes.Status201Created,
        "Chave criada com sucesso.",
        typeof(ApiResponse<ApiKeyCriadaResponse>))]
    [SwaggerResponse(
        StatusCodes.Status400BadRequest,
        "Nome, escopos ou validade inválidos.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> CriarAsync(
        [FromBody] CriarApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        var response = await apiKeyService.CriarAsync(request, cancellationToken);

        // A resposta carrega o segredo: não pode ficar em cache de proxy ou navegador.
        Response.Headers.CacheControl = "no-store";

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<ApiKeyCriadaResponse>.Ok(
                "Chave criada com sucesso. Guarde-a agora: ela não será exibida novamente.",
                response));
    }

    [HttpDelete("{id:guid}")]
    [SwaggerOperation(
        Summary = "Revoga uma chave de API",
        Description = "Revoga a chave imediatamente. Requisições feitas com ela passam a receber 401.",
        OperationId = "RevogarApiKey",
        Tags = ["Chaves de API"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Chave revogada com sucesso.",
        typeof(ApiResponse<ApiKeyResponse>))]
    [SwaggerResponse(
        StatusCodes.Status404NotFound,
        "Chave não encontrada.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> RevogarAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await apiKeyService.RevogarAsync(id, cancellationToken);

        return Ok(ApiResponse<ApiKeyResponse>.Ok(
            "Chave revogada com sucesso.",
            response));
    }
}
