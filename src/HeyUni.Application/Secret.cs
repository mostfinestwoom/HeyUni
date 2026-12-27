using System.Security.Cryptography;
using System.Text;

namespace HeyUni.Application;

/// <summary>
/// Secreto aleatorio de alta entropía: el texto se entrega una vez y la base guarda solo su huella.
/// SHA-256 basta porque no hay nada que adivinar; una contraseña elegida por una persona sí necesita un hash lento.
/// </summary>
public sealed class Secret
{
    private Secret(string text) => (Text, Hash) = (text, HashOf(text));

    public string Text { get; }
    public byte[] Hash { get; }

    public static Secret SessionToken() => new(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)));

    /// <summary>Seis grupos de cuatro, sin caracteres que se confundan al copiarlos a mano: 120 bits.</summary>
    public static Secret RecoveryCode() => new(string.Join('-',
        Enumerable.Range(0, 6).Select(_ => RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 4))));

    public static byte[] HashOf(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));
}
