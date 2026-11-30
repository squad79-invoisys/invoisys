using System.Globalization;
using System.Text;
using FluentValidation;
using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Fontes.Arquivo;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Exceptions;

namespace InvoiSys.Application.Fontes.ImportarFontes;

/// <summary>
/// Cadastra em lote as fontes de um arquivo JSON, XML ou CSV. Cada item passa
/// pelo caso de uso de cadastro, de modo que as regras sejam as mesmas do
/// cadastro manual; um item inválido é recusado sozinho, sem impedir os demais.
/// </summary>
public sealed class ImportarFontesUseCase(
    ICriarFonteUseCase criarFonteUseCase,
    ICurrentUser currentUser) : IImportarFontesUseCase
{
    public const int TamanhoMaximoBytes = 1_048_576;
    public const int LimiteItens = 100;
    public const string ContextoPadrao = "Outro";

    public async Task<ImportarFontesResponse> ExecutarAsync(
        Stream arquivo,
        CancellationToken cancellationToken)
    {
        if (currentUser.UsuarioId is null)
            throw new UnauthorizedException("Usuário não autenticado.");

        var texto = await LerTextoAsync(arquivo, cancellationToken);
        var registros = LeitorFontesArquivo.Ler(texto);

        if (registros.Count == 0)
            throw new BusinessException("O arquivo não tem fontes.");

        if (registros.Count > LimiteItens)
            throw new BusinessException(
                $"O arquivo deve ter no máximo {LimiteItens} fontes.");

        var rejeitadas = new List<ItemRejeitado>();
        var urlsCadastradas = new Dictionary<string, int>(StringComparer.Ordinal);
        var cadastradas = 0;

        foreach (var registro in registros)
        {
            var motivo = await ProcessarAsync(registro, urlsCadastradas, cancellationToken);

            if (motivo is null)
                cadastradas++;
            else
                rejeitadas.Add(new ItemRejeitado(registro.Posicao, motivo));
        }

        return new ImportarFontesResponse(registros.Count, cadastradas, rejeitadas);
    }

    private async Task<string?> ProcessarAsync(
        RegistroFonteArquivo registro,
        Dictionary<string, int> urlsCadastradas,
        CancellationToken cancellationToken)
    {
        if (registro.ErroLeitura is not null)
            return registro.ErroLeitura;

        var url = registro.Url.Trim();
        var tipoTexto = registro.Tipo.Trim();
        var periodicidadeTexto = registro.Periodicidade.Trim();

        var tipoNome = Enum.GetNames<TipoFonte>().FirstOrDefault(
            n => string.Equals(n, tipoTexto, StringComparison.OrdinalIgnoreCase));
        if (tipoNome is null)
            return $"Tipo inválido: '{tipoTexto}'. Use Rss, Atom, WebHtml ou Pdf.";

        var tipo = Enum.Parse<TipoFonte>(tipoNome);

        if (!int.TryParse(
                periodicidadeTexto,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var periodicidade))
            return $"Periodicidade inválida: '{periodicidadeTexto}'. Informe um número inteiro de minutos.";

        var contexto = registro.Contexto.Trim();
        if (string.IsNullOrWhiteSpace(contexto))
            contexto = ContextoPadrao;

        var seletor = string.IsNullOrWhiteSpace(registro.SeletorConteudo)
            ? null
            : registro.SeletorConteudo.Trim();

        if (urlsCadastradas.TryGetValue(url, out var posicaoAnterior))
            return $"URL repetida no arquivo (já cadastrada pela linha {posicaoAnterior}).";

        try
        {
            await criarFonteUseCase.ExecutarAsync(
                new CriarFonteRequest(registro.Nome, url, tipo, periodicidade, contexto, seletor),
                cancellationToken);
        }
        catch (ValidationException ex)
        {
            return string.Join(
                " ",
                ex.Errors.Select(e => e.ErrorMessage).Distinct());
        }
        catch (InvoiSysException ex) when (ex is not UnauthorizedException)
        {
            return string.Join(" ", ex.GetErrors());
        }
        catch (DomainException ex)
        {
            return ex.Message;
        }

        urlsCadastradas[url] = registro.Posicao;
        return null;
    }

    private static async Task<string> LerTextoAsync(
        Stream arquivo,
        CancellationToken cancellationToken)
    {
        using var memoria = new MemoryStream();
        var buffer = new byte[8192];
        long total = 0;
        int lidos;

        while ((lidos = await arquivo.ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += lidos;
            if (total > TamanhoMaximoBytes)
                throw new BusinessException("O arquivo deve ter no máximo 1 MB.");

            memoria.Write(buffer, 0, lidos);
        }

        if (total == 0)
            throw new BusinessException("O arquivo está vazio.");

        var utf8 = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true);

        try
        {
            return utf8.GetString(memoria.GetBuffer(), 0, (int)memoria.Length)
                .TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            throw new BusinessException("O arquivo deve estar em UTF-8.");
        }
    }
}
