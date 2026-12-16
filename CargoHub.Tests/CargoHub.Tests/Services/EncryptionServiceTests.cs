using System.Security.Cryptography;
using System.Text;
using Project.Encryption;

public class EncryptionServiceTests
{
    private const string Context = "Client.contact_email";
    private const string AndereContext = "Account.email";
    private const string Email = "test@example.com";

    private readonly TestKeyProvider _keyProvider = new();
    private readonly EncryptionService _service;

    public EncryptionServiceTests()
    {
        _service = new EncryptionService(_keyProvider);
    }

    // Normaal gebruik

    [Theory]
    [InlineData(Email)]
    [InlineData("José de Vries – 日本語 🔒")] // speciale tekens en emoji
    [InlineData("")]
    [InlineData("  text with spaces  ")]
    public void EncryptAndDecrypt_ReturnsOriginalValue(string value)
    {
        string encrypted = _service.Encrypt(value, Context);

        Assert.Equal(value, _service.Decrypt(encrypted, Context));
    }

    [Fact]
    public void EncryptAndDecrypt_Null_ReturnsNullWithoutKey()
    {
        // Zonder sleutels mag null nog steeds werken: er is niets om te versleutelen.
        _keyProvider.Keys.Clear();

        Assert.Null(_service.Encrypt(null, Context));
        Assert.Null(_service.Decrypt(null, Context));
        Assert.Null(_keyProvider.LastReturnedKey);
    }

    [Fact]
    public void Encrypt_ReturnsExpectedPayloadFormat()
    {
        string encrypted = _service.Encrypt(Email, Context);
        string[] parts = encrypted.Split(':');

        // Formaat: versie:sleutel-id:nonce:tag:ciphertext
        Assert.Equal(5, parts.Length);
        Assert.Equal("v1", parts[0]);
        Assert.Equal(_keyProvider.ActiveKeyId, parts[1]);
        Assert.Equal(12, Convert.FromBase64String(parts[2]).Length); // nonce
        Assert.Equal(16, Convert.FromBase64String(parts[3]).Length); // tag
        Assert.Equal(Encoding.UTF8.GetByteCount(Email), Convert.FromBase64String(parts[4]).Length);
        Assert.DoesNotContain(Email, encrypted);
    }

    [Fact]
    public void Encrypt_SameValue_UsesDifferentNonces()
    {
        string first = _service.Encrypt(Email, Context);
        string second = _service.Encrypt(Email, Context);

        Assert.NotEqual(first.Split(':')[2], second.Split(':')[2]);
        Assert.NotEqual(first, second);
        Assert.Equal(_service.Decrypt(first, Context), _service.Decrypt(second, Context));
    }

    // Foute sleutel, context of aangepaste data

    [Fact]
    public void Decrypt_WrongKey_ThrowsCryptographicException()
    {
        string encrypted = _service.Encrypt(Email, Context);
        byte[] wrongKey = _keyProvider.Keys[_keyProvider.ActiveKeyId].ToArray();
        wrongKey[0] ^= 1; // één bit omdraaien is genoeg
        _keyProvider.Keys[_keyProvider.ActiveKeyId] = wrongKey;

        Assert.ThrowsAny<CryptographicException>(() => _service.Decrypt(encrypted, Context));
    }

    [Fact]
    public void Decrypt_WrongContext_ThrowsCryptographicException()
    {
        string encrypted = _service.Encrypt(Email, Context);

        Assert.ThrowsAny<CryptographicException>(() =>
            _service.Decrypt(encrypted, AndereContext));
    }

    [Theory]
    [InlineData(2)] // nonce
    [InlineData(3)] // authenticatietag
    [InlineData(4)] // ciphertext
    public void Decrypt_TamperedPayload_ThrowsCryptographicException(int partIndex)
    {
        string[] parts = _service.Encrypt(Email, Context).Split(':');
        byte[] bytes = Convert.FromBase64String(parts[partIndex]);
        bytes[0] ^= 1;
        parts[partIndex] = Convert.ToBase64String(bytes);

        Assert.ThrowsAny<CryptographicException>(() =>
            _service.Decrypt(string.Join(":", parts), Context));
    }

