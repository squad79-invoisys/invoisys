using FluentAssertions;
using FluentValidation;
using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Common.Authentication;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Empresas.AlterarStatusEmpresa;
using InvoiSys.Application.Empresas.CriarEmpresa;
using InvoiSys.Application.Empresas.ListarEmpresas;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Repositories;

namespace InvoiSys.UnitTests.Application.Empresas;

public sealed class EmpresasUseCasesTests
{
    private static readonly Guid EmpresaPlataformaId = Empresa.PadraoId;

    private static readonly CriarEmpresaRequest RequestValido = new(
        "Contoso Ltda",
        "12.345.678/0001-90",
        "Maria Admin",
        "maria@contoso.test",
        "Senha@Forte1");

    [Fact]
    public async Task CriarEmpresa_DeveCriarEmpresaEAdministradorNaMesmaTransacao()
    {
        var fixture = new Fixture();

        var resposta = await fixture.CriarEmpresa().ExecutarAsync(
            RequestValido,
            TestContext.Current.CancellationToken);

        var empresa = fixture.Empresas.Itens.Should().ContainSingle().Subject;
        empresa.Nome.Should().Be("Contoso Ltda");
        empresa.Documento.Should().Be("12345678000190");
        empresa.Ativa.Should().BeTrue();

        fixture.Usuarios.Criacoes.Should().ContainSingle()
            .Which.Should().Be((empresa.Id, "Maria Admin", "maria@contoso.test", "Administrador"));

        resposta.Empresa.Id.Should().Be(empresa.Id);
        resposta.Administrador.Email.Should().Be("maria@contoso.test");

        fixture.UnitOfWork.Eventos.Should().Equal("begin", "commit", "commit", "commit-transaction");
        fixture.Auditoria.Registros.Should().BeEquivalentTo(
        [
            (TipoEventoAuditoria.Empresa, "Empresa criada", (Guid?)null),
            (TipoEventoAuditoria.Usuario, "Administrador da empresa criado", (Guid?)empresa.Id)
        ]);
    }

