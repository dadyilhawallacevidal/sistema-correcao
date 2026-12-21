using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Validacao;
using SistemaCorrecao.Identidade.Application.Services;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Infra.Dados;

namespace SistemaCorrecao.Api.Inicializacao;

/// <summary>Migrações (quando habilitadas) e o primeiro AdminGeral.</summary>
public static class PreparacaoDoBanco
{
    private const string EmailDeDesenvolvimento = "admin@sistema.local";

    public static async Task PrepararAsync(WebApplication app, CancellationToken ct = default)
    {
        await using var escopo = app.Services.CreateAsyncScope();
        var configuracao = app.Configuration;

        if (configuracao.GetValue<bool>("Banco:MigrarNaInicializacao"))
        {
            await escopo.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(ct);
        }

        var email = configuracao["AdminGeral:Email"];
        var senha = configuracao["AdminGeral:Senha"];
        var gerada = false;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(senha))
        {
            if (!app.Environment.IsDevelopment())
            {
                app.Logger.LogWarning("AdminGeral__Email e AdminGeral__Senha não definidos; nenhum administrador semeado.");
                return;
            }

            email = string.IsNullOrWhiteSpace(email) ? EmailDeDesenvolvimento : email;
            senha = string.IsNullOrWhiteSpace(senha) ? PoliticaSenha.GerarTemporaria() : senha;
            gerada = true;
        }

        if (!EmailHelper.Valido(email) || PoliticaSenha.Validar(senha, email, null).Count > 0)
        {
            throw new InvalidOperationException(
                "AdminGeral__Email deve ser um e-mail válido e AdminGeral__Senha deve atender à política "
                + "(10 a 128 caracteres, com maiúscula, minúscula e dígito).");
        }

        var semeador = escopo.ServiceProvider.GetRequiredService<SemeadorAdminGeral>();
        var nome = configuracao["AdminGeral:Nome"] ?? "Administrador Geral";
        if (await semeador.SemearAsync(nome, email, senha, ct) && gerada)
        {
            // Só em Development: é a única forma de conhecer a senha gerada.
            app.Logger.LogWarning(
                "AdminGeral de desenvolvimento criado: {Email} / senha temporária {Senha}", email, senha);
        }
    }
}
