using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace FtpsServerLibrary;

// =============================================================================
// TEMPORARY UNTIL 2027-06. DELETE THIS WHOLE FILE AFTER THE MIGRATION PERIOD.
//
// After 2027-06 also remove:
// 1. The TEMPORARY catch/fallback in FtpsCertificatePasswordProtector.UnprotectLinux
//    and make UnprotectLinux call UnprotectGcm only.
// 2. FtpsCertificatePasswordProtector.NeedsLinuxSecretRewrite and the password-file
//    rewrite in FtpsCertificateLoader.
// 3. The File.Exists(KeyFilePath) guard in FtpsCertificatePasswordProtector.UnprotectLinux.
//
// This file exists only so existing Linux installs can decrypt the machine-id
// certificate password once, rewrite it with the per-user key file, and keep working.
// =============================================================================
static partial class FtpsCertificatePasswordProtector
{
    /// <summary>
    /// TEMPORARY until 2027-06. Delete with this file.
    /// </summary>
    private static class MachineIdMigration
    {
        private static readonly Lazy<byte[]> LinuxKey = new(DeriveLinuxKey);

        internal static byte[] UnprotectLegacyCbc(byte[] protectedBytes)
        {
            using var aes = Aes.Create();
            aes.Key = LinuxKey.Value;

            var ivLength = aes.BlockSize / 8;
            if (protectedBytes.Length <= ivLength)
                throw new CryptographicException("Protected secret is too short.");

            var iv = new byte[ivLength];
            Buffer.BlockCopy(protectedBytes, 0, iv, 0, iv.Length);
            aes.IV = iv;

            var ciphertext = new byte[protectedBytes.Length - iv.Length];
            Buffer.BlockCopy(protectedBytes, iv.Length, ciphertext, 0, ciphertext.Length);

            using var decryptor = aes.CreateDecryptor();
            return decryptor.TransformFinalBlock(ciphertext, 0, ciphertext.Length);
        }

        private static byte[] DeriveLinuxKey()
        {
            var machineId = GetMachineId();
            var salt = Encoding.UTF8.GetBytes("SiarheiKuchuk.FtpsServerLibrary.v1");
            return Rfc2898DeriveBytes.Pbkdf2(machineId, salt, 100_000, HashAlgorithmName.SHA256, 32);
        }

        private static byte[] GetMachineId()
        {
            const string machineIdPath = "/etc/machine-id";
            if (File.Exists(machineIdPath))
            {
                var content = File.ReadAllText(machineIdPath).Trim();
                if (content.Length > 0)
                    return Encoding.UTF8.GetBytes(content);
            }

            const string dbusIdPath = "/var/lib/dbus/machine-id";
            if (File.Exists(dbusIdPath))
            {
                var content = File.ReadAllText(dbusIdPath).Trim();
                if (content.Length > 0)
                    return Encoding.UTF8.GetBytes(content);
            }

            throw new InvalidOperationException(
                "Cannot find machine-id. Ensure /etc/machine-id or /var/lib/dbus/machine-id exists.");
        }
    }
}
