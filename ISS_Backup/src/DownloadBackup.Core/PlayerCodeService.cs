using System.Security.Cryptography;

namespace DownloadBackup.Core;

public sealed class PlayerCodeService
{
    private const int Iterations = 120_000;
    private const int HashSize = 32;

    public bool EnsureInitialized(AppSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.PlayerCodeSalt) &&
            !string.IsNullOrWhiteSpace(settings.PlayerCodeHash))
            return false;

        SetCode(settings, "1245");
        return true;
    }

    public bool Verify(AppSettings settings, string suppliedCode)
    {
        if (string.IsNullOrWhiteSpace(settings.PlayerCodeSalt) ||
            string.IsNullOrWhiteSpace(settings.PlayerCodeHash))
            return false;

        try
        {
            var salt = Convert.FromBase64String(settings.PlayerCodeSalt);
            var expected = Convert.FromBase64String(settings.PlayerCodeHash);
            var actual = Derive(suppliedCode, salt);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public void SetCode(AppSettings settings, string newCode)
    {
        if (string.IsNullOrWhiteSpace(newCode))
            throw new ArgumentException("Player code cannot be empty.", nameof(newCode));

        var salt = RandomNumberGenerator.GetBytes(16);
        settings.PlayerCodeSalt = Convert.ToBase64String(salt);
        settings.PlayerCodeHash = Convert.ToBase64String(Derive(newCode, salt));
    }

    private static byte[] Derive(string code, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(
            code, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
}
