using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using InvoiSys.Application.ApiKeys;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Infrastructure.Identity;

namespace InvoiSys.UnitTests.Infrastructure;

public sealed class ApiKeyServiceTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GerarChave_DeveSeguirFormatoComPrefixoESegredoDe32Bytes()
    {
        var (chave, prefixo) = ApiKeyService.GerarChave();

        chave.Should().HaveLength(ApiKeyService.TamanhoChave);
        chave.Should().StartWith($"isk_{prefixo}_");
        prefixo.Should().HaveLength(ApiKey.TamanhoPrefixo)
            .And.MatchRegex("^[a-z0-9]{8}$");

        var segredo = chave[(4 + ApiKey.TamanhoPrefixo + 1)..];
        Base64Url.DecodeFromChars(segredo).Should().HaveCount(ApiKeyService.TamanhoSegredoBytes);
    }

    [Fact]
    public void GerarChave_DeveGerarValoresDiferentesACadaChamada()
    {
        var chaves = Enumerable.Range(0, 50)
            .Select(_ => ApiKeyService.GerarChave())
            .ToList();

        chaves.Select(item => item.Chave).Should().OnlyHaveUniqueItems();
        chaves.Select(item => item.Prefixo).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void TentarExtrairPrefixo_DeveAceitarChaveGerada()
    {
        var (chave, prefixo) = ApiKeyService.GerarChave();

        ApiKeyService.TentarExtrairPrefixo(chave, out var extraido).Should().BeTrue();
        extraido.Should().Be(prefixo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("isk_")]
    [InlineData("isk_abcd1234")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.assinatura")]
    [InlineData("isk_ABCD1234_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("isk_abcd1234-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("isk_abcd1234_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("isk_abcd1234_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("isk_abcd1234_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA+")]
    [InlineData("isk_abcd1234_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA ")]
    [InlineData("ISK_abcd1234_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void TentarExtrairPrefixo_DeveRecusarFormatoInvalido(string? chave)
    {
        ApiKeyService.TentarExtrairPrefixo(chave, out var prefixo).Should().BeFalse();
        prefixo.Should().BeEmpty();
    }

    [Fact]
    public void CalcularHash_DeveSerSha256HexDaChaveInteira()
    {
        var (chave, _) = ApiKeyService.GerarChave();

        var hash = ApiKeyService.CalcularHash(chave);

        hash.Should().HaveLength(ApiKey.TamanhoHash).And.MatchRegex("^[0-9A-F]{64}$");
        hash.Should().Be(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(chave))));
        hash.Should().NotContain(chave[(4 + ApiKey.TamanhoPrefixo + 1)..]);
    }

    [Fact]
    public void HashConfere_DeveAceitarAChaveOriginal()
    {
        var (chave, _) = ApiKeyService.GerarChave();
        var hash = ApiKeyService.CalcularHash(chave);

        ApiKeyService.HashConfere(chave, hash).Should().BeTrue();
        ApiKeyService.HashConfere(chave, hash.ToLowerInvariant()).Should().BeTrue();
    }

    [Fact]
    public void HashConfere_DeveRecusarChaveComMesmoPrefixoESegredoDiferente()
    {
        var (chave, _) = ApiKeyService.GerarChave();
        var hash = ApiKeyService.CalcularHash(chave);
        var ultimo = chave[^1] == 'A' ? 'B' : 'A';
        var adulterada = chave[..^1] + ultimo;

        ApiKeyService.HashConfere(adulterada, hash).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABC")]
    [InlineData("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ")]
    public void HashConfere_DeveRecusarHashAusenteOuMalformado_SemLancar(string? hash)
    {
        var (chave, _) = ApiKeyService.GerarChave();

        ApiKeyService.HashConfere(chave, hash).Should().BeFalse();
    }

    [Fact]
    public void HashConfere_DeveUsarComparacaoEmTempoConstante()
    {
        // A garantia de tempo constante vem de CryptographicOperations.FixedTimeEquals;
        // aqui conferimos que o código usa essa primitiva e não compara strings.
        var codigo = File.ReadAllText(LocalizarFonte("ApiKeyService.cs"));

        codigo.Should().Contain("CryptographicOperations.FixedTimeEquals(recebido, esperado)");
        codigo.Should().NotContain("hashArmazenado ==");
        codigo.Should().NotContain("string.Equals(hash");
    }

    [Fact]
    public void PodeAutenticar_DeveAceitarChaveAtivaSemValidade()
    {
        ApiKeyService.PodeAutenticar(NovaChave(), empresaAtiva: true, criadorAtivo: true, Agora)
            .Should().BeTrue();
    }

    [Fact]
    public void PodeAutenticar_DeveAceitarChaveDentroDaValidade()
    {
        var chave = NovaChave();
        chave.ExpiraEm = Agora.AddMinutes(1);

        ApiKeyService.PodeAutenticar(chave, empresaAtiva: true, criadorAtivo: true, Agora).Should().BeTrue();
    }

    [Fact]
    public void PodeAutenticar_DeveRecusarChaveRevogada()
    {
        var chave = NovaChave();
        chave.RevogadaEm = Agora.AddDays(-1);

        ApiKeyService.PodeAutenticar(chave, empresaAtiva: true, criadorAtivo: true, Agora).Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PodeAutenticar_DeveRecusarChaveExpirada(int minutos)
    {
        var chave = NovaChave();
        chave.ExpiraEm = Agora.AddMinutes(minutos);

        ApiKeyService.PodeAutenticar(chave, empresaAtiva: true, criadorAtivo: true, Agora).Should().BeFalse();
    }

    [Fact]
    public void PodeAutenticar_DeveRecusarChaveDeEmpresaInativa()
    {
        ApiKeyService.PodeAutenticar(NovaChave(), empresaAtiva: false, criadorAtivo: true, Agora)
            .Should().BeFalse();
    }

    [Fact]
    public void PodeAutenticar_DeveRecusarChaveDeCriadorInativo()
    {
        ApiKeyService.PodeAutenticar(NovaChave(), empresaAtiva: true, criadorAtivo: false, Agora)
            .Should().BeFalse();
    }

    [Fact]
    public void DeveRegistrarUso_DeveGravarNoMaximoUmaVezPorMinuto()
    {
        ApiKeyService.DeveRegistrarUso(null, Agora).Should().BeTrue();
        ApiKeyService.DeveRegistrarUso(Agora.AddSeconds(-30), Agora).Should().BeFalse();
        ApiKeyService.DeveRegistrarUso(Agora.AddSeconds(-59), Agora).Should().BeFalse();
        ApiKeyService.DeveRegistrarUso(Agora.AddMinutes(-1), Agora).Should().BeTrue();
        ApiKeyService.DeveRegistrarUso(Agora.AddHours(-1), Agora).Should().BeTrue();
    }

    [Theory]
    [InlineData(new string[0], new[] { EscoposApiKey.Leitura })]
    [InlineData(new[] { "leitura" }, new[] { EscoposApiKey.Leitura })]
    [InlineData(new[] { "escrita" }, new[] { EscoposApiKey.Leitura, EscoposApiKey.Escrita })]
    [InlineData(new[] { "ESCRITA", " leitura ", "escrita" }, new[] { EscoposApiKey.Leitura, EscoposApiKey.Escrita })]
    public void NormalizarEscopos_DeveIncluirLeituraEDeduplicar(string[] informados, string[] esperados)
    {
        ApiKeyService.NormalizarEscopos(informados).Should().Equal(esperados);
    }

    [Fact]
    public void NormalizarEscopos_DeveAceitarListaNula()
    {
        ApiKeyService.NormalizarEscopos(null).Should().Equal(EscoposApiKey.Leitura);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("")]
    public void NormalizarEscopos_DeveRecusarEscopoDesconhecido(string escopo)
    {
        var act = () => ApiKeyService.NormalizarEscopos([EscoposApiKey.Leitura, escopo]);

        act.Should().Throw<BusinessException>().WithMessage("Escopo inválido*");
    }

    private static ApiKey NovaChave() =>
        new()
        {
            EmpresaId = Guid.NewGuid(),
            Nome = "ERP",
            Prefixo = "abcd1234",
            Hash = new string('A', ApiKey.TamanhoHash),
            Escopos = [EscoposApiKey.Leitura],
            CriadaEm = Agora.AddDays(-10),
            CriadaPorUsuarioId = Guid.NewGuid()
        };

    private static string LocalizarFonte(string nomeArquivo)
    {
        var diretorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (diretorio is not null && !File.Exists(Path.Combine(diretorio.FullName, "InvoiSys.sln")))
            diretorio = diretorio.Parent;

        diretorio.Should().NotBeNull("os testes rodam dentro do repositório");
        return Path.Combine(
            diretorio!.FullName, "src", "InvoiSys.Infrastructure", "Identity", nomeArquivo);
    }
}
