namespace HeyUni.Domain;

public enum FailureKind { Invalid, Unauthenticated, Forbidden, Unavailable, Conflict }

/// <summary>Fallo esperado. El código viaja al cliente; nunca lleva detalles internos.</summary>
public sealed class HeyUniException(FailureKind kind, string code) : Exception(code)
{
    public FailureKind Kind { get; } = kind;
    public string Code => Message;

    public static HeyUniException Invalid(string code) => new(FailureKind.Invalid, code);
}
