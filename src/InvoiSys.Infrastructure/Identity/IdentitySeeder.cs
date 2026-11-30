using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InvoiSys.Infrastructure.Identity;

public static class IdentitySeeder
{
    /// <summary>
    /// Cria os papéis e o administrador inicial. Exige o escopo em modo sistema,
    /// porque o e-mail do administrador precisa ser procurado em todas as empresas.
    /// </summary>
    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        IConfiguration configuration)
    {
        if (!serviceProvider.GetRequiredService<ITenantContext>().ModoSistema)
        {
            throw new InvalidOperationException(
                "O IdentitySeeder deve rodar num escopo em modo sistema.");
        }

        var roleManager =
            serviceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager =
            serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var roleName in RoleNames.Todos)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole<Guid>
                {
                    Id = Guid.NewGuid(),
                    Name = roleName,
                    NormalizedName = roleName.ToUpperInvariant()
                });
            }
        }

        var email = configuration["BootstrapAdmin:Email"];
        var password = configuration["BootstrapAdmin:Password"];
        var nome = configuration["BootstrapAdmin:Nome"] ?? "Administrador";

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            // A Empresa padrão vem da migration (HasData em EmpresaConfiguration).
            admin = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                Nome = nome,
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                Ativo = true,
                EmpresaId = Empresa.PadraoId
            };

            var createResult = await userManager.CreateAsync(admin, password);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Não foi possível criar o administrador inicial: " +
                    string.Join(" ", createResult.Errors.Select(error => error.Description)));
            }

            await userManager.AddToRoleAsync(admin, RoleNames.Administrador);
        }

        // Bancos anteriores ao multi-tenant já têm o administrador, mas sem o
        // papel de plataforma.
        if (!await userManager.IsInRoleAsync(admin, RoleNames.AdministradorPlataforma))
            await userManager.AddToRoleAsync(admin, RoleNames.AdministradorPlataforma);
    }
}
