namespace HeyUni.Domain;

public static class BoundedText
{
    /// <summary>Recorta espacios y exige una longitud, contada en caracteres visibles para el usuario como en PostgreSQL.</summary>
    public static string Require(string? value, int minimum, int maximum, string code = "invalid_request")
    {
        var text = value?.Trim() ?? throw HeyUniException.Invalid(code);
        var length = Length(text);
        // PostgreSQL no admite el carácter nulo en textos.
        return length < minimum || length > maximum || text.Contains('\0') ? throw HeyUniException.Invalid(code) : text;
    }

    public static string? Optional(string? value, int maximum, string code = "invalid_request") =>
        string.IsNullOrWhiteSpace(value) ? null : Require(value, 1, maximum, code);

    /// <summary>Un emoji ocupa dos <c>char</c> en C#, pero un solo carácter en <c>char_length</c>.</summary>
    internal static int Length(string text) => text.EnumerateRunes().Count();
}
