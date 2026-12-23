using FtpsServerLibrary;
using System.Security.Cryptography;
using System.Text;

namespace FtpsServerAppsShared.Security;

/// <summary>
/// Protects persisted secrets with an OS-backed key.
/// Windows uses DPAPI scoped to the current user. Linux uses AES-GCM with a
/// per-user key file readable only by the owner. Android uses a key registered
/// from the app, kept in Android Keystore.
/// </summary>
public static partial class SecretProtector
{
    public const string Prefix = "enc::";
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    internal const byte FormatV2 = 2;

    public static bool IsSupported =>
        OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsAndroid();

    public static bool IsPlaintextSecret(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        !value.StartsWith(Prefix, StringComparison.Ordinal);

    public static bool NeedsLinuxSecretRewrite(string? value)
    {
        if (!OperatingSystem.IsLinux() || string.IsNullOrWhiteSpace(value) || !value.StartsWith(Prefix, StringComparison.Ordinal))
            return false;

        try
        {
            var protectedBytes = Convert.FromBase64String(value[Prefix.Length..]);
            return protectedBytes.Length == 0 || protectedBytes[0] != FormatV2;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static string Protect(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value ?? "";
        if (value.StartsWith(Prefix, StringComparison.Ordinal))
            return value;

        var protectedBytes = ProtectBytes(Encoding.UTF8.GetBytes(value));
        return Prefix + Convert.ToBase64String(protectedBytes);
    }

    public static string Unprotect(string? value)
    {
        if (string.IsNullOrEmpty(value) || !value.StartsWith(Prefix, StringComparison.Ordinal))
        {
            // Android gained settings encryption in this release. A clear password is still
            // accepted until the keystore key exists, so an older file can be read once.
            // Windows and Linux keep accepting a clear password.
            if (OperatingSystem.IsAndroid() && IsPlaintextSecret(value) && AndroidSecretProtection.KeyExists())
                throw new CryptographicException("Settings secret is not protected.");

            return value ?? "";
        }

        var protectedBytes = Convert.FromBase64String(value[Prefix.Length..]);
        return Encoding.UTF8.GetString(UnprotectBytes(protectedBytes));
    }

    private static byte[] ProtectBytes(byte[] plainBytes)
    {
        if (OperatingSystem.IsAndroid())
            return AndroidSecretProtection.ProtectBytes(plainBytes);

        if (OperatingSystem.IsWindows())
            return CurrentUserDpapi.Protect(plainBytes);

        if (OperatingSystem.IsLinux())
            return ProtectWithUserKey(plainBytes);

        throw new PlatformNotSupportedException("Secret protection is available on Windows, Linux, and Android.");
    }

    private static byte[] UnprotectBytes(byte[] protectedBytes)
    {
        if (OperatingSystem.IsAndroid())
            return AndroidSecretProtection.UnprotectBytes(protectedBytes);

        if (OperatingSystem.IsWindows())
            return CurrentUserDpapi.Unprotect(protectedBytes);

        if (OperatingSystem.IsLinux())
            return UnprotectLinux(protectedBytes);

        throw new PlatformNotSupportedException("Secret protection is available on Windows, Linux, and Android.");
    }

    private static byte[] ProtectWithUserKey(byte[] plainBytes)
    {
        var key = GetOrCreateUserKey();
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[TagSize];
        using var gcm = new AesGcm(key, TagSize);
        gcm.Encrypt(nonce, plainBytes, cipher, tag);

        var result = new byte[1 + NonceSize + TagSize + cipher.Length];
        result[0] = FormatV2;
        Buffer.BlockCopy(nonce, 0, result, 1, NonceSize);
        Buffer.BlockCopy(tag, 0, result, 1 + NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, result, 1 + NonceSize + TagSize, cipher.Length);
        return result;
    }

    private static byte[] UnprotectLinux(byte[] protectedBytes)
    {
        if (protectedBytes.Length > 0 && protectedBytes[0] == FormatV2 && File.Exists(KeyFilePath))
        {
            try
            {
                return UnprotectGcm(protectedBytes);
            }
            catch (CryptographicException)
            {
                // TEMPORARY until 2027-06: a v1 machine-id blob can start with 0x02.
                // After 2027-06 delete SecretProtector.MachineIdMigration.cs and
                // replace this catch with a rethrow.
            }
        }

        // TEMPORARY until 2027-06: delete this call with SecretProtector.MachineIdMigration.cs.
        return MachineIdMigration.UnprotectLegacyCbc(protectedBytes);
    }

    private static byte[] UnprotectGcm(byte[] protectedBytes)
    {
        if (protectedBytes.Length < 1 + NonceSize + TagSize)
            throw new CryptographicException("Protected secret is too short.");

        var nonce = protectedBytes.AsSpan(1, NonceSize);
        var tag = protectedBytes.AsSpan(1 + NonceSize, TagSize);
        var cipher = protectedBytes.AsSpan(1 + NonceSize + TagSize);
        var plain = new byte[cipher.Length];
        using var gcm = new AesGcm(ReadUserKey(), TagSize);
        gcm.Decrypt(nonce, cipher, tag, plain);
        return plain;
    }

    internal static string KeyFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FtpsServerApp",
            "Secrets",
            "linux-user.key");

    private static byte[] ReadUserKey()
    {
        var path = KeyFilePath;
        if (!File.Exists(path))
            throw new InvalidOperationException("Linux secret key file is missing.");

        RestrictOwnerOnly(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var existing = File.ReadAllBytes(path);
        if (existing.Length != KeySize)
            throw new InvalidOperationException("Linux secret key file is invalid.");
        return existing;
    }

    internal static byte[] GetOrCreateUserKey()
    {
        var path = KeyFilePath;
        if (File.Exists(path))
            return ReadUserKey();

        var folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        RestrictOwnerOnly(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var key = RandomNumberGenerator.GetBytes(KeySize);
        try
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            stream.Write(key, 0, key.Length);
        }
        catch (IOException) when (File.Exists(path))
        {
            return ReadUserKey();
        }

        RestrictOwnerOnly(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return key;
    }

    private static void RestrictOwnerOnly(string path, UnixFileMode mode)
    {
        if (OperatingSystem.IsLinux())
            File.SetUnixFileMode(path, mode);
    }
}
