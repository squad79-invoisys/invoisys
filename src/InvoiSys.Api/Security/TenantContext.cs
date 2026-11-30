using System.Security.Claims;
using InvoiSys.Application.Common.Abstractions;

namespace InvoiSys.Api.Security;

/// <summary>
/// Empresa da requisição, lida da claim <see cref="InvoiSysClaims.EmpresaId"/>.
/// Sem a claim (anônimo ou token inválido) não há empresa e o filtro do EF não
/// retorna nada.
/// </summary>
public sealed class TenantContext(
    IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    private bool _modoSistema;

    public Guid? EmpresaId
    {
        get
        {
            if (_modoSistema)
                return null;

            var valor = httpContextAccessor.HttpContext?.User
                .FindFirstValue(InvoiSysClaims.EmpresaId);
            return Guid.TryParse(valor, out var id) && id != Guid.Empty ? id : null;
        }
    }

    public bool ModoSistema => _modoSistema;

    /// <summary>
    /// Libera o escopo para ver todas as empresas. Só para processos internos
    /// (worker e inicialização). Fica fora de <see cref="ITenantContext"/> para
    /// que o código de aplicação não consiga se promover.
    /// </summary>
    public void EntrarModoSistema() => _modoSistema = true;
}
