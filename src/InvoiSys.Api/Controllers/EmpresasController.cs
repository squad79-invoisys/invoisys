using InvoiSys.Application.Common.Responses;
using InvoiSys.Application.Empresas;
using InvoiSys.Application.Empresas.AlterarStatusEmpresa;
using InvoiSys.Application.Empresas.CriarEmpresa;
using InvoiSys.Application.Empresas.ListarEmpresas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace InvoiSys.Api.Controllers;

/// <summary>Gestão das empresas (tenants) da plataforma.</summary>
[ApiController]
[Route("api/empresas")]
[Authorize(Roles = "AdministradorPlataforma")]
public sealed class EmpresasController(
    IListarEmpresasUseCase listarEmpresasUseCase,
    ICriarEmpresaUseCase criarEmpresaUseCase,
    IAlterarStatusEmpresaUseCase alterarStatusEmpresaUseCase) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(
        Summary = "Lista as empresas",
        Description = "Lista todas as empresas da plataforma.",
        OperationId = "ListarEmpresas",
        Tags = ["Empresas"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Empresas listadas com sucesso.",
        typeof(ApiResponse<IReadOnlyList<EmpresaResponse>>))]
    public async Task<IActionResult> ListarAsync(CancellationToken cancellationToken)
    {
        var response = await listarEmpresasUseCase.ExecutarAsync(cancellationToken);

        return Ok(ApiResponse<IReadOnlyList<EmpresaResponse>>.Ok(
            "Empresas listadas com sucesso.",
            response));
    }

    [HttpPost]
    [SwaggerOperation(
        Summary = "Cria uma empresa",
        Description = "Cria a empresa junto com o primeiro usuário Administrador dela.",
        OperationId = "CriarEmpresa",
        Tags = ["Empresas"])]
    [SwaggerResponse(
        StatusCodes.Status201Created,
        "Empresa criada com sucesso.",
        typeof(ApiResponse<EmpresaCriadaResponse>))]
    [SwaggerResponse(
        StatusCodes.Status400BadRequest,
        "Dados da empresa ou do administrador inválidos.",
        typeof(ApiResponse<object>))]
    [SwaggerResponse(
        StatusCodes.Status409Conflict,
        "CNPJ ou e-mail do administrador já cadastrado.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> CriarAsync(
        [FromBody] CriarEmpresaRequest request,
        CancellationToken cancellationToken)
    {
        var response = await criarEmpresaUseCase.ExecutarAsync(request, cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<EmpresaCriadaResponse>.Ok(
                "Empresa criada com sucesso.",
                response));
    }

    [HttpPatch("{id:guid}/status")]
    [SwaggerOperation(
        Summary = "Ativa ou desativa uma empresa",
        Description = "Empresa inativa não faz login, não renova sessão e não usa chaves de API.",
        OperationId = "AlterarStatusEmpresa",
        Tags = ["Empresas"])]
    [SwaggerResponse(
        StatusCodes.Status200OK,
        "Status da empresa alterado com sucesso.",
        typeof(ApiResponse<EmpresaResponse>))]
    [SwaggerResponse(
        StatusCodes.Status404NotFound,
        "Empresa não encontrada.",
        typeof(ApiResponse<object>))]
    public async Task<IActionResult> AlterarStatusAsync(
        Guid id,
        [FromBody] AlterarStatusEmpresaRequest request,
        CancellationToken cancellationToken)
    {
        var response = await alterarStatusEmpresaUseCase.ExecutarAsync(
            id,
            request,
            cancellationToken);

        return Ok(ApiResponse<EmpresaResponse>.Ok(
            "Status da empresa alterado com sucesso.",
            response));
    }
}
