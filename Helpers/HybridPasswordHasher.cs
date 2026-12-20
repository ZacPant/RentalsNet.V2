using System;
using System.Security;
using Microsoft.AspNet.Identity;

/// <summary>
/// Simplified hasher that only uses ASP.NET Identity v2 PasswordHasher.
/// Remove Microsoft.AspNetCore.* package references to avoid modern package conflicts.
/// Trade-off: v3/Core hashed passwords won't be verified here.
/// </summary>
public sealed class HybridPasswordHasher : IPasswordHasher
{
    private readonly Microsoft.AspNet.Identity.PasswordHasher _v2 = new Microsoft.AspNet.Identity.PasswordHasher();

    public string HashPassword(string password)
    {
        if (password == null) throw new ArgumentNullException(nameof(password));
        return _v2.HashPassword(password);
    }

    public Microsoft.AspNet.Identity.PasswordVerificationResult VerifyHashedPassword(string hashedPassword, string providedPassword)
    {
        if (hashedPassword == null) throw new ArgumentNullException(nameof(hashedPassword));
        if (providedPassword == null) throw new ArgumentNullException(nameof(providedPassword));
        return _v2.VerifyHashedPassword(hashedPassword, providedPassword);
    }

    /// <summary>
    /// Heuristic check for ASP.NET Core Identity v3 hashes:
    /// kept for compatibility with existing callers (e.g. AccountController).
    /// This does NOT attempt to verify v3 hashes (Core hasher removed).
    /// </summary>
    public static bool LooksLikeCoreV3(string hashed)
    {
        if (string.IsNullOrEmpty(hashed))
        {
            return false;
        }

        if (hashed.Length < 24)
        {
            return false; // too short to be a valid v3
        }

        if (hashed[0] != 'A' || hashed[1] != 'Q') // cheap guard (many v3 start with "AQ")
        {
            return false;
        }

        try
        {
            var bytes = Convert.FromBase64String(hashed);
            return bytes.Length > 0 && bytes[0] == 0x01;
        }
        catch (FormatException) { return false; }
        catch (OverflowException) { return false; }
        catch (SecurityException) { return false; }
    }
}