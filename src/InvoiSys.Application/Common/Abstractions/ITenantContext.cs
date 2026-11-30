namespace InvoiSys.Application.Common.Abstractions;

/// <summary>
/// Empresa (tenant) da operação atual. Os filtros globais do EF usam este
/// contexto e falham fechado: sem empresa e fora do modo sistema, nenhuma
/// linha de dados de empresa é visível.
/// </summary>
public interface ITenantContext
{
    /// <summary>Empresa do usuário ou da chave de API autenticada; nulo quando anônimo.</summary>
    Guid? EmpresaId { get; }

    /// <summary>
    /// Verdadeiro só em processos internos (worker, seeder, design-time), que
    /// enxergam todas as empresas.
    /// </summary>
    bool ModoSistema { get; }
}
