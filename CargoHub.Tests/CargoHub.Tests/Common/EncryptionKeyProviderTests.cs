using Xunit;
using Project.Encryption;
using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;

public class EncryptionKeyProviderTests
{
    [Fact]
    public void GetKey_ValidKey_Returns32Bytes()
    {
        string tempFile = Path.GetTempFileName();
        try
        {
            //arrange
            byte[] key = RandomNumberGenerator.GetBytes(32);
            string base64Key = Convert.ToBase64String(key);
            File.WriteAllText(tempFile, base64Key);


            var settings = new Dictionary<string, string?>
            {
                ["Encryption:ActiveKeyId"] = "key-v1",
                ["Encryption:KeyFiles:key-v1"] = tempFile
            };

            var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

            var provider = new EncryptionKeyProvider(configuration);

            byte[] result = provider.GetKey("key-v1");
            //assert
            Assert.Equal(32, result.Length);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetKey_InvalidKeyLength_ThrowsCryptographicException()
    {
        string tempFile = Path.GetTempFileName();
        try
        {
            //arrange
            byte[] key = RandomNumberGenerator.GetBytes(16);
            string base64Key = Convert.ToBase64String(key);
            File.WriteAllText(tempFile, base64Key);

            var settings = new Dictionary<string, string?>
            {
                ["Encryption:ActiveKeyId"] = "key-v1",
                ["Encryption:KeyFiles:key-v1"] = tempFile
            };

            var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

            var provider = new EncryptionKeyProvider(configuration);

            //assert
            Assert.Throws<CryptographicException>(() => provider.GetKey("key-v1"));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetKey_InvalidBase64_ThrowsCryptographicException()
    {
        string tempFile = Path.GetTempFileName();
        try
        {
            //arrange
            File.WriteAllText(tempFile, "geen-geldige-base64");

            var settings = new Dictionary<string, string?>
            {
                ["Encryption:ActiveKeyId"] = "key-v1",
                ["Encryption:KeyFiles:key-v1"] = tempFile
            };

            var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

            var provider = new EncryptionKeyProvider(configuration);

            //assert
            Assert.Throws<CryptographicException>(() => provider.GetKey("key-v1"));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void GetKey_FileNotFound_ThrowsCryptographicException()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Encryption:ActiveKeyId"] = "key-v1",
            ["Encryption:KeyFiles:key-v1"] = "missingKeyFile"
        };

        var configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(settings)
        .Build();

        var provider = new EncryptionKeyProvider(configuration);

        //assert
        Assert.Throws<CryptographicException>(() => provider.GetKey("key-v1"));
    }

    [Fact]
    public void GetKey_MissingKeyPath_ThrowsCryptographicException()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Encryption:ActiveKeyId"] = "key-v1"
        };

        var configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(settings)
        .Build();

        var provider = new EncryptionKeyProvider(configuration);

        //assert
        Assert.Throws<CryptographicException>(() => provider.GetKey("key-v1"));
    }

    [Fact]
    public void ActiveKeyId_MissingConfiguration_ThrowsCryptographicException()
    {

        var settings = new Dictionary<string, string?>();

        var configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(settings)
        .Build();

        var provider = new EncryptionKeyProvider(configuration);

        //assert
        Assert.Throws<CryptographicException>(() =>
        {
            _ = provider.ActiveKeyId;
        });
    }

    [Fact]
    public void GetKey_InvalidKeyId_ThrowsCryptographicException()
    {
        var settings = new Dictionary<string, string?>();

        var configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(settings)
        .Build();

        var provider = new EncryptionKeyProvider(configuration);

        //assert
        Assert.Throws<CryptographicException>(() => provider.GetKey("key@v1"));
    }

    [Fact]
    public void GetKey_KeyIdTooLong_ThrowsCryptographicException()
    {
        var settings = new Dictionary<string, string?>();

        var configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(settings)
        .Build();

        var provider = new EncryptionKeyProvider(configuration);

        string keyId = new string('a', 65);
        //assert
        Assert.Throws<CryptographicException>(() => provider.GetKey(keyId));
    }

    [Fact]
    public void GetKey_ReturnsDifferentArrays()
    {
        string tempFile = Path.GetTempFileName();
        try
        {
            //arrange
            byte[] key = RandomNumberGenerator.GetBytes(32);
            string base64Key = Convert.ToBase64String(key);
            File.WriteAllText(tempFile, base64Key);


            var settings = new Dictionary<string, string?>
            {
                ["Encryption:ActiveKeyId"] = "key-v1",
                ["Encryption:KeyFiles:key-v1"] = tempFile
            };

            var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

            var provider = new EncryptionKeyProvider(configuration);
            
            byte[] keyone = provider.GetKey("key-v1");
            byte[] keytwo = provider.GetKey("key-v1");

            Assert.NotSame(keyone, keytwo);
            Assert.Equal(keyone, keytwo);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}