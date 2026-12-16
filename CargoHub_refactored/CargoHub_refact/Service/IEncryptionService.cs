using System.Diagnostics.CodeAnalysis;

namespace Project.Encryption;

public interface IEncryptionService
{
    // Context is een stabiele veldidentificatie, bijvoorbeeld "Client.contact_email".
    // Dezelfde context moet worden gebruikt voor zowel encryptie als decryptie.
    [return: NotNullIfNotNull(nameof(plaintext))]
    string? Encrypt(string? plaintext, string context);

    [return: NotNullIfNotNull(nameof(payload))]
    string? Decrypt(string? payload, string context);
}
