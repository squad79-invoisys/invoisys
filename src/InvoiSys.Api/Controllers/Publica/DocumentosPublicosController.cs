using InvoiSys.Api.Security;
using InvoiSys.Application.Common.Responses;
using InvoiSys.Application.Documentos;
using InvoiSys.Application.Documentos.Anexos;
using InvoiSys.Application.Documentos.ConsultarDocumento;
using InvoiSys.Application.Documentos.ListarDocumentos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Swashbuckle.AspNetCore.Annotations;

namespace InvoiSys.Api.Controllers.Publica;

[ApiController]
[Route("api/v1/documentos")]
[Authorize(AuthenticationSchemes = PoliticasApiPublica.Esquema, Policy = PoliticasApiPublica.Leitura)]
[ApiExplorerSettings(GroupName = "publica")]
[EnableRateLimiting("ApiPublica")]
public sealed class DocumentosPublicosController(
    IConsultarDocumentoUseCase consultarDocumentoUseCase,
    IListarDocumentosUseCase listarDocumentosUseCase,
    IListarAnexosDocumentoUseCase listarAnexosDocumentoUseCase,
    IBaixarAnexoDocumentoUseCase baixarAnexoDocumentoUseCase) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(
        Summary = "Lista documentos",
        Description = "Retorna os documentos coletados da sua empresa de forma paginada, com filtros opcionais por busca (título ou origem), tipo, contexto e período da data de coleta. Requer o escopo de leitura.",
        OperationId = "ListarDocumentosPublico",
        Tags = ["Documentos"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Documentos listados com sucesso.", typeof(ApiResponse<PagedResponse<DocumentoResponse>>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ListarAsync(
        [FromQuery] ListarDocumentosRequest request,
        CancellationToken cancellationToken)
    {
        var response = await listarDocumentosUseCase.Execute(request, cancellationToken);

        return Ok(ApiResponse<PagedResponse<DocumentoResponse>>.Ok(
            "Documentos listados com sucesso.",
            response));
    }

    [HttpGet("{id:guid}")]
    [SwaggerOperation(
        Summary = "Consulta um documento",
        Description = "Retorna conteúdo, origem e metadados de um documento da sua empresa. Requer o escopo de leitura.",
        OperationId = "ConsultarDocumentoPublico",
        Tags = ["Documentos"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Documento consultado com sucesso.", typeof(ApiResponse<DocumentoResponse>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Documento não encontrado.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ConsultarPorIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await consultarDocumentoUseCase.Execute(id, cancellationToken);

        return Ok(ApiResponse<DocumentoResponse>.Ok(
            "Documento consultado com sucesso.",
            response));
    }

    [HttpGet("{id:guid}/anexos")]
    [SwaggerOperation(
        Summary = "Lista os anexos de um documento",
        Description = "Retorna os arquivos (PDF, planilhas, imagens etc.) declarados pela fonte ou encontrados na página de origem do documento. Use o identificador de cada anexo para baixá-lo. Requer o escopo de leitura.",
        OperationId = "ListarAnexosDocumentoPublico",
        Tags = ["Documentos"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Anexos listados com sucesso.", typeof(ApiResponse<AnexosDocumentoResponse>))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Documento não encontrado.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> ListarAnexosAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await listarAnexosDocumentoUseCase.Execute(id, cancellationToken);

        return Ok(ApiResponse<AnexosDocumentoResponse>.Ok(
            "Anexos listados com sucesso.",
            response));
    }

    [HttpGet("{id:guid}/anexos/{anexoId:regex(^[[0-9a-fA-F]]{{16}}$)}/arquivo")]
    [SwaggerOperation(
        Summary = "Baixa um anexo do documento",
        Description = "Entrega o binário do anexo. O identificador (16 caracteres hexadecimais) vem da listagem de anexos do documento. O tipo do conteúdo é definido pela API. Requer o escopo de leitura.",
        OperationId = "BaixarAnexoDocumentoPublico",
        Tags = ["Documentos"])]
    [SwaggerResponse(StatusCodes.Status200OK, "Conteúdo do arquivo.", typeof(FileStreamResult))]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "Chave de API ausente, inválida, expirada ou revogada.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "A chave não possui o escopo necessário.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Documento ou anexo não encontrado.", typeof(ApiResponse<object>))]
    [SwaggerResponse(StatusCodes.Status429TooManyRequests, "Limite de requisições da chave excedido; aguarde e tente novamente.", typeof(ApiResponse<object>))]
    public async Task<IActionResult> BaixarAnexoAsync(
        Guid id,
        string anexoId,
        CancellationToken cancellationToken)
    {
        var arquivo = await baixarAnexoDocumentoUseCase.Execute(id, anexoId, cancellationToken);

        // O tipo é definido pela API (nunca repassado do site de origem) e o
        // nosniff impede que o cliente o reinterprete.
        Response.Headers["X-Content-Type-Options"] = "nosniff";

        return File(arquivo.Conteudo, arquivo.TipoConteudo, arquivo.NomeArquivo);
    }
}
