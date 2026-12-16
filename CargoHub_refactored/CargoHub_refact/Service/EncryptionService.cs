using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace Project.Encryption;

public sealed class EncryptionService : IEncryptionService
{
    private const string Version = "v1";
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly IEncryptionKeyProvider _keyProvider;

    public EncryptionService(IEncryptionKeyProvider keyProvider)
    {
        ArgumentNullException.ThrowIfNull(keyProvider);
        _keyProvider = keyProvider;
    }

    [return: NotNullIfNotNull(nameof(plaintext))]
    public string? Encrypt(string? plaintext, string context)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(context);
        if (plaintext is null)
            return null;

        string keyId = _keyProvider.ActiveKeyId;
        if (!IsValidKeyId(keyId))
            throw new CryptographicException("Invalid encryption key identifier.");

        byte[] plaintextBytes = Utf8.GetBytes(plaintext);
        byte[]? key = null;
        try
        {
            key = GetValidatedKey(keyId);
            byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
            byte[] tag = new byte[TagSize];
            byte[] ciphertext = new byte[plaintextBytes.Length];

            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plaintextBytes, ciphertext, tag, AssociatedData(keyId, context));

            return $"{Version}:{keyId}:{Convert.ToBase64String(nonce)}:" +
                $"{Convert.ToBase64String(tag)}:{Convert.ToBase64String(ciphertext)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
            if (key is not null)
                CryptographicOperations.ZeroMemory(key);
        }
    }

    [return: NotNullIfNotNull(nameof(payload))]
    public string? Decrypt(string? payload, string context)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(context);
        if (payload is null)
            return null;

        // Hou lege ciphertext over bij het decoderen van een lege string.
        string[] parts = payload.Split(':', 6, StringSplitOptions.None);
        if (parts.Length != 5 || parts[0] != Version || !IsValidKeyId(parts[1]))
            throw new CryptographicException("Invalid encrypted payload.");

        string keyId = parts[1];
        byte[] nonce = DecodeBase64(parts[2]);
        byte[] tag = DecodeBase64(parts[3]);
        byte[] ciphertext = DecodeBase64(parts[4]);
        if (nonce.Length != NonceSize || tag.Length != TagSize)
            throw new CryptographicException("Invalid encrypted payload.");

        byte[] plaintextBytes = new byte[ciphertext.Length];
        byte[]? key = null;
        try
        {
            key = GetValidatedKey(keyId);
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintextBytes, AssociatedData(keyId, context));
            return Utf8.GetString(plaintextBytes);
        }
        catch (DecoderFallbackException)
        {
            throw new CryptographicException("Invalid encrypted payload.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
            if (key is not null)
                CryptographicOperations.ZeroMemory(key);
        }
    }

    private byte[] GetValidatedKey(string keyId)
    {
        byte[] key = _keyProvider.GetKey(keyId);
        if (key is null)
            throw new CryptographicException("Encryption key unavailable.");
        if (key.Length == KeySize)
            return key;

        CryptographicOperations.ZeroMemory(key);
        throw new CryptographicException("Encryption key must be 32 bytes.");
    }

    private static bool IsValidKeyId(string? keyId)
    {
        if (string.IsNullOrEmpty(keyId) || keyId.Length > 64)
            return false;

        foreach (char character in keyId)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character != '_' && character != '-')
                return false;
        }

        return true;
    }

    // Bind de encrypte waarde aan zijn versie, sleutel-ID en veldcontext.
    private static byte[] AssociatedData(string keyId, string context)
    {
        return Utf8.GetBytes($"CargoHub:{Version}:{keyId}:{context}");
    }

    private static byte[] DecodeBase64(string value)
    {
        try
        {
            byte[] decoded = Convert.FromBase64String(value);
            if (!string.Equals(Convert.ToBase64String(decoded), value, StringComparison.Ordinal))
                throw new CryptographicException("Invalid encrypted payload.");
            return decoded;
        }
        catch (FormatException)
        {
            throw new CryptographicException("Invalid encrypted payload.");
        }
    }
}
