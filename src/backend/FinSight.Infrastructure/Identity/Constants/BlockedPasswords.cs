
namespace FinSight.Infrastructure.Identity.Constants;

internal static class BlockedPasswords
{
    private static readonly HashSet<string> Passwords =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "password",
            "password123",
            "password12345678",
            "123456789012345",
            "1234567890123456",
            "12345678901234567890",
            "qwertyuiopasdfgh",
            "qwertyuiopasdfghjkl",
            "abcdefghijklmnop",
            "administrator123",
            "administrator12345",
            "adminadminadmin",
            "letmeinletmeinletmein",
            "iloveyouiloveyou",
            "passwordpassword",
            "passwordpassword123",
            "changemechangeme",
            "welcome123456789",
            "correcthorsebatterystaple",
            "finsight12345678",
            "finsightpassword",
            "finsightfinsight",
            "contrasena123456",
            "contraseña123456",
            "miclave123456789",
            "abcdefghijklmnopqrst",
            "111111111111111",
            "000000000000000"
        };

    public static bool Contains(string password)
    {
        return Passwords.Contains(password);
    }
}
