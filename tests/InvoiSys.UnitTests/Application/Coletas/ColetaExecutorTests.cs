using FluentAssertions;
using InvoiSys.Application.Coletas.ExecutarColeta;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Common.Coletas;
using InvoiSys.Application.Common.Collectors;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using InvoiSys.Application.Coletas;
using InvoiSys.Application.Common.Exceptions;

namespace InvoiSys.UnitTests.Application.Coletas;

public sealed class ColetaExecutorTests
{
    [Fact]
    public async Task Automatica_DeveEsperarPeriodicidadeERegistrarDocumentosUnicos()
    {
        var fixture = new Fixture();
        var executor = fixture.CriarExecutor();
        (await executor.ExecutarAutomaticaSeVencidaAsync(fixture.Fonte.Id,
            TestContext.Current.CancellationToken)).Should().BeNull();

        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);
        var response = await executor.ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, TestContext.Current.CancellationToken);

        response.Should().NotBeNull();
        response!.TipoExecucao.Should().Be(TipoExecucao.Automatica);
        response.SolicitadaPorUsuarioId.Should().BeNull();
        response.QuantidadeDocumentos.Should().Be(1);
        fixture.Documentos.Recebidos.Should().ContainSingle();
        fixture.UnitOfWork.Commits.Should().Be(2);
    }

    [Fact]
    public async Task Automatica_CanceladaDuranteColetor_DeveEncerrarHistorico()
    {
        var fixture = new Fixture { ErroColetor = new OperationCanceledException() };
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);
        var act = () => fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
        fixture.Execucoes.Itens.Should().ContainSingle()
            .Which.Status.Should().Be(StatusExecucaoColeta.Falhou);
        fixture.Execucoes.Itens[0].MensagemErro.Should().Contain("cancelada");
    }

    [Fact]
    public async Task Automatica_ComTimeout_DeveRegistrarMotivoDistinto()
    {
        var fixture = new Fixture { ErroColetor = new OperationCanceledException() };
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);
        using var timeout = new CancellationTokenSource();
        using var encerramento = new CancellationTokenSource();
        timeout.Cancel();

        var act = () => fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, timeout.Token, encerramento.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
        fixture.Execucoes.Itens[0].MensagemErro.Should().Contain("Tempo limite");
    }

    [Fact]
    public async Task Automatica_CanceladaDurantePersistencia_DeveReverterEEncerrarHistorico()
    {
        var fixture = new Fixture();
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);
        fixture.Documentos.Erro = new OperationCanceledException();
        var act = () => fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
        fixture.UnitOfWork.Rollbacks.Should().Be(1);
        fixture.Execucoes.Itens.Should().ContainSingle()
            .Which.Status.Should().Be(StatusExecucaoColeta.Falhou);
    }

    [Fact]
    public async Task Manual_CanceladaDuranteColetor_DevePreservarAuditoriaAnterior()
    {
        var fixture = new Fixture { ErroColetor = new OperationCanceledException() };
        var act = () => fixture.CriarExecutor().ExecutarManualAsync(
            fixture.Fonte.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
        fixture.UnitOfWork.Commits.Should().Be(0);
        fixture.UnitOfWork.Rollbacks.Should().Be(0);
    }

    [Fact]
    public async Task Manual_Concluida_DeveEmitirMetricasDeSucesso()
    {
        var fixture = new Fixture();
        using var medicoes = new MedicoesColeta(fixture.MeterFactory);

        await fixture.CriarExecutor().ExecutarManualAsync(
            fixture.Fonte.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);

        medicoes.Itens.Select(m => m.Instrumento).Should().BeEquivalentTo(
            "invoisys.coletas.executadas",
            "invoisys.coletas.duracao",
            "invoisys.documentos.coletados");
        medicoes.Itens.Single(m => m.Instrumento == "invoisys.coletas.executadas")
            .Tags["status"].Should().Be("sucesso");
        medicoes.Itens.Single(m => m.Instrumento == "invoisys.documentos.coletados")
            .Valor.Should().Be(1);
    }

    [Fact]
    public async Task Manual_ComFalhaNoColetor_DeveEmitirMetricaDeFalha()
    {
        var fixture = new Fixture { ErroColetor = new InvalidOperationException("falhou") };
        using var medicoes = new MedicoesColeta(fixture.MeterFactory);

        var act = () => fixture.CriarExecutor().ExecutarManualAsync(
            fixture.Fonte.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<BusinessException>();
        medicoes.Itens.Single(m => m.Instrumento == "invoisys.coletas.executadas")
            .Tags["status"].Should().Be("falha");
        medicoes.Itens.Should().NotContain(m => m.Instrumento == "invoisys.documentos.coletados");
    }

    [Fact]
    public async Task Automatica_ComAgendamentoPausado_NaoDeveColetar()
    {
        var fixture = new Fixture();
        fixture.Fonte.PausarAgendamento(Guid.NewGuid());
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);

        var response = await fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, TestContext.Current.CancellationToken);

        response.Should().BeNull();
        fixture.Execucoes.Itens.Should().BeEmpty();
    }

    [Fact]
    public async Task Manual_ComAgendamentoPausado_DeveColetar()
    {
        var fixture = new Fixture();
        fixture.Fonte.PausarAgendamento(Guid.NewGuid());

        var response = await fixture.CriarExecutor().ExecutarManualAsync(
            fixture.Fonte.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);

        response.Status.Should().Be(StatusExecucaoColeta.Concluida);
    }

    [Fact]
    public async Task Automatica_TresFalhasSeguidas_DeveRegistrarUmUnicoAlerta()
    {
        var fixture = new Fixture { ErroColetor = new InvalidOperationException("Origem fora do ar") };

        for (var tentativa = 0; tentativa < 4; tentativa++)
            await ExecutarAutomaticaComFalhaAsync(fixture);

        fixture.Fontes.Falhas.Should().Be(4);
        var alerta = fixture.Auditoria.Registros.Should()
            .ContainSingle(r => r.Tipo == TipoEventoAuditoria.Alerta).Subject;
        alerta.Atividade.Should().Contain("3 falhas consecutivas").And.Contain("Origem fora do ar");
        alerta.Objeto.Should().Be(fixture.Fonte.Nome);
        alerta.ObjetoId.Should().Be(fixture.Fonte.Id);
        alerta.Responsavel.Should().Be(AuditoriaService.ResponsavelSistema);
    }

    [Fact]
    public async Task Manual_TresFalhasSeguidas_DeveRegistrarAlerta()
    {
        var fixture = new Fixture { ErroColetor = new InvalidOperationException("Página removida") };
        var executor = fixture.CriarExecutor();

        for (var tentativa = 0; tentativa < 3; tentativa++)
        {
            var act = () => executor.ExecutarManualAsync(
                fixture.Fonte.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);
            await act.Should().ThrowAsync<BusinessException>();
        }

        fixture.Fontes.Falhas.Should().Be(3);
        fixture.Auditoria.Registros.Should()
            .ContainSingle(r => r.Tipo == TipoEventoAuditoria.Alerta)
            .Which.Atividade.Should().Contain("Página removida");
    }

    [Fact]
    public async Task Sucesso_AposFalhas_DeveZerarContadorERearmarAlerta()
    {
        var fixture = new Fixture { ErroColetor = new InvalidOperationException("falhou") };
        await ExecutarAutomaticaComFalhaAsync(fixture);
        await ExecutarAutomaticaComFalhaAsync(fixture);
        fixture.Fontes.Falhas.Should().Be(2);

        fixture.ErroColetor = null;
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);
        (await fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, TestContext.Current.CancellationToken)).Should().NotBeNull();
        fixture.Fontes.Falhas.Should().Be(0);

        fixture.ErroColetor = new InvalidOperationException("falhou");
        for (var tentativa = 0; tentativa < 3; tentativa++)
            await ExecutarAutomaticaComFalhaAsync(fixture);
        fixture.Auditoria.Registros.Should().ContainSingle(r => r.Tipo == TipoEventoAuditoria.Alerta);
    }

    [Fact]
    public async Task Automatica_CanceladaPeloEncerramento_NaoDeveContarFalha()
    {
        var fixture = new Fixture { ErroColetor = new OperationCanceledException() };
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);
        using var encerramento = new CancellationTokenSource();
        encerramento.Cancel();

        var act = () => fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, encerramento.Token, encerramento.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        fixture.Execucoes.Itens.Should().ContainSingle()
            .Which.Status.Should().Be(StatusExecucaoColeta.Falhou);
        fixture.Fontes.Falhas.Should().Be(0);
    }

    [Fact]
    public async Task Automatica_ComTimeout_DeveContarFalha()
    {
        var fixture = new Fixture { ErroColetor = new OperationCanceledException() };
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);
        using var timeout = new CancellationTokenSource();
        using var encerramento = new CancellationTokenSource();
        timeout.Cancel();

        var act = () => fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, timeout.Token, encerramento.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        fixture.Fontes.Falhas.Should().Be(1);
    }

    private static async Task ExecutarAutomaticaComFalhaAsync(Fixture fixture)
    {
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);
        var act = () => fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, TestContext.Current.CancellationToken);
        await act.Should().ThrowAsync<BusinessException>();
    }

    [Fact]
    public async Task Manual_DevePropagarEmpresaDaFonteParaExecucaoEDocumentos()
    {
        var empresaId = Guid.NewGuid();
        var fixture = new Fixture(empresaId);

        await fixture.CriarExecutor().ExecutarManualAsync(
            fixture.Fonte.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);

        fixture.Execucoes.Itens.Should().ContainSingle()
            .Which.EmpresaId.Should().Be(empresaId);
        fixture.Documentos.Recebidos.Should().NotBeEmpty()
            .And.OnlyContain(documento => documento.EmpresaId == empresaId);
        fixture.Auditoria.Empresas.Should().NotBeEmpty()
            .And.OnlyContain(id => id == empresaId);
    }

    [Fact]
    public async Task Manual_FonteInexistente_DeveLancarNotFoundSemAdquirirLock()
    {
        var fixture = new Fixture();

        var act = () => fixture.CriarExecutor().ExecutarManualAsync(
            Guid.NewGuid(), Guid.NewGuid(), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<NotFoundException>();
        fixture.Lock.Aquisicoes.Should().Be(0);
    }

    [Fact]
    public async Task Automatica_FonteInexistente_DeveRetornarNuloAposAdquirirLock()
    {
        var fixture = new Fixture();

        var resposta = await fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            Guid.NewGuid(), TestContext.Current.CancellationToken);

        resposta.Should().BeNull();
        fixture.Lock.Aquisicoes.Should().Be(1);
    }

    [Fact]
    public async Task Automatica_DevePropagarEmpresaDaFonte()
    {
        var empresaId = Guid.NewGuid();
        var fixture = new Fixture(empresaId);
        fixture.Relogio.Agora = DateTimeOffset.UtcNow.AddHours(2);

        await fixture.CriarExecutor().ExecutarAutomaticaSeVencidaAsync(
            fixture.Fonte.Id, TestContext.Current.CancellationToken);

        fixture.Execucoes.Itens.Should().ContainSingle()
            .Which.EmpresaId.Should().Be(empresaId);
        fixture.Documentos.Recebidos.Should().NotBeEmpty()
            .And.OnlyContain(documento => documento.EmpresaId == empresaId);
    }

    private sealed class Fixture(Guid empresaId)
    {
        public Fixture() : this(Empresa.PadraoId)
        {
        }

        public Fonte Fonte { get; } = new(empresaId, "Portal", "https://exemplo.com",
            TipoFonte.WebHtml, 60, Guid.NewGuid(), "Outro");
        public RelogioStub Relogio { get; } = new();
        public ExecucoesStub Execucoes { get; } = new();
        public DocumentosStub Documentos { get; } = new();
        public UnitOfWorkStub UnitOfWork { get; } = new();
        public LockStub Lock { get; } = new();
        public TestMeterFactory MeterFactory { get; } = new();
        public AuditoriaServiceStub Auditoria { get; } = new();
        public Exception? ErroColetor { get; set; }
        public FonteStub Fontes => _fontes ??= new FonteStub(Fonte);
        private FonteStub? _fontes;

        public ColetaExecutor CriarExecutor() => new(
            Fontes, Execucoes, Documentos,
            new ResolverStub(new CollectorStub(() => ErroColetor)), UnitOfWork,
            Auditoria, Lock, Relogio,
            new ColetaMetrics(MeterFactory, NullLogger<ColetaMetrics>.Instance),
            NullLogger<ColetaExecutor>.Instance);
    }

    private sealed class RelogioStub : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private sealed class LockStub : IFonteColetaLock, IFonteColetaLease
    {
        public int Aquisicoes { get; private set; }
        public IFonteColetaLease? PosseAtual => this;
        public bool EstaReivindicada => true;
        public Task<bool> TentarReivindicarAsync(CancellationToken token) => Task.FromResult(true);
        public Task RenovarAsync(CancellationToken token) => Task.CompletedTask;
        public Task ValidarTransacaoAsync(System.Data.Common.DbTransaction transaction, CancellationToken token) => Task.CompletedTask;
        public Task RenovarTransacaoAsync(System.Data.Common.DbTransaction transaction, CancellationToken token) => Task.CompletedTask;
        public Task<IFonteColetaLease?> TentarAdquirirAsync(Guid fonteId, CancellationToken token)
        {
            Aquisicoes++;
            return Task.FromResult<IFonteColetaLease?>(this);
        }
        public Task VerificarSessaoAsync(CancellationToken token) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FonteStub(Fonte fonte) : IFonteRepository
    {
        public int Falhas { get; private set; }
        public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ObterUltimasColetasAsync(
            IReadOnlyCollection<Guid> fonteIds, CancellationToken token) =>
            Task.FromResult<IReadOnlyDictionary<Guid, DateTimeOffset>>(
                new Dictionary<Guid, DateTimeOffset>());
        public Task<int> IncrementarFalhasConsecutivasAsync(Guid fonteId, CancellationToken token) =>
            Task.FromResult(++Falhas);
        public Task ZerarFalhasConsecutivasAsync(Guid fonteId, CancellationToken token)
        {
            Falhas = 0;
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<Guid>> ListarIdsAtivasVencidasAsync(
            DateTimeOffset agoraUtc, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task AdicionarAsync(Fonte item, CancellationToken token) => Task.CompletedTask;
        public Task<Fonte?> ObterPorIdAsync(Guid id, CancellationToken token) =>
            Task.FromResult<Fonte?>(id == fonte.Id ? fonte : null);
        public Task<(IReadOnlyList<Fonte> Itens, int Total)> ListarAsync(
            int pagina, int tamanhoPagina, TipoFonte? tipo, StatusFonte? status,
            string? contexto, string? busca, CancellationToken token) =>
            Task.FromResult<(IReadOnlyList<Fonte>, int)>(([], 0));
    }

    private sealed class ExecucoesStub : IExecucaoColetaRepository
    {
        public List<ExecucaoColeta> Itens { get; } = [];
        public Task AdicionarAsync(ExecucaoColeta execucao, CancellationToken token)
        {
            Itens.Add(execucao);
            return Task.CompletedTask;
        }
        public Task<ExecucaoColeta?> ObterPorIdAsync(Guid id, CancellationToken token) =>
            Task.FromResult(Itens.FirstOrDefault(x => x.Id == id));
        public Task<ExecucaoColeta?> ObterUltimaPorFonteAsync(Guid fonteId, CancellationToken token) =>
            Task.FromResult(Itens.Where(x => x.FonteId == fonteId)
                .OrderByDescending(x => x.Inicio).FirstOrDefault());
        public Task<IReadOnlyList<Guid>> ListarFontesEmAndamentoAsync(CancellationToken token) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyList<ExecucaoColeta>> ListarEmAndamentoPorFonteAsync(
            Guid fonteId, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<ExecucaoColeta>>(Itens.Where(x =>
                x.FonteId == fonteId && x.Status == StatusExecucaoColeta.EmAndamento).ToList());
        public Task<(IReadOnlyList<ExecucaoColeta> Itens, int Total)> ListarAsync(
            int pagina, int tamanhoPagina, Guid? fonteId, StatusExecucaoColeta? status,
            CancellationToken token) =>
            Task.FromResult<(IReadOnlyList<ExecucaoColeta>, int)>(([], 0));
    }

    private sealed class DocumentosStub : IDocumentoRepository
    {
        public IReadOnlyCollection<Documento> Recebidos { get; private set; } = [];
        public Exception? Erro { get; set; }
        public Task<int> InserirNovosAsync(
            IReadOnlyCollection<Documento> documentos, CancellationToken token)
        {
            Recebidos = documentos;
            return Erro is null ? Task.FromResult(documentos.Count) : Task.FromException<int>(Erro);
        }
        public Task<Documento?> ObterPorIdAsync(Guid id, CancellationToken token) =>
            Task.FromResult<Documento?>(null);
        public Task<(IReadOnlyList<Documento> Itens, int Total)> ListarAsync(
            int pagina, int tamanhoPagina, string? contexto, string? busca,
            string? tipo, DateTimeOffset? dataInicio, DateTimeOffset? dataFim,
            CancellationToken token) =>
            Task.FromResult<(IReadOnlyList<Documento>, int)>(([], 0));
    }

    private sealed class ResolverStub(IContentCollector collector) : ICollectorResolver
    {
        public IContentCollector Resolver(TipoFonte tipo) => collector;
    }

    private sealed class CollectorStub(Func<Exception?> obterErro) : IContentCollector
    {
        public bool Suporta(TipoFonte tipo) => true;
        public Task<IReadOnlyList<CollectedDocument>> ColetarAsync(
            string url, string? seletorConteudo, CancellationToken token)
        {
            var erro = obterErro();
            if (erro is not null)
                return Task.FromException<IReadOnlyList<CollectedDocument>>(erro);
            var item = new CollectedDocument("Documento", url, "WEB", url,
                null, "Conteúdo", null, new string('a', 64));
            return Task.FromResult<IReadOnlyList<CollectedDocument>>([item, item]);
        }
    }

    private sealed class UnitOfWorkStub : IUnitOfWork
    {
        public int Commits { get; private set; }
        public int Rollbacks { get; private set; }
        public Task BeginTransactionAsync(CancellationToken token) => Task.CompletedTask;
        public Task<int> CommitAsync(CancellationToken token)
        {
            Commits++;
            return Task.FromResult(1);
        }
        public Task CommitTransactionAsync(CancellationToken token) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken token)
        {
            Rollbacks++;
            return Task.CompletedTask;
        }
    }

    private sealed record RegistroCapturado(
        TipoEventoAuditoria Tipo, string Atividade, string Objeto, Guid? ObjetoId, string? Responsavel);

    private sealed class AuditoriaServiceStub : IAuditoriaService
    {
        public List<Guid> Empresas { get; } = [];
        public List<RegistroCapturado> Registros { get; } = [];

        public Task RegistrarAsync(TipoEventoAuditoria tipo, string atividade, string objeto,
            Guid? objetoId, CancellationToken cancellationToken) =>
            throw new NotSupportedException("A coleta deve informar a empresa da fonte.");

        public Task RegistrarAsync(TipoEventoAuditoria tipo, string atividade, string objeto,
            Guid? objetoId, Guid empresaId, CancellationToken cancellationToken)
        {
            Empresas.Add(empresaId);
            Registros.Add(new(tipo, atividade, objeto, objetoId, null));
            return Task.CompletedTask;
        }

        public Task RegistrarAsync(TipoEventoAuditoria tipo, string atividade, string objeto,
            Guid? objetoId, Guid empresaId, Guid? usuarioId, string responsavel,
            CancellationToken cancellationToken)
        {
            Empresas.Add(empresaId);
            Registros.Add(new(tipo, atividade, objeto, objetoId, responsavel));
            return Task.CompletedTask;
        }
    }
}
