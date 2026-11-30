namespace InvoiSys.Application.Common.Abstractions;

public interface ICurrentUser
{
    Guid? UsuarioId { get; }
    string? Email { get; }
    Guid? EmpresaId { get; }
    bool EstaAutenticado { get; }
}
