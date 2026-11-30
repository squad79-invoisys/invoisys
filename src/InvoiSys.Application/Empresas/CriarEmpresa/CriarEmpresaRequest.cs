namespace InvoiSys.Application.Empresas.CriarEmpresa;

/// <summary>Nova empresa junto com o primeiro administrador dela.</summary>
/// <param name="Documento">CNPJ opcional, com ou sem máscara.</param>
public sealed record CriarEmpresaRequest(
    string Nome,
    string? Documento,
    string AdministradorNome,
    string AdministradorEmail,
    string AdministradorSenha);
