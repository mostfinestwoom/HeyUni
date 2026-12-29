using System.Text.Json.Serialization;
using HeyUni.Domain;

namespace HeyUni.Application;

// Los datos de entrada se validan al construirse: no puede existir un registro con valores fuera de límite.
// Son clases y no records porque el ToString de un record incluiría la contraseña.
public sealed class Registration(string university, string studentCard, string password, string alias, string? career)
{
    public string University { get; } = AcademicCatalog.Find(university) is null ? throw HeyUniException.Invalid("invalid_university") : university;
    public string StudentCard { get; } = LoginIdentifier.FromCard(university, studentCard) is null ? throw HeyUniException.Invalid("invalid_card") : studentCard;
    public string Password { get; } = PasswordPolicy.Require(password);
    public string Alias { get; } = BoundedText.Require(alias, 2, 60, "invalid_alias");
    public string? Career { get; } = string.IsNullOrEmpty(career) ? null
        : AcademicCatalog.HasCareer(career) ? career : throw HeyUniException.Invalid("invalid_request");

    [JsonIgnore] public string Login => LoginIdentifier.FromCard(University, StudentCard)!;
    [JsonIgnore] public string UniversityName => AcademicCatalog.Find(University)!.Name;
}

/// <summary>Se entra con universidad y carnet. Las cuentas anteriores a ese cambio conservan su identificador libre.</summary>
public sealed class Credentials(string? login, string? university, string? studentCard, string? password)
{
    public string? Login { get; } = login ?? LoginIdentifier.FromCard(university, studentCard);
    public string? University { get; } = university;
    public string? StudentCard { get; } = studentCard;
    public string? Password { get; } = password;
}

public sealed class PasswordChange(string? current, string replacement)
{
    public string? Current { get; } = current;
    public string Replacement { get; } = PasswordPolicy.Require(replacement);
}

public sealed class Recovery(string? login, string? university, string? studentCard, string? code, string replacement)
{
    public string? Login { get; } = login ?? LoginIdentifier.FromCard(university, studentCard);
    public string? University { get; } = university;
    public string? StudentCard { get; } = studentCard;
    public string? Code { get; } = code;
    public string Replacement { get; } = PasswordPolicy.Require(replacement);
}

/// <summary>Identidad obtenida de una sesión válida, nunca de datos enviados por el cliente.</summary>
public sealed record Actor(Guid AccountId, string Login, Guid? UniversityId, Guid? StudentId);

public sealed record StoredAccount(Guid AccountId, string LoginIdentifier, string PasswordHash, bool Enabled);
public sealed record Registered(Guid AccountId, string RecoveryCode);
public sealed record RecoveryCode(string Code);

public sealed record Profile(Guid AccountId, string Alias, string Description, string? DeclaredUniversity,
    string? DeclaredCareer, string? Avatar, long? Version);

public sealed class ProfileEdit(string alias, string? description, string? declaredUniversity, string? declaredCareer, long version)
{
    public string Alias { get; } = BoundedText.Require(alias, 2, 60, "invalid_alias");
    public string Description { get; } = BoundedText.Require(description ?? "", 0, 300);
    public string? DeclaredUniversity { get; } = BoundedText.Optional(declaredUniversity, 120);
    public string? DeclaredCareer { get; } = BoundedText.Optional(declaredCareer, 120);
    public long Version { get; } = version;
}

public sealed record Activity(Guid Id, string Kind, Guid CommunityId, Guid PostId, string Title, string Body, DateTime CreatedAt);

public interface IAccountStore
{
    Task<Guid> Register(Registration registration, string passwordHash, byte[] recoveryHash, CancellationToken ct);
    Task<StoredAccount?> Find(string login, CancellationToken ct);
    /// <summary>Falso si la contraseña cambió después de comprobarla.</summary>
    Task<bool> OpenSession(Guid account, string verifiedHash, byte[] token, CancellationToken ct);
    Task<Actor?> UseSession(byte[] token, CancellationToken ct);
    Task CloseSession(byte[] token, CancellationToken ct);
    Task<bool> ReplacePassword(Guid actor, string currentHash, string newHash, byte[] keepSession, CancellationToken ct);
    Task<bool> Recover(string login, byte[] recovery, string newHash, byte[] nextRecovery, CancellationToken ct);

