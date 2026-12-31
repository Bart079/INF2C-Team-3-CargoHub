using System.Security.Cryptography;
using Project.Encryption;

// Eenvoudige key provider voor de tests. Geeft een kopie van de sleutel terug
// en onthoudt die, zodat we kunnen controleren dat de service hem op nul zet.
internal sealed class TestKeyProvider : IEncryptionKeyProvider
{
    private static readonly byte[] SharedKey = RandomNumberGenerator.GetBytes(32);

    public string ActiveKeyId { get; set; } = "test-key";
    public Dictionary<string, byte[]> Keys { get; } = new()
    {
        ["test-key"] = SharedKey.ToArray()
    };
    public byte[]? LastReturnedKey { get; private set; }

    public byte[] GetKey(string keyId)
    {
        if (!Keys.TryGetValue(keyId, out byte[]? key))
            throw new CryptographicException("Test key not found.");

        LastReturnedKey = key.ToArray();
        return LastReturnedKey;
    }
}
