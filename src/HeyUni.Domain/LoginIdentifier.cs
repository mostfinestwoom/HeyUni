using System.Text.RegularExpressions;

namespace HeyUni.Domain;

public static partial class LoginIdentifier
{
    [GeneratedRegex(@"\A[a-z0-9][a-z0-9._@-]{2,79}\z")]
    private static partial Regex Pattern { get; }

    /// <summary>Empieza por un número, así que un nombre no sirve. Se admiten letras después porque cada universidad usa su formato.</summary>
    [GeneratedRegex(@"\A[0-9][0-9a-z]{3,19}\z")]
    private static partial Regex Card { get; }

    [GeneratedRegex(@"[\s.-]")]
    private static partial Regex Separators { get; }

    /// <summary>Devuelve el identificador en minúsculas, o null si no puede pertenecer a ninguna cuenta.</summary>
    public static string? Normalize(string? value)
    {
        var login = value?.Trim().ToLowerInvariant();
        return login is not null && Pattern.IsMatch(login) ? login : null;
    }

    /// <summary>
    /// Carnet y universidad juntos, como 20001234@uam: dos universidades pueden repetir un número.
    /// Los separadores no cuentan, para que 00-12345-6 y 00123456 sean la misma cuenta.
    /// </summary>
    public static string? FromCard(string? university, string? card)
    {
        var number = Separators.Replace(card ?? "", "").ToLowerInvariant();
        return AcademicCatalog.Find(university) is not null && Card.IsMatch(number) ? $"{number}@{university}" : null;
    }
}
