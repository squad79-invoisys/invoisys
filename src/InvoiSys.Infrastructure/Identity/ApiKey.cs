namespace InvoiSys.Infrastructure.Identity;

/// <summary>
/// Chave de API de uma empresa. Formato entregue ao cliente:
/// <c>isk_&lt;prefixo&gt;_&lt;segredo&gt;</c>. Só o hash SHA-256 da chave completa é guardado.
/// </summary>
public sealed class ApiKey
{
    public const int TamanhoMaximoNome = 100;
    public const int TamanhoPrefixo = 8;
    public const int TamanhoHash = 64;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public string Nome { get; set; } = string.Empty;

    /// <summary>Parte pública da chave, usada para localizá-la sem expor o segredo.</summary>
    public string Prefixo { get; set; } = string.Empty;

    /// <summary>SHA-256 em hexadecimal da chave completa.</summary>
    public string Hash { get; set; } = string.Empty;

    public List<string> Escopos { get; set; } = [];
    public DateTimeOffset CriadaEm { get; set; } = DateTimeOffset.UtcNow;
    public Guid CriadaPorUsuarioId { get; set; }
    public DateTimeOffset? ExpiraEm { get; set; }
    public DateTimeOffset? RevogadaEm { get; set; }
    public DateTimeOffset? UltimoUsoEm { get; set; }
}
