namespace HeyUni.Domain;

public static class PasswordPolicy
{
    public const int Minimum = 12;
    /// <summary>El máximo evita que un texto enorme convierta el cálculo del hash en un ataque.</summary>
    public const int Maximum = 128;

    public static bool Accepts(string? password) =>
        password is not null && password.Length <= Maximum && BoundedText.Length(password) >= Minimum;

    public static string Require(string? password) =>
        Accepts(password) ? password! : throw HeyUniException.Invalid("invalid_password");
}
