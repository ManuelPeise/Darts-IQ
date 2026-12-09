using System.Security.Cryptography;
using System.Text;

namespace Logic.Shared.Security
{
    /// <summary>Zufällige, URL-sichere Tokens und deren SHA256-Hash für die Speicherung.</summary>
    public static class SecureToken
    {
        public static string Create(int byteLength = 32)
            => Convert.ToBase64String(RandomNumberGenerator.GetBytes(byteLength))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        public static string Hash(string token)
            => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
