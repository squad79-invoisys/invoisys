using System.Text;
using FluentAssertions;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;
using InvoiSys.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InvoiSys.IntegrationTests.Infrastructure;

[Collection("Aspire")]
public sealed class DocumentoRepositoryIntegrationTests(PostgresFixture fixture)
    : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task InserirNovosAsync_DevePersistirCamposEIgnorarDuplicata()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (execucao, _) = await CriarExecucaoAsync(dbContext);
        var repository = new DocumentoRepository(dbContext);
        var unitOfWork = new UnitOfWork(dbContext);
        var dataPublicacao = DateTimeOffset.UtcNow.AddDays(-1);
        var documento = new Documento(
            Empresa.PadraoId,
            execucao.Id,
            "Título",
            UrlUnica(),
            "WEB",
            "Portal",
            "Legislação",
            dataPublicacao,
            "Conteúdo",
            "{\"origem\":\"teste\"}",
            Hash('A'));

        await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var primeira = await repository.InserirNovosAsync(
            [documento],
            TestContext.Current.CancellationToken);
        var segunda = await repository.InserirNovosAsync(
            [documento],
            TestContext.Current.CancellationToken);
        await unitOfWork.CommitTransactionAsync(TestContext.Current.CancellationToken);

        primeira.Should().Be(1);
        segunda.Should().Be(0);

        var persistido = await dbContext.Documentos
            .AsNoTracking()
            .SingleAsync(x => x.Id == documento.Id, TestContext.Current.CancellationToken);
        persistido.Titulo.Should().Be("Título");
        persistido.Contexto.Should().Be("Legislação");
        persistido.DataPublicacao.Should().BeCloseTo(dataPublicacao, TimeSpan.FromMilliseconds(1));
        persistido.ConteudoTextual.Should().Be("Conteúdo");
        persistido.Metadados.Should().Be("{\"origem\": \"teste\"}");
    }

    [Fact]
    public async Task InserirNovosAsync_MesmaUrlComHashesDiferentes_DevePreservarVersoes()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (execucao, _) = await CriarExecucaoAsync(dbContext);
        var repository = new DocumentoRepository(dbContext);
        var unitOfWork = new UnitOfWork(dbContext);
        var url = UrlUnica();
        var versoes = new[]
        {
            CriarDocumento(execucao.Id, url, Hash('A')),
            CriarDocumento(execucao.Id, url, Hash('B'))
        };

        await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var inseridos = await repository.InserirNovosAsync(
            versoes,
            TestContext.Current.CancellationToken);
        await unitOfWork.CommitTransactionAsync(TestContext.Current.CancellationToken);

        inseridos.Should().Be(2);
        var persistidos = await dbContext.Documentos
            .AsNoTracking()
            .Where(x => x.UrlOriginal == url)
            .ToListAsync(TestContext.Current.CancellationToken);
        persistidos.Should().HaveCount(2);
    }

    [Fact]
    public async Task InserirNovosAsync_Concorrente_DeveRetornarUmEZero()
    {
        Guid primeiraExecucaoId;
        Guid segundaExecucaoId;

        await using (var setup = fixture.CreateDbContext())
        {
            var (primeira, fonte) = await CriarExecucaoAsync(setup);
            var segunda = ExecucaoColeta.IniciarManual(Empresa.PadraoId, fonte.Id, Guid.NewGuid());
            setup.ExecucoesColeta.Add(segunda);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            primeiraExecucaoId = primeira.Id;
            segundaExecucaoId = segunda.Id;
        }

        var url = UrlUnica();
        var hash = Hash('C');

        async Task<int> InserirAsync(Guid execucaoId)
        {
            await using var dbContext = fixture.CreateDbContext();
            var repository = new DocumentoRepository(dbContext);
            var unitOfWork = new UnitOfWork(dbContext);
            await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);
            var quantidade = await repository.InserirNovosAsync(
                [CriarDocumento(execucaoId, url, hash)],
                TestContext.Current.CancellationToken);
            await unitOfWork.CommitTransactionAsync(TestContext.Current.CancellationToken);
            return quantidade;
        }

        var resultados = await Task.WhenAll(
            InserirAsync(primeiraExecucaoId),
            InserirAsync(segundaExecucaoId));

        resultados.Should().BeEquivalentTo([0, 1]);
    }

    [Fact]
    public async Task ListarAsync_DeveBuscarPeloConteudoTextual()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (execucao, _) = await CriarExecucaoAsync(dbContext);
        var repository = new DocumentoRepository(dbContext);
        var unitOfWork = new UnitOfWork(dbContext);
        var termo = $"termo{Guid.NewGuid():N}";
        var comTermo = CriarDocumentoComTexto(
            execucao.Id,
            "Portaria sem o termo no título",
            $"O texto menciona {termo} no meio do conteúdo.",
            Hash('K'));
        var semTermo = CriarDocumentoComTexto(
            execucao.Id,
            "Portaria sem o termo no título",
            "Conteúdo sem relação com a busca.",
            Hash('M'));

        await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await repository.InserirNovosAsync(
            [comTermo, semTermo],
            TestContext.Current.CancellationToken);
        await unitOfWork.CommitTransactionAsync(TestContext.Current.CancellationToken);

        var (itens, total) = await repository.ListarAsync(
            1,
            10,
            null,
            termo.ToUpperInvariant(),
            null,
            null,
            null,
            TestContext.Current.CancellationToken);

        total.Should().Be(1);
        itens.Should().ContainSingle().Which.Id.Should().Be(comTermo.Id);
    }

    [Fact]
    public async Task IndiceUnico_DeveSuportarUrlAsciiCom2048Caracteres()
    {
        await ValidarUrlLongaAsync(CriarUrlLonga('a', 2048));
    }

    [Fact(Skip = "PostgreSQL 18.3 rejeita esta chave B-tree com SQLSTATE 54000; consulte docs/validacao-indice-documentos.md.")]
    public async Task IndiceUnico_DeveSuportarUrlMultibyteProximaDe2048Caracteres()
    {
        await ValidarUrlLongaAsync(CriarUrlLongaMultibyte(2000));
    }

    [Fact]
    public async Task IndiceUnico_DeveExistirERejeitarInsercaoDiretaDuplicada()
    {
        await using var dbContext = fixture.CreateDbContext();
        var (execucao, _) = await CriarExecucaoAsync(dbContext);
        var url = UrlUnica();
        var hash = Hash('U');
        dbContext.Documentos.AddRange(
            CriarDocumento(execucao.Id, url, hash),
            CriarDocumento(execucao.Id, url, hash));

        var act = () => dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var exception = await act.Should().ThrowAsync<DbUpdateException>();
        var postgresException = exception.Which.InnerException
            .Should().BeOfType<PostgresException>().Subject;
        postgresException.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        postgresException.ConstraintName.Should().Be("IX_documentos_EmpresaId_UrlOriginal_Hash");
    }

    [Fact]
    public async Task Migration_DeveInterromperSemExcluirDuplicatasHistoricas()
    {
        var databaseName = $"invoisys_guard_{Guid.NewGuid():N}";
        var adminConnectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString)
        {
            Database = "postgres"
        }.ConnectionString;
        var testConnectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString)
        {
            Database = databaseName
        }.ConnectionString;

        await ExecutarNoAdminAsync($"CREATE DATABASE \"{databaseName}\";");

        try
        {
            var options = new DbContextOptionsBuilder<InvoiSys.Infrastructure.Data.ApplicationDbContext>()
                .UseNpgsql(testConnectionString)
                .Options;
            await using var dbContext = new InvoiSys.Infrastructure.Data.ApplicationDbContext(
                options, InvoiSys.Infrastructure.Data.TenantSistema.Instancia);
            var migrator = dbContext.GetService<IMigrator>();
            await migrator.MigrateAsync(
                "20261005160439_AdicionaContextoFonteEDocumento",
                TestContext.Current.CancellationToken);

            // O banco está no esquema antigo (antes de empresas): os dados entram
            // por SQL para não depender do modelo atual do EF.
            var ct = TestContext.Current.CancellationToken;
            var fonteId = Guid.NewGuid();
            var execucaoId = Guid.NewGuid();
            var usuarioId = Guid.NewGuid();
            var url = UrlUnica();
            var hash = Hash('D');
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO fontes ("Id", "Nome", "Url", "Tipo", "Status", "PeriodicidadeMinutos",
                    "CriadoEm", "CriadoPorUsuarioId", "Contexto")
                VALUES ({fonteId}, 'Fonte', {url}, 'WebHtml', 'Ativa', 30,
                    now(), {usuarioId}, 'Legislação')
                """, ct);
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO execucoes_coleta ("Id", "FonteId", "Inicio", "Status",
                    "TipoExecucao", "QuantidadeDocumentos")
                VALUES ({execucaoId}, {fonteId}, now(), 'Concluida', 'Automatica', 0)
                """, ct);
            for (var i = 0; i < 2; i++)
            {
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO documentos ("Id", "ExecucaoColetaId", "Titulo", "UrlOriginal",
                        "Tipo", "Origem", "Contexto", "DataColeta", "Hash")
                    VALUES ({Guid.NewGuid()}, {execucaoId}, 'Documento', {url},
                        'WEB', 'Portal', 'Legislação', now(), {hash})
                    """, ct);
            }

            var act = () => migrator.MigrateAsync(cancellationToken: ct);

            var exception = await act.Should().ThrowAsync<PostgresException>();
            exception.Which.MessageText.Should().Contain("existem documentos duplicados");
            (await dbContext.Database
                    .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM documentos")
                    .SingleAsync(ct))
                .Should().Be(2);
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await ExecutarNoAdminAsync($"""
                SELECT pg_terminate_backend(pid)
                FROM pg_stat_activity
                WHERE datname = '{databaseName}' AND pid <> pg_backend_pid();
                """);
            await ExecutarNoAdminAsync($"DROP DATABASE IF EXISTS \"{databaseName}\";");
        }

        async Task ExecutarNoAdminAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(adminConnectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
    }

    private async Task ValidarUrlLongaAsync(string url)
    {
        await using var dbContext = fixture.CreateDbContext();
        var (execucao, _) = await CriarExecucaoAsync(dbContext);
        var repository = new DocumentoRepository(dbContext);
        var unitOfWork = new UnitOfWork(dbContext);
        var documento = CriarDocumento(execucao.Id, url, Hash('L'));

        await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);
        var quantidade = await repository.InserirNovosAsync(
            [documento],
            TestContext.Current.CancellationToken);
        await unitOfWork.CommitTransactionAsync(TestContext.Current.CancellationToken);

        quantidade.Should().Be(1,
            $"a URL possui {url.Length} caracteres e {Encoding.UTF8.GetByteCount(url)} bytes");
    }

    private static async Task<(ExecucaoColeta Execucao, Fonte Fonte)> CriarExecucaoAsync(
        DbContext dbContext)
    {
        var fonte = new Fonte(
            Empresa.PadraoId,
            $"Fonte {Guid.NewGuid():N}",
            UrlUnica(),
            TipoFonte.WebHtml,
            30,
            Guid.NewGuid(),
            "Legislação");
        var execucao = ExecucaoColeta.IniciarManual(Empresa.PadraoId, fonte.Id, Guid.NewGuid());
        dbContext.Add(fonte);
        dbContext.Add(execucao);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (execucao, fonte);
    }

    private static Documento CriarDocumento(Guid execucaoId, string url, string hash) =>
        new(
            Empresa.PadraoId,
            execucaoId,
            "Documento",
            url,
            "WEB",
            "Portal",
            "Legislação",
            null,
            "Conteúdo",
            null,
            hash);

    private static Documento CriarDocumentoComTexto(
        Guid execucaoId,
        string titulo,
        string conteudo,
        string hash) =>
        new(
            Empresa.PadraoId,
            execucaoId,
            titulo,
            UrlUnica(),
            "WEB",
            "Portal",
            "Legislação",
            null,
            conteudo,
            null,
            hash);

    private static string CriarUrlLonga(char caractere, int tamanho)
    {
        const string prefixo = "https://exemplo.com/";
        return prefixo + new string(caractere, tamanho - prefixo.Length);
    }

    private static string CriarUrlLongaMultibyte(int tamanho)
    {
        const string prefixo = "https://exemplo.com/";
        var caracteres = Enumerable.Range(0, tamanho - prefixo.Length)
            .Select(indice => (char)(0x4E00 + indice % 2_000))
            .ToArray();
        return prefixo + new string(caracteres);
    }

    private static string UrlUnica() => $"https://exemplo.com/{Guid.NewGuid():N}";
    private static string Hash(char caractere) => new(caractere, 64);
}
