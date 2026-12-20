using System.Security.Cryptography;
using System.Text;

namespace FilterHub.Application.Auth;

/// <summary>
/// Refresh tokens are 64 random bytes (Base64Url). Only their SHA-256 hash is stored, so a
/// database leak does not hand out usable tokens. SHA-256 without salt is enough here because the
/// input is already 512 bits of randomness; slow password hashes protect low-entropy secrets.
/// </summary>
public static class RefreshTokenGenerator
{
    public const int TokenBytes = 64;

    public static string NewToken()
    {
        Span<byte> bytes = stackalloc byte[TokenBytes];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