    Task<Profile> OwnProfile(Guid actor, CancellationToken ct);
    Task<Profile> VisibleProfile(Guid actor, Guid target, CancellationToken ct);
    Task<Profile> UpdateProfile(Guid actor, ProfileEdit edit, CancellationToken ct);
    Task SetAvatar(Guid actor, string? avatar, CancellationToken ct);
    Task<Page<Activity>> Activity(Guid actor, Guid target, Cursor? before, int limit, CancellationToken ct);
}

public interface IPasswordVault
{
    string Hash(string password);
    bool Matches(string hash, string password);
}

public sealed class AccountService(IAccountStore accounts, IPasswordVault passwords)
{
    // Se compara contra este hash cuando la cuenta no existe, para que ambas respuestas tarden lo mismo.
    private readonly Lazy<string> decoy = new(() => passwords.Hash(Secret.SessionToken().Text));

    public async Task<Registered> Register(Registration registration, CancellationToken ct)
    {
        var recovery = Secret.RecoveryCode();
        var id = await accounts.Register(registration, passwords.Hash(registration.Password), recovery.Hash, ct);
        return new(id, recovery.Text);
    }

    /// <summary>Abre una sesión y devuelve su token. El mismo fallo cubre cuenta inexistente, desactivada o contraseña errónea.</summary>
    public async Task<string> SignIn(Credentials credentials, CancellationToken ct)
    {
        var login = LoginIdentifier.Normalize(credentials.Login);
        var account = login is null ? null : await accounts.Find(login, ct);
        // El límite de longitud también se aplica aquí: es el único dato que cuesta CPU sin haber entrado.
        var password = PasswordPolicy.Accepts(credentials.Password) ? credentials.Password! : "";
        var matches = passwords.Matches(account?.PasswordHash ?? decoy.Value, password);
        var token = Secret.SessionToken();
        if (account is null || !matches || !await accounts.OpenSession(account.AccountId, account.PasswordHash, token.Hash, ct))
            throw new HeyUniException(FailureKind.Unauthenticated, "invalid_credentials");
        return token.Text;
    }

    /// <summary>Abre la cuenta de demostración sin contraseña. Solo se expone si la configuración lo activa.</summary>
    public async Task<string> SignInAsDemo(string login, CancellationToken ct)
    {
        var token = Secret.SessionToken();
        if (await accounts.Find(login, ct) is not { } account
            || !await accounts.OpenSession(account.AccountId, account.PasswordHash, token.Hash, ct))
            throw new HeyUniException(FailureKind.Unavailable, "demo_unavailable");
        return token.Text;
    }

    public async Task ChangePassword(Actor actor, string sessionToken, PasswordChange change, CancellationToken ct)
    {
        var account = await accounts.Find(actor.Login, ct);
        if (account is null || !PasswordPolicy.Accepts(change.Current) || !passwords.Matches(account.PasswordHash, change.Current!)
            || !await accounts.ReplacePassword(actor.AccountId, account.PasswordHash, passwords.Hash(change.Replacement),
                Secret.HashOf(sessionToken), ct))
            throw HeyUniException.Invalid("wrong_password");
    }

    /// <summary>Solo admite universidades y carreras del catálogo, o el valor que ya tenía la cuenta.</summary>
    public async Task<Profile> UpdateProfile(Guid actor, ProfileEdit edit, CancellationToken ct)
    {
        var current = await accounts.OwnProfile(actor, ct);
        if ((edit.DeclaredUniversity is { } university && university != current.DeclaredUniversity && !AcademicCatalog.HasUniversity(university))
            || (edit.DeclaredCareer is { } career && career != current.DeclaredCareer && !AcademicCatalog.HasCareer(career)))
            throw HeyUniException.Invalid("invalid_request");
        return await accounts.UpdateProfile(actor, edit, ct);
    }

    /// <summary>Cambia la contraseña con el código de un solo uso y devuelve el siguiente código.</summary>
    public async Task<RecoveryCode> Recover(Recovery recovery, CancellationToken ct)
    {
        var next = Secret.RecoveryCode();
        var login = LoginIdentifier.Normalize(recovery.Login);
        var code = Secret.HashOf(recovery.Code?.Trim().ToUpperInvariant() ?? "");
        // El hash se calcula siempre, exista o no la cuenta, para no revelarlo por el tiempo de respuesta.
        var hash = passwords.Hash(recovery.Replacement);
        if (login is null || !await accounts.Recover(login, code, hash, next.Hash, ct))
            throw HeyUniException.Invalid("invalid_recovery");
        return new(next.Text);
    }
}
