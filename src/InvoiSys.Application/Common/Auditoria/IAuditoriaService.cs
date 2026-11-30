using InvoiSys.Domain.Enums;

namespace InvoiSys.Application.Common.Auditoria;

/// <summary>
/// Adiciona eventos de auditoria à unidade de trabalho atual.
/// O registro só é gravado quando o use case chama <c>IUnitOfWork.CommitAsync</c>.
/// </summary>
public interface IAuditoriaService
{
    /// <summary>Registra o evento em nome do usuário autenticado, na empresa dele.</summary>
    Task RegistrarAsync(
        TipoEventoAuditoria tipo,
        string atividade,
        string objeto,
        Guid? objetoId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Registra o evento numa empresa informada explicitamente (ex.: a empresa da
    /// fonte numa coleta). O responsável é o usuário autenticado ou o sistema.
    /// </summary>
    Task RegistrarAsync(
        TipoEventoAuditoria tipo,
        string atividade,
        string objeto,
        Guid? objetoId,
        Guid empresaId,
        CancellationToken cancellationToken);

    /// <summary>Registra o evento informando empresa e responsável explicitamente (ex.: login).</summary>
    Task RegistrarAsync(
        TipoEventoAuditoria tipo,
        string atividade,
        string objeto,
        Guid? objetoId,
        Guid empresaId,
        Guid? usuarioId,
        string responsavel,
        CancellationToken cancellationToken);
}
