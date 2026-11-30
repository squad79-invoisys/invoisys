using InvoiSys.Api.Security;
using InvoiSys.Application.Common.Responses;
using InvoiSys.Application.Fontes;
using InvoiSys.Application.Fontes.AlterarStatusFonte;
using InvoiSys.Application.Fontes.AtualizarFonte;
using InvoiSys.Application.Fontes.ConsultarFonte;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Application.Fontes.ListarFontes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Swashbuckle.AspNetCore.Annotations;

namespace InvoiSys.Api.Controllers.Publica;

[ApiController]
[Route("api/v1/fontes")]
[Authorize(AuthenticationSchemes = PoliticasApiPublica.Esquema, Policy = PoliticasApiPublica.Leitura)]
[ApiExplorerSettings(GroupName = "publica")]
[EnableRateLimiting("ApiPublica")]
public sealed class FontesPublicasController(
    ICriarFonteUseCase criarFonteUseCase,
    IConsultarFonteUseCase consultarFonteUseCase,
    IListarFontesUseCase listarFontesUseCase,
    IAtualizarFonteUseCase atualizarFonteUseCase,
    IAlterarStatusFonteUseCase alterarStatusFonteUseCase) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(
        Summary = "Lista as fontes",
        Description = "Retorna as fontes da sua empresa com paginação e filtros opcionais. Requer o escopo de leitura.",
        OperationId = "ListarFontesPublico",
        Tags = ["Fontes"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Fontes listadas com sucesso.", typeof(ApiResponse<PagedResponse<FonteResponse>>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ListarAsync(
        [FromQuery] ListarFontesRequest request,
        CancellationToken cancellationToken)
    {
        var response = await listarFontesUseCase.Execute(request, cancellationToken);

        return Ok(ApiResponse<PagedResponse<FonteResponse>>.Ok(
            "Fontes listadas com sucesso.",
            response));
    }

    [HttpGet("{id:guid}")]
    [SwaggerOperation(
        Summary = "Consulta uma fonte",
        Description = "Retorna os dados de uma fonte da sua empresa pelo identificador. Requer o escopo de leitura.",
        OperationId = "ConsultarFontePublico",
        Tags = ["Fontes"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Fonte consultada com sucesso.", typeof(ApiResponse<FonteResponse>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Fonte não encontrada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ConsultarPorIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await consultarFonteUseCase.Execute(id, cancellationToken);

        return Ok(ApiResponse<FonteResponse>.Ok(
            "Fonte consultada com sucesso.",
            response));
    }

    [HttpPost]
    [Authorize(AuthenticationSchemes = PoliticasApiPublica.Esquema, Policy = PoliticasApiPublica.Escrita)]
    [SwaggerOperation(
        Summary = "Cadastra uma nova fonte",
        Description = "Cadastra uma fonte de informação para as rotinas de coleta da sua empresa. Requer chave com o escopo de escrita.",
        OperationId = "CriarFontePublico",
        Tags = ["Fontes"])]
    [SwaggerResponse(StatusCodes.Status201Created, "Fonte criada com sucesso.", typeof(ApiResponse<FonteResponse>))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Dados da fonte inválidos.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> CriarAsync(
        [FromBody] CriarFonteRequest request,
        CancellationToken cancellationToken)
    {
        var response = await criarFonteUseCase.ExecutarAsync(request, cancellationToken);

        return CreatedAtAction(
            "ConsultarPorId", // MVC remove o sufixo Async do nome da action
            new { id = response.Id },
            ApiResponse<FonteResponse>.Ok(
                "Fonte criada com sucesso.",
                response));
    }

    [HttpPut("{id:guid}")]
    [Authorize(AuthenticationSchemes = PoliticasApiPublica.Esquema, Policy = PoliticasApiPublica.Escrita)]
    [SwaggerOperation(
        Summary = "Atualiza uma fonte",
        Description = "Atualiza dados e periodicidade de uma fonte da sua empresa. Requer chave com o escopo de escrita.",
        OperationId = "AtualizarFontePublico",
        Tags = ["Fontes"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Fonte atualizada com sucesso.", typeof(ApiResponse<FonteResponse>))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Dados da fonte inválidos.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Fonte não encontrada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> AtualizarAsync(
        Guid id,
        [FromBody] AtualizarFonteRequest request,
        CancellationToken cancellationToken)
    {
        var response = await atualizarFonteUseCase.Execute(id, request, cancellationToken);

        return Ok(ApiResponse<FonteResponse>.Ok(
            "Fonte atualizada com sucesso.",
            response));
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(AuthenticationSchemes = PoliticasApiPublica.Esquema, Policy = PoliticasApiPublica.Escrita)]
    [SwaggerOperation(
        Summary = "Ativa ou desativa uma fonte",
        Description = "Define se a fonte participa das execuções de coleta (ativa = true) ou é retirada delas (ativa = false). Requer chave com o escopo de escrita.",
        OperationId = "AlterarStatusFontePublico",
        Tags = ["Fontes"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Status da fonte alterado com sucesso.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Corpo da requisição inválido.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Fonte não encontrada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> AlterarStatusAsync(
        Guid id,
        [FromBody] AlterarStatusFontePublicoRequest request,
        CancellationToken cancellationToken)
    {
        await alterarStatusFonteUseCase.Execute(id, request.Ativa, cancellationToken);

        return Ok(ApiResponse<object>.Ok(
            request.Ativa ? "Fonte ativada com sucesso." : "Fonte desativada com sucesso."));
    }
}

/// <summary>Corpo da alteração de status de uma fonte na API pública.</summary>
/// <param name="Ativa">Verdadeiro para ativar a fonte; falso para desativá-la.</param>
public sealed record AlterarStatusFontePublicoRequest(bool Ativa);
