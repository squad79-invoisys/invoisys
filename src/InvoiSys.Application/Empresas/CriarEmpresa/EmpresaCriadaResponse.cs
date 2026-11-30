using InvoiSys.Application.Common.Authentication;

namespace InvoiSys.Application.Empresas.CriarEmpresa;

public sealed record EmpresaCriadaResponse(
    EmpresaResponse Empresa,
    UserSummary Administrador);
