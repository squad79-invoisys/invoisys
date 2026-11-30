using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Exceptions;

namespace InvoiSys.Domain.Entities;

public sealed class Fonte
{
    /// <summary>
    /// Quantidade de falhas seguidas de coleta que gera um alerta para a fonte.
    /// </summary>
    public const int LimiteFalhasConsecutivasAlerta = 3;

    private Fonte()
    {
    }

    public Fonte(
        Guid empresaId,
        string nome,
        string url,
        TipoFonte tipo,
        int periodicidadeMinutos,
        Guid criadoPorUsuarioId,
        string contexto,
        string? seletorConteudo = null)
    {
        ValidarNome(nome);
        ValidarUrl(url);
        ValidarPeriodicidade(periodicidadeMinutos);
        ValidarContexto(contexto);
        ValidarSeletorConteudo(seletorConteudo, tipo);

        if (empresaId == Guid.Empty)
            throw new DomainException("A empresa da fonte é obrigatória.");

        if (criadoPorUsuarioId == Guid.Empty)
            throw new DomainException("O usuário responsável pelo cadastro é obrigatório.");

        Id = Guid.NewGuid();
        EmpresaId = empresaId;
        Nome = nome.Trim();
        Url = url.Trim();
        Tipo = tipo;
        PeriodicidadeMinutos = periodicidadeMinutos;
        Contexto = contexto.Trim();
        SeletorConteudo = NormalizarSeletor(seletorConteudo);
        Status = StatusFonte.Ativa;
        CriadoEm = DateTimeOffset.UtcNow;
        CriadoPorUsuarioId = criadoPorUsuarioId;
    }

    public Guid Id { get; private set; }
    public Guid EmpresaId { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public string Url { get; private set; } = string.Empty;
    public TipoFonte Tipo { get; private set; }
    public StatusFonte Status { get; private set; }
    public int PeriodicidadeMinutos { get; private set; }
    public string Contexto { get; private set; } = string.Empty;

    /// <summary>
    /// Seletor CSS opcional que delimita o conteúdo principal da página.
    /// Vale apenas para fontes do tipo WebHtml. Quando vazio, o coletor usa a
    /// extração padrão de article, main ou body.
    /// </summary>
    public string? SeletorConteudo { get; private set; }

    /// <summary>
    /// Quando verdadeiro, o worker deixa de coletar a fonte automaticamente,
    /// mesmo que ela esteja ativa. A coleta manual continua permitida.
    /// </summary>
    public bool AgendamentoPausado { get; private set; }

    /// <summary>
    /// Falhas de coleta seguidas desde o último sucesso. É mantido pelo
    /// repositório com atualizações atômicas para não depender do estado
    /// rastreado em memória após rollbacks.
    /// </summary>
    public int FalhasConsecutivas { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }
    public Guid CriadoPorUsuarioId { get; private set; }
    public DateTimeOffset? AlteradoEm { get; private set; }
    public Guid? AlteradoPorUsuarioId { get; private set; }

    public void Atualizar(
        string nome,
        string url,
        TipoFonte tipo,
        int periodicidadeMinutos,
        Guid usuarioId,
        string contexto,
        string? seletorConteudo = null)
    {
        ValidarNome(nome);
        ValidarUrl(url);
        ValidarPeriodicidade(periodicidadeMinutos);
        ValidarContexto(contexto);
        ValidarSeletorConteudo(seletorConteudo, tipo);

        Nome = nome.Trim();
        Url = url.Trim();
        Tipo = tipo;
        PeriodicidadeMinutos = periodicidadeMinutos;
        Contexto = contexto.Trim();
        SeletorConteudo = NormalizarSeletor(seletorConteudo);
        RegistrarAlteracao(usuarioId);
    }

    public void Ativar(Guid usuarioId)
    {
        Status = StatusFonte.Ativa;
        RegistrarAlteracao(usuarioId);
    }

    public void Desativar(Guid usuarioId)
    {
        Status = StatusFonte.Inativa;
        RegistrarAlteracao(usuarioId);
    }

    public void PausarAgendamento(Guid usuarioId)
    {
        AgendamentoPausado = true;
        RegistrarAlteracao(usuarioId);
    }

    public void RetomarAgendamento(Guid usuarioId)
    {
        AgendamentoPausado = false;
        RegistrarAlteracao(usuarioId);
    }

    /// <summary>
    /// Estima a próxima coleta automática com a mesma regra do worker:
    /// a última execução (ou a criação) somada à periodicidade.
    /// Retorna nulo quando a fonte não será coletada automaticamente.
    /// </summary>
    public DateTimeOffset? CalcularProximaColeta(DateTimeOffset? ultimaColeta)
    {
        if (Status != StatusFonte.Ativa || AgendamentoPausado)
            return null;

        return (ultimaColeta ?? CriadoEm).AddMinutes(PeriodicidadeMinutos);
    }

    /// <summary>
    /// Indica se a contagem atual de falhas acabou de atingir o limite.
    /// O alerta é emitido uma única vez por sequência de falhas.
    /// </summary>
    public static bool DeveAlertarFalhas(int falhasConsecutivas) =>
        falhasConsecutivas == LimiteFalhasConsecutivasAlerta;

    private void RegistrarAlteracao(Guid usuarioId)
    {
        if (usuarioId == Guid.Empty)
            throw new DomainException("O usuário responsável pela alteração é obrigatório.");

        AlteradoEm = DateTimeOffset.UtcNow;
        AlteradoPorUsuarioId = usuarioId;
    }

    private static void ValidarNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("O nome da fonte é obrigatório.");
    }

    private static void ValidarUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new DomainException("A URL da fonte é inválida.");
        }
    }

    private static void ValidarPeriodicidade(int periodicidadeMinutos)
    {
        if (periodicidadeMinutos <= 0)
            throw new DomainException("A periodicidade deve ser maior que zero.");
    }

    private static void ValidarContexto(string contexto)
    {
        if (string.IsNullOrWhiteSpace(contexto))
            throw new DomainException("O contexto da fonte é obrigatório.");

        if (contexto.Trim().Length > 100)
            throw new DomainException("O contexto da fonte deve ter no máximo 100 caracteres.");
    }

    private static void ValidarSeletorConteudo(string? seletorConteudo, TipoFonte tipo)
    {
        if (string.IsNullOrWhiteSpace(seletorConteudo))
            return;

        if (tipo != TipoFonte.WebHtml)
        {
            throw new DomainException(
                "O seletor de conteúdo só pode ser usado em fontes do tipo WebHtml.");
        }

        if (seletorConteudo.Trim().Length > 200)
            throw new DomainException("O seletor de conteúdo deve ter no máximo 200 caracteres.");
    }

    private static string? NormalizarSeletor(string? seletorConteudo) =>
        string.IsNullOrWhiteSpace(seletorConteudo) ? null : seletorConteudo.Trim();
}