    [Fact]
    public void Decrypt_ChangedKeyIdWithSameKey_ThrowsCryptographicException()
    {
        // Zelfde sleutel onder een andere naam: het sleutel-id zit in de AAD,
        // dus ontsleutelen moet alsnog mislukken.
        string[] parts = _service.Encrypt(Email, Context).Split(':');
        _keyProvider.Keys["other-key"] = _keyProvider.Keys[_keyProvider.ActiveKeyId].ToArray();
        parts[1] = "other-key";

        Assert.ThrowsAny<CryptographicException>(() =>
            _service.Decrypt(string.Join(":", parts), Context));
    }

    // Ongeldige payloads

    [Theory]
    [InlineData("")]                                            // leeg
    [InlineData(Email)]                                         // geen payload, gewoon tekst
    [InlineData("v2:test-key:AA==:AA==:AA==")]                  // onbekende versie
    [InlineData("v1:test-key:AA==:AA==")]                       // een deel te weinig
    [InlineData("v1:test-key:AA==:AA==:AA==:extra")]            // een deel te veel
    [InlineData("v1:bad key:AA==:AA==:AA==")]                   // ongeldig sleutel-id
    [InlineData("v1:test-key:!:AA==:AA==")]                     // nonce is geen base64
    [InlineData("v1:test-key:AA==:AA==:AA==")]                  // nonce en tag hebben de verkeerde lengte
    public void Decrypt_InvalidPayload_ThrowsCryptographicException(string payload)
    {
        Assert.ThrowsAny<CryptographicException>(() => _service.Decrypt(payload, Context));
    }

    [Fact]
    public void Decrypt_NonCanonicalBase64_ThrowsCryptographicException()
    {
        // Een extra spatie achter de nonce hoort niet geaccepteerd te worden.
        string[] parts = _service.Encrypt(Email, Context).Split(':');
        parts[2] += " ";

        Assert.ThrowsAny<CryptographicException>(() =>
            _service.Decrypt(string.Join(":", parts), Context));
    }

    // Ongeldige input en configuratie

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void EncryptAndDecrypt_InvalidContext_ThrowsArgumentException(string? context)
    {
        string encrypted = _service.Encrypt(Email, Context);

        Assert.ThrowsAny<ArgumentException>(() => _service.Encrypt("text", context!));
        Assert.ThrowsAny<ArgumentException>(() => _service.Decrypt(encrypted, context!));
    }

    [Fact]
    public void Constructor_MissingProvider_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new EncryptionService(null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(16)] // geldige AES-grootte, maar wij eisen 32 bytes
    [InlineData(24)] // idem
    [InlineData(33)]
    public void EncryptAndDecrypt_InvalidKeyLength_ThrowsCryptographicException(int length)
    {
        string encrypted = _service.Encrypt(Email, Context);
        _keyProvider.Keys[_keyProvider.ActiveKeyId] = RandomNumberGenerator.GetBytes(length);

        Assert.ThrowsAny<CryptographicException>(() => _service.Encrypt("text", Context));
        Assert.ThrowsAny<CryptographicException>(() => _service.Decrypt(encrypted, Context));
    }

