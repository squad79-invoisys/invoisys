using InvoiSys.Application.Common.Abstractions;

namespace InvoiSys.Infrastructure.Data;

/// <summary>
/// Contexto de tenant fixo em modo sistema, para ferramentas de design-time e
/// testes que acessam o banco fora de uma requisição. Nunca registre no DI da API.
/// </summary>
public sealed class TenantSistema : ITenantContext
{
    public static readonly TenantSistema Instancia = new();

    private TenantSistema()
    {
    }

    public Guid? EmpresaId => null;
    public bool ModoSistema => true;
}
