using System.Security.Cryptography;
using System.Text;

namespace DanceVisualiser.Server;

/// <summary>The administrator's password, stored as a PBKDF2 hash in the setting Admin:PasswordHash
/// (on the VPS: ADMIN__PASSWORDHASH in /opt/vault/.env). Make one with
/// <c>dotnet run --project src/Dansen/DanceVisualiser.Server -- hash-password</c>.</summary>
/// <remarks>Format: <c>pbkdf2-sha256$&lt;iterations&gt;$&lt;salt, base64&gt;$&lt;hash, base64&gt;</c>.</remarks>
public static class AdminPassword
{
    private const string Scheme = "pbkdf2-sha256";
    private const int Iterations = 210_000;

    /// <summary>The documented password of Development (appsettings.Development.json); refused elsewhere.</summary>
    public const string DevelopmentPassword = "oefenen-thuis";

    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"{Scheme}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string? stored)
    {
        string[] parts = (stored ?? "").Split('$');
        if (parts.Length != 4 || parts[0] != Scheme || !int.TryParse(parts[1], out int iterations) || iterations < 10_000)
        {
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]), expected = Convert.FromBase64String(parts[3]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>A short fingerprint of the stored hash, kept in the sign-in cookie: when the password
    /// changes, so does the stamp, and older cookies stop working. Reveals nothing of the password.</summary>
    public static string Stamp(string? stored) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stored ?? "")))[..16];

    public static bool IsConfigured(string? stored) => (stored ?? "").StartsWith(Scheme + "$", StringComparison.Ordinal);

    /// <summary>The hash-password command: asks for a password twice and prints its hash.</summary>
    public static int RunCommand()
    {
        Console.Write("Wachtwoord: ");
        string first = ReadHidden();
        Console.Write("Nog een keer: ");
        string second = ReadHidden();
        if (first != second || first.Length < 12)
        {
            Console.Error.WriteLine(first != second ? "De wachtwoorden verschillen." : "Kies minstens 12 tekens.");
            return 1;
        }

        Console.WriteLine(Hash(first));
        return 0;
    }

    private static string ReadHidden()
    {
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? "";
        }

        StringBuilder b = new();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return b.ToString();
            }

            if (key.Key == ConsoleKey.Backspace && b.Length > 0)
            {
                b.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                b.Append(key.KeyChar);
            }
        }
    }
}
