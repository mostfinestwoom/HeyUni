using HeyUni.Application;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace HeyUni.Infrastructure;

/// <summary>PBKDF2-SHA512 con sal por contraseña, mediante el PasswordHasher de ASP.NET Core Identity.</summary>
internal sealed class PasswordVault : IPasswordVault
{
    // 210 000 iteraciones: recomendación de OWASP para SHA-512. El valor queda guardado dentro de cada hash.
    private readonly PasswordHasher<object> hasher =
        new(Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));

    public string Hash(string password) => hasher.HashPassword(this, password);

    public bool Matches(string hash, string password) =>
        hasher.VerifyHashedPassword(this, hash, password) != PasswordVerificationResult.Failed;
}