    [Fact]
    public async Task CriarEmpresa_DeveDesfazerTudo_QuandoCriacaoDoAdministradorFalhar()
    {
        var fixture = new Fixture();
        fixture.Usuarios.Erro = new ConflictException("Já existe um usuário com este e-mail.");

        var act = () => fixture.CriarEmpresa().ExecutarAsync(
            RequestValido,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ConflictException>();
        fixture.UnitOfWork.Eventos.Should().Equal("begin", "commit", "rollback");
        fixture.Auditoria.Registros.Should().BeEmpty();
    }

    [Fact]
    public async Task CriarEmpresa_DeveRecusarCnpjJaCadastrado()
    {
        var fixture = new Fixture();
        fixture.Empresas.Itens.Add(new Empresa("Outra", "12345678000190"));

        var act = () => fixture.CriarEmpresa().ExecutarAsync(
            RequestValido,
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ConflictException>();
        fixture.UnitOfWork.Eventos.Should().BeEmpty();
        fixture.Usuarios.Criacoes.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", null, "Maria", "maria@contoso.test", "Senha@Forte1")]
    [InlineData("Contoso", "123", "Maria", "maria@contoso.test", "Senha@Forte1")]
    [InlineData("Contoso", null, "", "maria@contoso.test", "Senha@Forte1")]
    [InlineData("Contoso", null, "Maria", "email-invalido", "Senha@Forte1")]
    [InlineData("Contoso", null, "Maria", "maria@contoso.test", "fraca")]
    public async Task CriarEmpresa_DeveValidarRequest(
        string nome,
        string? documento,
        string adminNome,
        string adminEmail,
        string adminSenha)
    {
        var fixture = new Fixture();

        var act = () => fixture.CriarEmpresa().ExecutarAsync(
            new CriarEmpresaRequest(nome, documento, adminNome, adminEmail, adminSenha),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ValidationException>();
        fixture.Empresas.Itens.Should().BeEmpty();
        fixture.UnitOfWork.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarEmpresas_DeveMapearTodas()
    {
        var fixture = new Fixture();
        fixture.Empresas.Itens.Add(new Empresa("A"));
        fixture.Empresas.Itens.Add(new Empresa("B", "12345678000190"));

        var resposta = await new ListarEmpresasUseCase(fixture.Empresas)
            .ExecutarAsync(TestContext.Current.CancellationToken);

        resposta.Select(item => item.Nome).Should().Equal("A", "B");
        resposta[1].Documento.Should().Be("12345678000190");
    }

    [Fact]
    public async Task AlterarStatus_DeveDesativarEAuditar()
    {
        var fixture = new Fixture();
        var empresa = new Empresa("Contoso");
        fixture.Empresas.Itens.Add(empresa);

        var resposta = await fixture.AlterarStatus().ExecutarAsync(
            empresa.Id,
            new AlterarStatusEmpresaRequest(false),
            TestContext.Current.CancellationToken);

        resposta.Ativa.Should().BeFalse();
        empresa.Ativa.Should().BeFalse();
        fixture.Auditoria.Registros.Should().ContainSingle()
            .Which.Should().Be((TipoEventoAuditoria.Empresa, "Empresa desativada", (Guid?)null));
        fixture.UnitOfWork.Eventos.Should().Equal("commit");
        fixture.Usuarios.EmpresasComSessoesRevogadas.Should().Equal(empresa.Id);
    }

    [Fact]
    public async Task AlterarStatus_NaoDeveRevogarSessoes_AoReativar()
    {
        var fixture = new Fixture();
        var empresa = new Empresa("Contoso");
        empresa.Desativar();
        fixture.Empresas.Itens.Add(empresa);

        await fixture.AlterarStatus().ExecutarAsync(
            empresa.Id,
            new AlterarStatusEmpresaRequest(true),
            TestContext.Current.CancellationToken);

        empresa.Ativa.Should().BeTrue();
        fixture.Usuarios.EmpresasComSessoesRevogadas.Should().BeEmpty();
    }

    [Fact]
    public async Task AlterarStatus_NaoDeveGravar_QuandoStatusNaoMudar()
    {
        var fixture = new Fixture();
        var empresa = new Empresa("Contoso");
        fixture.Empresas.Itens.Add(empresa);

        await fixture.AlterarStatus().ExecutarAsync(
            empresa.Id,
            new AlterarStatusEmpresaRequest(true),
            TestContext.Current.CancellationToken);

        fixture.Auditoria.Registros.Should().BeEmpty();
        fixture.UnitOfWork.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task AlterarStatus_DeveRecusarDesativarAPropriaEmpresa()
    {
        var fixture = new Fixture();
        fixture.Empresas.Itens.Add(CriarEmpresaComId(EmpresaPlataformaId));

        var act = () => fixture.AlterarStatus().ExecutarAsync(
            EmpresaPlataformaId,
            new AlterarStatusEmpresaRequest(false),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<BusinessException>();
        fixture.UnitOfWork.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task AlterarStatus_DeveRetornarNotFound_QuandoEmpresaNaoExistir()
    {
        var fixture = new Fixture();

        var act = () => fixture.AlterarStatus().ExecutarAsync(
            Guid.NewGuid(),
            new AlterarStatusEmpresaRequest(false),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    private static Empresa CriarEmpresaComId(Guid id)
    {
        var empresa = new Empresa("Plataforma");
        typeof(Empresa).GetProperty(nameof(Empresa.Id))!.SetValue(empresa, id);
        return empresa;
    }

    private sealed class Fixture
    {
        public EmpresaRepositoryFake Empresas { get; } = new();
        public UserManagementServiceFake Usuarios { get; } = new();
        public AuditoriaServiceFake Auditoria { get; } = new();
        public UnitOfWorkFake UnitOfWork { get; } = new();
        public CurrentUserFake UsuarioAtual { get; } = new(EmpresaPlataformaId);

        public CriarEmpresaUseCase CriarEmpresa() =>
            new(new CriarEmpresaValidator(), Empresas, Usuarios, Auditoria, UnitOfWork);

        public AlterarStatusEmpresaUseCase AlterarStatus() =>
            new(Empresas, UsuarioAtual, Usuarios, Auditoria, UnitOfWork);
    }

    private sealed class EmpresaRepositoryFake : IEmpresaRepository
    {
        public List<Empresa> Itens { get; } = [];

        public Task<Empresa?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Itens.FirstOrDefault(item => item.Id == id));

        public Task<IReadOnlyList<Empresa>> ListarAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Empresa>>(Itens.OrderBy(item => item.Nome).ToList());

        public Task<bool> ExisteComDocumentoAsync(string documento, CancellationToken cancellationToken) =>
            Task.FromResult(Itens.Any(item => item.Documento == documento));

        public Task AdicionarAsync(Empresa empresa, CancellationToken cancellationToken)
        {
            Itens.Add(empresa);
            return Task.CompletedTask;
        }
    }

    private sealed class UserManagementServiceFake : IUserManagementService
    {
        public List<(Guid EmpresaId, string Nome, string Email, string Perfil)> Criacoes { get; } = [];
        public Exception? Erro { get; set; }
        public List<Guid> EmpresasComSessoesRevogadas { get; } = [];

        public Task RevogarSessoesDaEmpresaAsync(Guid empresaId, CancellationToken cancellationToken)
        {
            EmpresasComSessoesRevogadas.Add(empresaId);
            return Task.CompletedTask;
        }

        public Task<UserSummary> CriarNaEmpresaAsync(
            Guid empresaId,
            string nome,
            string email,
            string senha,
            string perfil,
            CancellationToken cancellationToken)
        {
            if (Erro is not null)
                throw Erro;

            Criacoes.Add((empresaId, nome, email, perfil));
            return Task.FromResult(new UserSummary(Guid.NewGuid(), nome, email, true, [perfil]));
        }

        public Task<UserSummary> CriarAsync(
            string nome, string email, string senha, string perfil, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<UserSummary>> ListarAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<UserSummary> DefinirStatusAsync(Guid usuarioId, bool ativo, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<UserSummary> RedefinirSenhaAsync(Guid usuarioId, string novaSenha, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<UserSummary> AlterarPropriaSenhaAsync(
            Guid usuarioId, string senhaAtual, string novaSenha, Guid? sessaoAtualId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class AuditoriaServiceFake : IAuditoriaService
    {
        public List<(TipoEventoAuditoria Tipo, string Atividade, Guid? EmpresaExplicita)> Registros { get; } = [];

        public Task RegistrarAsync(
            TipoEventoAuditoria tipo, string atividade, string objeto, Guid? objetoId,
            CancellationToken cancellationToken)
        {
            Registros.Add((tipo, atividade, null));
            return Task.CompletedTask;
        }

        public Task RegistrarAsync(
            TipoEventoAuditoria tipo, string atividade, string objeto, Guid? objetoId, Guid empresaId,
            CancellationToken cancellationToken)
        {
            Registros.Add((tipo, atividade, empresaId));
            return Task.CompletedTask;
        }

        public Task RegistrarAsync(
            TipoEventoAuditoria tipo, string atividade, string objeto, Guid? objetoId, Guid empresaId,
            Guid? usuarioId, string responsavel, CancellationToken cancellationToken)
        {
            Registros.Add((tipo, atividade, empresaId));
            return Task.CompletedTask;
        }
    }

    private sealed class UnitOfWorkFake : IUnitOfWork
    {
        public List<string> Eventos { get; } = [];

        public Task BeginTransactionAsync(CancellationToken cancellationToken)
        {
            Eventos.Add("begin");
            return Task.CompletedTask;
        }

        public Task<int> CommitAsync(CancellationToken cancellationToken)
        {
            Eventos.Add("commit");
            return Task.FromResult(1);
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken)
        {
            Eventos.Add("commit-transaction");
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken)
        {
            Eventos.Add("rollback");
            return Task.CompletedTask;
        }
    }

    private sealed class CurrentUserFake(Guid empresaId) : ICurrentUser
    {
        public Guid? UsuarioId { get; } = Guid.NewGuid();
        public string? Email => "plataforma@invoisys.test";
        public Guid? EmpresaId { get; } = empresaId;
        public bool EstaAutenticado => true;
    }
}
