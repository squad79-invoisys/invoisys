using InvoiSys.Api.Security;
using InvoiSys.Application.Coletas;
using InvoiSys.Application.Coletas.ConsultarColeta;
using InvoiSys.Application.Coletas.ExecutarColetaManual;
using InvoiSys.Application.Coletas.ListarColetas;
using InvoiSys.Application.Common.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Swashbuckle.AspNetCore.Annotations;

namespace InvoiSys.Api.Controllers.Publica;

[ApiController]
[Route("api/v1/coletas")]
[Authorize(AuthenticationSchemes = PoliticasApiPublica.Esquema, Policy = PoliticasApiPublica.Leitura)]
[ApiExplorerSettings(GroupName = "publica")]
[EnableRateLimiting("ApiPublica")]
public sealed class ColetasPublicasController(
    IExecutarColetaManualUseCase executarColetaManualUseCase,
    IConsultarColetaUseCase consultarColetaUseCase,
    IListarColetasUseCase listarColetasUseCase) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(
        Summary = "Lista o histórico de coletas",
        Description = "Retorna as execuções de coleta da sua empresa com paginação e filtros. Requer o escopo de leitura.",
        OperationId = "ListarColetasPublico",
        Tags = ["Coletas"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Coletas listadas com sucesso.", typeof(ApiResponse<PagedResponse<ExecucaoColetaResponse>>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ListarAsync(
        [FromQuery] ListarColetasRequest request,
        CancellationToken cancellationToken)
    {
        var response = await listarColetasUseCase.Execute(request, cancellationToken);

        return Ok(ApiResponse<PagedResponse<ExecucaoColetaResponse>>.Ok(
            "Coletas listadas com sucesso.",
            response));
    }

    [HttpGet("{id:guid}")]
    [SwaggerOperation(
        Summary = "Consulta uma execução de coleta",
        Description = "Retorna os dados de uma execução de coleta da sua empresa. Requer o escopo de leitura.",
        OperationId = "ConsultarColetaPublico",
        Tags = ["Coletas"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Coleta consultada com sucesso.", typeof(ApiResponse<ExecucaoColetaResponse>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Coleta não encontrada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ConsultarPorIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await consultarColetaUseCase.Execute(id, cancellationToken);

        return Ok(ApiResponse<ExecucaoColetaResponse>.Ok(
            "Coleta consultada com sucesso.",
            response));
    }

    [HttpPost("fontes/{fonteId:guid}/executar")]
    [Authorize(AuthenticationSchemes = PoliticasApiPublica.Esquema, Policy = PoliticasApiPublica.Escrita)]
    [SwaggerOperation(
        Summary = "Executa uma coleta manual",
        Description = "Executa imediatamente o coletor configurado para uma fonte da sua empresa e retorna o resultado da execução. Requer chave com o escopo de escrita.",
        OperationId = "ExecutarColetaManualPublico",
        Tags = ["Coletas"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Coleta executada com sucesso.", typeof(ApiResponse<ExecucaoColetaResponse>))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "A coleta não pôde ser executada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Fonte não encontrada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ExecutarManualAsync(
        Guid fonteId,
        CancellationToken cancellationToken)
    {
        var response = await executarColetaManualUseCase.ExecutarAsync(fonteId, cancellationToken);

        return Ok(ApiResponse<ExecucaoColetaResponse>.Ok(
            "Coleta executada com sucesso.",
            response));
    }
}
