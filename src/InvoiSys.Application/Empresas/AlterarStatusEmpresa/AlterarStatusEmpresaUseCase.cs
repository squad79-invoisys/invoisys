using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Common.Authentication;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Repositories;

namespace InvoiSys.Application.Empresas.AlterarStatusEmpresa;

public sealed class AlterarStatusEmpresaUseCase(
    IEmpresaRepository empresaRepository,
    ICurrentUser currentUser,
    IUserManagementService userManagementService,
    IAuditoriaService auditoriaService,
    IUnitOfWork unitOfWork) : IAlterarStatusEmpresaUseCase
{
    public async Task<EmpresaResponse> ExecutarAsync(
        Guid empresaId,
        AlterarStatusEmpresaRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var empresa = await empresaRepository.ObterPorIdAsync(empresaId, cancellationToken)
            ?? throw new NotFoundException("Empresa não encontrada.");

        // Desativar a própria empresa trancaria o administrador da plataforma
        // fora do sistema, sem ninguém para reativá-la.
        if (!request.Ativa && empresa.Id == currentUser.EmpresaId)
            throw new BusinessException("Não é possível desativar a sua própria empresa.");

        if (empresa.Ativa == request.Ativa)
            return EmpresaResponse.FromEntity(empresa);

        if (request.Ativa)
            empresa.Ativar();
        else
            empresa.Desativar();

        await auditoriaService.RegistrarAsync(
            TipoEventoAuditoria.Empresa,
            request.Ativa ? "Empresa ativada" : "Empresa desativada",
            empresa.Nome,
            empresa.Id,
            cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);

        // Além de o validador recusar sessões de empresa inativa, derruba os
        // refresh tokens para que nada seja renovado se a empresa voltar.
        if (!request.Ativa)
            await userManagementService.RevogarSessoesDaEmpresaAsync(empresa.Id, cancellationToken);

        return EmpresaResponse.FromEntity(empresa);
    }
}
