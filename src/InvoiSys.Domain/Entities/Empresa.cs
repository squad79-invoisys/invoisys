using InvoiSys.Domain.Exceptions;

namespace InvoiSys.Domain.Entities;

/// <summary>
/// Cliente da plataforma. Fontes, coletas, documentos, auditoria, usuários e
/// chaves de API pertencem sempre a uma empresa.
/// </summary>
public sealed class Empresa
{
    /// <summary>
    /// Empresa criada pela migration que introduziu o multi-tenant. Recebe os
    /// dados que já existiam e o administrador da plataforma.
    /// </summary>
    public static readonly Guid PadraoId = new("6f1c9a52-3d4e-4b8a-9e27-5c0d8b1a7e43");

    public const string NomePadrao = "Empresa padrão";
    public const int TamanhoMaximoNome = 150;
    public const int TamanhoDocumento = 14;

    private Empresa()
    {
    }

    public Empresa(string nome, string? documento = null)
    {
        ValidarNome(nome);

        Id = Guid.NewGuid();
        Nome = nome.Trim();
        Documento = NormalizarDocumento(documento);
        Ativa = true;
        CriadoEm = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string Nome { get; private set; } = string.Empty;

    /// <summary>CNPJ só com dígitos. Opcional.</summary>
    public string? Documento { get; private set; }

    public bool Ativa { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    public void Ativar() => Ativa = true;

    public void Desativar() => Ativa = false;

    private static void ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("O nome da empresa é obrigatório.");

        if (nome.Trim().Length > TamanhoMaximoNome)
            throw new DomainException(
                $"O nome da empresa deve ter no máximo {TamanhoMaximoNome} caracteres.");
    }

    private static string? NormalizarDocumento(string? documento)
    {
        if (string.IsNullOrWhiteSpace(documento))
            return null;

        var digitos = new string(documento.Where(char.IsAsciiDigit).ToArray());
        if (digitos.Length != TamanhoDocumento)
            throw new DomainException("O CNPJ da empresa deve ter 14 dígitos.");

        return digitos;
    }
}
