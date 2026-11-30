using InvoiSys.Domain.Entities;

namespace InvoiSys.Application.Empresas;

public sealed record EmpresaResponse(
    Guid Id,
    string Nome,
    string? Documento,
    bool Ativa,
    DateTimeOffset CriadoEm)
{
    public static EmpresaResponse FromEntity(Empresa empresa) =>
        new(empresa.Id, empresa.Nome, empresa.Documento, empresa.Ativa, empresa.CriadoEm);
}
