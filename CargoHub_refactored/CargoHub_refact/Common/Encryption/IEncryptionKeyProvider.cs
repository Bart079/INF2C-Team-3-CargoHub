namespace Project.Encryption;

// implementatie moet thread-safe zijn wanneer gedeeld en mag geen sleutelmateriaal loggen.
public interface IEncryptionKeyProvider
{
    // Een unieke, niet-gevoelige identificatie voor de huidige schrijf sleutel 
    // (1-64 ASCII letters, cijfers, underscores of koppeltekens). 
    // ID's mogen nooit opnieuw worden gebruikt voor een andere sleutel.
    string ActiveKeyId { get; }

    // Return een nieuwe, door de aanroeper beheerde 32-byte sleutelbuffer, nooit een gedeeld/gecached array.
    // EncryptionService wist deze buffer na gebruik. Behoud oude lees sleutels voor bestaande payloads tijdens rotatie. 
    // Gooi CryptographicException als de gevraagde sleutel ontbreekt of niet beschikbaar is; genereer nooit een fallback sleutel.
    byte[] GetKey(string keyId);
}
