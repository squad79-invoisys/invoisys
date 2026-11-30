namespace InvoiSys.Infrastructure.Identity;

public static class RoleNames
{
    public const string Administrador = "Administrador";
    public const string Operador = "Operador";
    public const string Consulta = "Consulta";

    /// <summary>Gerencia empresas. Não pode ser atribuído pela tela de usuários de uma empresa.</summary>
    public const string AdministradorPlataforma = "AdministradorPlataforma";

    public static readonly string[] Todos =
        [Administrador, Operador, Consulta, AdministradorPlataforma];

    /// <summary>Perfis que um Administrador pode dar aos usuários da própria empresa.</summary>
    public static readonly string[] DeEmpresa =
        [Administrador, Operador, Consulta];
}
