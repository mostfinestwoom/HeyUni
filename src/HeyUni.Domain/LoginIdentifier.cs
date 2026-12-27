using System.Text.RegularExpressions;

namespace HeyUni.Domain;

public static partial class LoginIdentifier
{
    [GeneratedRegex(@"\A[a-z0-9][a-z0-9._@-]{2,79}\z")]
    private static partial Regex Pattern { get; }

    /// <summary>Devuelve el identificador en minúsculas, o null si no puede pertenecer a ninguna cuenta.</summary>
    public static string? Normalize(string? value)
    {
        var login = value?.Trim().ToLowerInvariant();
        return login is not null && Pattern.IsMatch(login) ? login : null;
    }

    public static string Require(string? value) => Normalize(value) ?? throw HeyUniException.Invalid("invalid_login");
}