    [Fact]
    public void EncryptAndDecrypt_MissingKey_ThrowsCryptographicException()
    {
        string encrypted = _service.Encrypt(Email, Context);
        _keyProvider.Keys.Clear();

        Assert.ThrowsAny<CryptographicException>(() => _service.Encrypt("text", Context));
        Assert.ThrowsAny<CryptographicException>(() => _service.Decrypt(encrypted, Context));
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad:key")]  // dubbele punt breekt het payloadformaat
    [InlineData("bad key")]
    [InlineData("clé")]      // alleen ASCII-letters, cijfers, '-' en '_'
    public void Encrypt_InvalidKeyId_ThrowsCryptographicException(string keyId)
    {
        _keyProvider.ActiveKeyId = keyId;

        Assert.ThrowsAny<CryptographicException>(() => _service.Encrypt("text", Context));
    }

    [Fact]
    public void Encrypt_KeyIdTooLong_ThrowsCryptographicException()
    {
        _keyProvider.ActiveKeyId = new string('a', 65); // maximum is 64

        Assert.ThrowsAny<CryptographicException>(() => _service.Encrypt("text", Context));
    }

    // ---------- Sleutelrotatie ----------

    [Fact]
    public void EncryptAndDecrypt_AfterKeyRotation_UsesCorrectKey()
    {
        string oldPayload = _service.Encrypt("old value", Context);

        // Nieuwe sleutel actief maken; de oude blijft beschikbaar.
        _keyProvider.Keys.Add("new-key", RandomNumberGenerator.GetBytes(32));
        _keyProvider.ActiveKeyId = "new-key";
        string newPayload = _service.Encrypt("new value", Context);

        Assert.Equal("test-key", oldPayload.Split(':')[1]);
        Assert.Equal("new-key", newPayload.Split(':')[1]);
        Assert.Equal("old value", _service.Decrypt(oldPayload, Context));
        Assert.Equal("new value", _service.Decrypt(newPayload, Context));

        // Als de oude sleutel weg is, kan alleen de oude data niet meer gelezen worden.
        _keyProvider.Keys.Remove("test-key");
        Assert.ThrowsAny<CryptographicException>(() => _service.Decrypt(oldPayload, Context));
        Assert.Equal("new value", _service.Decrypt(newPayload, Context));
    }

    // ---------- Sleutel uit het geheugen wissen ----------

    [Fact]
    public void EncryptAndDecrypt_ClearsReturnedKeyBuffer()
    {
        string encrypted = _service.Encrypt(Email, Context);
        Assert.All(_keyProvider.LastReturnedKey!, value => Assert.Equal((byte)0, value));

        Assert.Equal(Email, _service.Decrypt(encrypted, Context));
        Assert.All(_keyProvider.LastReturnedKey!, value => Assert.Equal((byte)0, value));
    }

    [Fact]
    public void Decrypt_AuthenticationFails_ClearsReturnedKeyBuffer()
    {
        string encrypted = _service.Encrypt(Email, Context);

        Assert.ThrowsAny<CryptographicException>(() => _service.Decrypt(encrypted, AndereContext));
        Assert.All(_keyProvider.LastReturnedKey!, value => Assert.Equal((byte)0, value));
    }

    // ---------- Vaste testvectoren en ongeldige tekst ----------

    [Fact]
    public void Decrypt_KnownPayload_ReturnsExpectedValue()
    {
        // Vaste testvector, zodat we merken als het payloadformaat of de AAD per ongeluk verandert.
        // Sleutel = bytes 0..31, nonce = bytes 0..11, AAD = "CargoHub:v1:test-key:Client.contact_email".
        _keyProvider.Keys["test-key"] = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        const string payload = "v1:test-key:AAECAwQFBgcICQoL:2gJWXRIV0EBAZx983pn4Cw==:M2elb4WAunrgMfvun4oXAA==";

        Assert.Equal(Email, _service.Decrypt(payload, Context));
    }

    [Fact]
    public void Decrypt_AuthenticatedInvalidUtf8_ThrowsCryptographicException()
    {
        // Zelfde sleutel en AAD als hierboven, maar de plaintext is de losse byte 0xFF.
        // De tag klopt dus wel, alleen is het geen geldige UTF-8.
        _keyProvider.Keys["test-key"] = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        const string payload = "v1:test-key:AAECAwQFBgcICQoL:O77je1k8Ui4JW7PwBdLHaA==:uA==";

        Assert.ThrowsAny<CryptographicException>(() => _service.Decrypt(payload, Context));
    }

    [Fact]
    public void Encrypt_InvalidUtf16_ThrowsEncoderFallbackException()
    {
        // Een los surrogaat (0xD800) is geen geldige UTF-16.
        string invalidText = new string((char)0xd800, 1);

        Assert.Throws<EncoderFallbackException>(() => _service.Encrypt(invalidText, Context));
    }

    // ---------- Hulpklasse ----------

    // Eenvoudige key provider voor de tests. Geeft een kopie van de sleutel terug
    // en onthoudt die, zodat we kunnen controleren dat de service hem op nul zet.
    private sealed class TestKeyProvider : IEncryptionKeyProvider
    {
        public string ActiveKeyId { get; set; } = "test-key";
        public Dictionary<string, byte[]> Keys { get; } = new()
        {
            ["test-key"] = RandomNumberGenerator.GetBytes(32)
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
}