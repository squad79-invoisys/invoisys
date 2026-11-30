using FluentAssertions;
using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Common.Fontes;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Repositories;

namespace InvoiSys.UnitTests.Application.Fontes;

public sealed class CriarFonteUseCaseTests
{
    [Fact]
    public async Task ExecutarAsync_DeveCadastrarFonteComUsuarioAtual()
    {
        var usuarioId = Guid.NewGuid();
        var currentUser = new CurrentUserStub(usuarioId);
        var repository = new FonteRepositoryStub();
        var unitOfWork = new UnitOfWorkStub();
        var fonteUrlValidator = new FonteUrlValidatorStub();
        var auditoria = new AuditoriaServiceStub();
        var useCase = new CriarFonteUseCase(
            new CriarFonteValidator(),
            currentUser,
            fonteUrlValidator,
            repository,
            auditoria,
            unitOfWork);
        var request = new CriarFonteRequest(
            "Portal Fiscal",
            "https://exemplo.com/feed.xml",
            TipoFonte.Rss,
            30,
            "Legislação");

        var response = await useCase.ExecutarAsync(
            request,
            CancellationToken.None);

        repository.Adicionada.Should().NotBeNull();
        repository.Adicionada!.CriadoPorUsuarioId.Should().Be(usuarioId);
        repository.Adicionada.Contexto.Should().Be("Legislação");
        response.Contexto.Should().Be("Legislação");
        response.Id.Should().Be(repository.Adicionada.Id);
        unitOfWork.Commits.Should().Be(1);
        fonteUrlValidator.Chamadas.Should().Be(1);
        auditoria.Registros.Should().ContainSingle()
            .Which.Should().Be((TipoEventoAuditoria.Fonte, "Fonte cadastrada", "Portal Fiscal"));
    }

    [Fact]
    public async Task ExecutarAsync_NaoDevePersistir_QuandoValidacaoRemotaFalhar()
    {
        var repository = new FonteRepositoryStub();
        var unitOfWork = new UnitOfWorkStub();
        var fonteUrlValidator = new FonteUrlValidatorStub(
            new BusinessException("URL inválida"));
        var auditoria = new AuditoriaServiceStub();
        var useCase = new CriarFonteUseCase(
            new CriarFonteValidator(),
            new CurrentUserStub(Guid.NewGuid()),
            fonteUrlValidator,
            repository,
            auditoria,
            unitOfWork);
        var request = new CriarFonteRequest(
            "Portal Fiscal",
            "https://exemplo.com/feed.xml",
            TipoFonte.Rss,
            30,
            "Legislação");

        var act = () => useCase.ExecutarAsync(
            request,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<BusinessException>();
        repository.Adicionada.Should().BeNull();
        unitOfWork.Commits.Should().Be(0);
        auditoria.Registros.Should().BeEmpty();
    }

    private sealed class CurrentUserStub(Guid usuarioId) : ICurrentUser
    {
        public Guid? UsuarioId { get; } = usuarioId;
        public string? Email => "teste@invoisys.local";
        public bool EstaAutenticado => true;
        public Guid? EmpresaId => UsuarioId is null ? null : Empresa.PadraoId;
    }

    private sealed class FonteUrlValidatorStub(
        Exception? exception = null) : IFonteUrlValidator
    {
        public int Chamadas { get; private set; }

        public Task ValidarAsync(
            string url,
            TipoFonte tipo,
            CancellationToken cancellationToken)
        {
            Chamadas++;

            return exception is null
                ? Task.CompletedTask
                : Task.FromException(exception);
        }
    }

    private sealed class FonteRepositoryStub : IFonteRepository
    {
        public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ObterUltimasColetasAsync(
            IReadOnlyCollection<Guid> fonteIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, DateTimeOffset>>(
                new Dictionary<Guid, DateTimeOffset>());
        public Task<int> IncrementarFalhasConsecutivasAsync(
            Guid fonteId, CancellationToken cancellationToken) => Task.FromResult(1);
        public Task ZerarFalhasConsecutivasAsync(
            Guid fonteId, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<Guid>> ListarIdsAtivasVencidasAsync(DateTimeOffset agoraUtc, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
        public Fonte? Adicionada { get; private set; }

        public Task AdicionarAsync(Fonte fonte, CancellationToken cancellationToken)
        {
            Adicionada = fonte;
            return Task.CompletedTask;
        }

        public Task<Fonte?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<Fonte?>(null);

        public Task<(IReadOnlyList<Fonte> Itens, int Total)> ListarAsync(
            int pagina,
            int tamanhoPagina,
            TipoFonte? tipo,
            StatusFonte? status,
            string? contexto,
            string? busca,
            CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyList<Fonte>, int)>(([], 0));
    }

    private sealed class UnitOfWorkStub : IUnitOfWork
    {
        public int Commits { get; private set; }

        public Task BeginTransactionAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<int> CommitAsync(CancellationToken cancellationToken)
        {
            Commits++;
            return Task.FromResult(1);
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class AuditoriaServiceStub : IAuditoriaService
    {
        public List<(TipoEventoAuditoria Tipo, string Atividade, string Objeto)> Registros { get; } = [];

        public Task RegistrarAsync(TipoEventoAuditoria tipo, string atividade, string objeto,
            Guid? objetoId, CancellationToken cancellationToken)
        {
            Registros.Add((tipo, atividade, objeto));
            return Task.CompletedTask;
        }

        public Task RegistrarAsync(TipoEventoAuditoria tipo, string atividade, string objeto,
            Guid? objetoId, Guid empresaId, CancellationToken cancellationToken) =>
            RegistrarAsync(tipo, atividade, objeto, objetoId, cancellationToken);

        public Task RegistrarAsync(TipoEventoAuditoria tipo, string atividade, string objeto,
            Guid? objetoId, Guid empresaId, Guid? usuarioId, string responsavel, CancellationToken cancellationToken)
        {
            Registros.Add((tipo, atividade, objeto));
            return Task.CompletedTask;
        }
    }
}
