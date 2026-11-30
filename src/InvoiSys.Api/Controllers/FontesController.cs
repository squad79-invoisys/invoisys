using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Common.Responses;
using InvoiSys.Application.Fontes;
using InvoiSys.Application.Fontes.AlterarStatusFonte;
using InvoiSys.Application.Fontes.AtualizarFonte;
using InvoiSys.Application.Fontes.ConsultarFonte;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Application.Fontes.ExportarFontes;
using InvoiSys.Application.Fontes.ImportarFontes;
using InvoiSys.Application.Fontes.ListarFontes;
using InvoiSys.Application.Fontes.ObterResumo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace InvoiSys.Api.Controllers;

[ApiController]
[Route("api/fontes")]
[Authorize]
public sealed class FontesController(
    ICriarFonteUseCase criarFonteUseCase,
    IConsultarFonteUseCase consultarFonteUseCase,
    IListarFontesUseCase listarFontesUseCase,
    IObterResumoFontesUseCase obterResumoFontesUseCase,
    IAtualizarFonteUseCase atualizarFonteUseCase,
    IAlterarStatusFonteUseCase alterarStatusFonteUseCase,
    IImportarFontesUseCase importarFontesUseCase,
    IExportarFontesUseCase exportarFontesUseCase) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "Administrador,Operador")]
    [SwaggerOperation(
        Summary = "Cadastra uma nova fonte",
        Description = "Cadastra uma fonte de informação para as rotinas de coleta.",
        OperationId = "CriarFonte",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status201Created,
        "Fonte criada com sucesso.",
        typeof(ApiResponse<FonteResponse>))]
    [SwaggerResponse(
        StatusCodes.Status400BadRequest,
        "Dados da fonte inválidos.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> CriarAsync(
        [FromBody] CriarFonteRequest request,
        CancellationToken cancellationToken)
    {
        var response = await criarFonteUseCase.ExecutarAsync(
            request,
            cancellationToken);

        return CreatedAtAction(
            nameof(ConsultarPorId),
            new { id = response.Id },
            ApiResponse<FonteResponse>.Ok(
                "Fonte criada com sucesso.",
                response));
    }

    [HttpPost("importar")]
    [Authorize(Roles = "Administrador,Operador")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(2_097_152)]
    [RequestFormLimits(MultipartBodyLengthLimit = 2_097_152)]
    [SwaggerOperation(
        Summary = "Importa fontes em lote por arquivo",
        Description = "Recebe no campo 'arquivo' um JSON, XML ou CSV em UTF-8, com até 1 MB e 100 fontes. "
            + "O formato é reconhecido pelo conteúdo, não pela extensão. Cada fonte informa nome, url, "
            + "tipo (Rss, Atom, WebHtml ou Pdf) e periodicidade em minutos; contexto (padrão \"Outro\") e "
            + "seletorConteudo são opcionais. No CSV os campos são colunas e o separador pode ser vírgula "
            + "ou ponto e vírgula; no XML, um elemento <fonte> por fonte. As fontes válidas são cadastradas "
            + "mesmo que outras sejam inválidas; as rejeitadas são listadas com a posição e o motivo. "
            + "É o mesmo formato gerado pela exportação, então o arquivo exportado pode ser reimportado.",
        OperationId = "ImportarFontes",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Importação processada; veja os itens rejeitados.",
        typeof(ApiResponse<ImportarFontesResponse>))]
    [SwaggerResponse(
        StatusCodes.Status400BadRequest,
        "Arquivo ausente ou inválido.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> ImportarAsync(
        IFormFile? arquivo,
        CancellationToken cancellationToken)
    {
        if (arquivo is null)
            throw new BusinessException("Envie o arquivo no campo 'arquivo'.");

        await using var stream = arquivo.OpenReadStream();
        var response = await importarFontesUseCase.ExecutarAsync(
            stream,
            cancellationToken);

        return Ok(ApiResponse<ImportarFontesResponse>.Ok(
            $"{response.Cadastradas} fonte(s) cadastrada(s) e {response.Rejeitadas.Count} item(ns) rejeitado(s).",
            response));
    }

    [HttpGet("exportar")]
    [SwaggerOperation(
        Summary = "Exporta as fontes cadastradas",
        Description = "Gera um arquivo com as fontes que atendem ao filtro aplicado, nos formatos json "
            + "(padrão), xml ou csv. O arquivo traz apenas os dados do cadastro — nome, url, tipo, "
            + "periodicidade, contexto e seletorConteudo — e pode ser reimportado em outro ambiente.",
        OperationId = "ExportarFontes",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Arquivo com as fontes.",
        typeof(FileContentResult),
        "application/json")]
    public async Task<IActionResult> ExportarAsync(
        [FromQuery] ExportarFontesRequest request,
        CancellationToken cancellationToken)
    {
        var arquivo = await exportarFontesUseCase.ExecutarAsync(
            request,
            cancellationToken);

        return File(
            arquivo.Conteudo,
            arquivo.ContentType,
            arquivo.NomeArquivo);
    }

    [HttpGet("{id:guid}")]
    [SwaggerOperation(
        Summary = "Consulta uma fonte",
        Description = "Retorna os dados da fonte pelo identificador.",
        OperationId = "ConsultarFonte",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Fonte consultada com sucesso.",
        typeof(ApiResponse<FonteResponse>))]
    [SwaggerResponse(
        StatusCodes.Status404NotFound,
        "Fonte não encontrada.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> ConsultarPorId(
        Guid id,
        CancellationToken cancellationToken)
    {
        var response = await consultarFonteUseCase.Execute(
            id,
            cancellationToken);

        return Ok(ApiResponse<FonteResponse>.Ok(
            "Fonte consultada com sucesso.",
            response));
    }

    [HttpGet]
    [SwaggerOperation(
        Summary = "Lista as fontes",
        Description = "Retorna as fontes com paginação e filtros opcionais.",
        OperationId = "ListarFontes",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Fontes listadas com sucesso.",
        typeof(ApiResponse<PagedResponse<FonteResponse>>))]
    public async Task<IActionResult> ListarAsync(
        [FromQuery] ListarFontesRequest request,
        CancellationToken cancellationToken)
    {
        var response = await listarFontesUseCase.Execute(
            request,
            cancellationToken);

        return Ok(ApiResponse<PagedResponse<FonteResponse>>.Ok(
            "Fontes listadas com sucesso.",
            response));
    }

    [HttpGet("resumo")]
    [SwaggerOperation(
        Summary = "Obtém o resumo das fontes",
        Description = "Retorna os totais globais de fontes ativas e inativas.",
        OperationId = "ObterResumoFontes",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Resumo obtido com sucesso.",
        typeof(ApiResponse<ResumoFontesResponse>))]
    public async Task<IActionResult> ObterResumoAsync(CancellationToken cancellationToken)
    {
        var response = await obterResumoFontesUseCase.Execute(cancellationToken);

        return Ok(ApiResponse<ResumoFontesResponse>.Ok(
            "Resumo obtido com sucesso.", response));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Administrador,Operador")]
    [SwaggerOperation(
        Summary = "Atualiza uma fonte",
        Description = "Atualiza dados e periodicidade da fonte.",
        OperationId = "AtualizarFonte",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Fonte atualizada com sucesso.",
        typeof(ApiResponse<FonteResponse>))]
    [SwaggerResponse(
        StatusCodes.Status400BadRequest,
        "Dados da fonte inválidos.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> AtualizarAsync(
        Guid id,
        [FromBody] AtualizarFonteRequest request,
        CancellationToken cancellationToken)
    {
        var response = await atualizarFonteUseCase.Execute(
            id,
            request,
            cancellationToken);

        return Ok(ApiResponse<FonteResponse>.Ok(
            "Fonte atualizada com sucesso.",
            response));
    }

    [HttpPatch("{id:guid}/ativar")]
    [Authorize(Roles = "Administrador,Operador")]
    [SwaggerOperation(
        Summary = "Ativa uma fonte",
        Description = "Habilita a fonte para novas execuções.",
        OperationId = "AtivarFonte",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Fonte ativada com sucesso.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> AtivarAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        await alterarStatusFonteUseCase.Execute(
            id,
            true,
            cancellationToken);

        return Ok(ApiResponse<object>.Ok(
            "Fonte ativada com sucesso."));
    }

    [HttpPatch("{id:guid}/desativar")]
    [Authorize(Roles = "Administrador,Operador")]
    [SwaggerOperation(
        Summary = "Desativa uma fonte",
        Description = "Retira a fonte das execuções automáticas.",
        OperationId = "DesativarFonte",
        Tags = ["Fontes"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Fonte desativada com sucesso.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> DesativarAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        await alterarStatusFonteUseCase.Execute(
            id,
            false,
            cancellationToken);

        return Ok(ApiResponse<object>.Ok(
            "Fonte desativada com sucesso."));
    }
}
