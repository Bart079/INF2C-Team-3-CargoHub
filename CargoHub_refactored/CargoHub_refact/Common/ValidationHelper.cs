using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace Project.Common;

internal static class ValidationHelper
{
    private static readonly EmailAddressAttribute EmailValidator = new();
    private static readonly Regex PhonePattern = new(@"\A\+?[0-9 ()-]+\z", RegexOptions.CultureInvariant);

    public static void ValidateEmail(string? email, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email, parameterName);
        if (!EmailValidator.IsValid(email))
            throw new ArgumentException("Email address is invalid.", parameterName);
    }

    public static void ValidatePhoneNumber(string? phone, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phone, parameterName);
        if (!PhonePattern.IsMatch(phone))
            throw new ArgumentException("Phone number is invalid.", parameterName);

        if (phone.Count(c => c is >= '0' and <= '9') < 8)
            throw new ArgumentException("Phone number is too short.", parameterName);
    }

    // The URL identifies the record. Zero is the default when no body ID is supplied.
    public static void ValidateUpdateId(long routeId, long modelId)
    {
        if (modelId != 0 && modelId != routeId)
            throw new ArgumentException("The ID must match the model ID.", "id");
    }
}
