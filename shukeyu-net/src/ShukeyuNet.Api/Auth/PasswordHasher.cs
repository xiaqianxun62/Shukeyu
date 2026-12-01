using System.Security.Cryptography;
using System.Text;

namespace ShukeyuNet.Api.Auth;

/// <summary>
/// 支持两种格式：
/// - Java 存量：hex(SHA256(salt + ":" + password)) + ":" + salt
/// - .NET 新版：base64(salt) + ":" + base64(PBKDF2)
/// </summary>
public static class PasswordHasher
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string? stored)
    {
        if (string.IsNullOrEmpty(stored)) return false;
        return VerifyNet(password, stored) || VerifyJava(password, stored);
    }

    public static bool IsLegacy(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return false;
        var parts = stored.Split(':', 2);
        return parts.Length == 2 &&
               parts[0].Length == 64 && IsHex(parts[0]) &&
               parts[1].Length == 16 && IsHex(parts[1]);
    }

    private static bool VerifyNet(string password, string stored)
    {
        var parts = stored.Split(':');
        if (parts.Length != 2) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[0]);
            var expected = Convert.FromBase64String(parts[1]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static bool VerifyJava(string password, string stored)
    {
        var parts = stored.Split(':', 2);
        if (parts.Length != 2) return false;
        var salt = parts[1];
        var expected = parts[0];
        if (expected.Length != 64 || salt.Length != 16 || !IsHex(expected) || !IsHex(salt)) return false;

        var actual = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(salt + ":" + password)))
            .ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(actual),
            Encoding.UTF8.GetBytes(expected.ToLowerInvariant()));
    }

    private static bool IsHex(string value)
    {
        foreach (var c in value)
        {
            if (!Uri.IsHexDigit(c)) return false;
        }
        return true;
    }
}
