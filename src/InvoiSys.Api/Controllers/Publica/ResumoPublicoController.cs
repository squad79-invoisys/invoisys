using InvoiSys.Api.Security;
using InvoiSys.Application.Common.Responses;
using InvoiSys.Application.Dashboard.ObterResumo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Swashbuckle.AspNetCore.Annotations;

namespace InvoiSys.Api.Controllers.Publica;

[ApiController]
[Route("api/v1/resumo")]
[Authorize(AuthenticationSchemes = PoliticasApiPublica.Esquema, Policy = PoliticasApiPublica.Leitura)]
[ApiExplorerSettings(GroupName = "publica")]
[EnableRateLimiting("ApiPublica")]
public sealed class ResumoPublicoController(
    IObterResumoDashboardUseCase obterResumoDashboardUseCase) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(
        Summary = "Obtém o resumo da operação",
        Description = "Retorna os indicadores de fontes, coletas e documentos da sua empresa, além das execuções e dos documentos mais recentes. Requer o escopo de leitura.",
        OperationId = "ObterResumoPublico",
        Tags = ["Resumo"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Resumo obtido com sucesso.", typeof(ApiResponse<ResumoDashboardResponse>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ObterResumoAsync(CancellationToken cancellationToken)
    {
        var response = await obterResumoDashboardUseCase.Execute(cancellationToken);

        return Ok(ApiResponse<ResumoDashboardResponse>.Ok(
            "Resumo obtido com sucesso.",
            response));
    }
}
