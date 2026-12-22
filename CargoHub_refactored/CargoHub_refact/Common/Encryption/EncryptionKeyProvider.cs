using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
namespace Project.Encryption;

public sealed class EncryptionKeyProvider : IEncryptionKeyProvider
{
    private readonly IConfiguration _configuration;
    public string ActiveKeyId {
        get
        {
            string? configure =  _configuration["Encryption:ActiveKeyId"];
            if (string.IsNullOrWhiteSpace(configure))
            {
                throw new CryptographicException("keyid is null or whitespace.");
            }
            ValidateKeyId(configure);
            return configure;
        }
    }

    public EncryptionKeyProvider(IConfiguration con)
    {
        ArgumentNullException.ThrowIfNull(con);
        _configuration = con;
    }

    public byte[] GetKey(string keyId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ValidateKeyId(keyId);

        var path = _configuration[$"Encryption:KeyFiles:{keyId}"];
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new CryptographicException("Encryption key path is missing.");
        }

        string content = ReadKeyFile(path);

        return DecodeKey(content);
    }

    private static void ValidateKeyId(string keyId)
    {
        if (keyId.Length > 64) 
            throw new CryptographicException("keyid needs to be max 64 characters.", nameof(keyId));

        foreach(char i in keyId)
        {
            if (!char.IsAsciiLetterOrDigit(i) && i != '_' && i != '-')
            {
                throw new CryptographicException("keyId is invalid.", nameof(keyId));
            }
        }
    }

    private static string ReadKeyFile(string path)
    {
        string content;
        try
        {
            content = File.ReadAllText(path);
        }
        catch (FileNotFoundException)
        {
            throw new CryptographicException("file not found.");
        }
        catch (UnauthorizedAccessException)
        {
            throw new CryptographicException("No authorization.");
        }
        catch (IOException)
        {
            throw new CryptographicException("There went something wrong with reading the file.");
        }
        return content;
    }

    private static byte[] DecodeKey(string content)
    {
        byte[] key;
        try
        {
            key = Convert.FromBase64String(content);
        }
        catch (FormatException)
        {
            throw new CryptographicException("invalid text.");
        }
        
        if (key.Length != 32 )
        {
            CryptographicOperations.ZeroMemory(key);
            throw new CryptographicException("key has too many/little bytes");
        }
        return key;
    }
}