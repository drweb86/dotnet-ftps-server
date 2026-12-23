using FtpsServerAppsShared.Security;
using FtpsServerAvalonia.Models;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace FtpsServerAvalonia.Services
{
    public class SettingsManager
    {
        private static readonly string SettingsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FtpsServerApp");
        
        private static readonly string SettingsFile = Path.Combine(SettingsDirectory, "settings.json");
        private static bool blockSave;

        public static AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var json = File.ReadAllText(SettingsFile);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                    var migrate = HasPlaintextSecrets(settings) || NeedsLinuxSecretRewrite(settings);
                    UnprotectSecrets(settings);
                    blockSave = false;
                    if (migrate)
                        SaveSettings(settings);
                    return settings;
                }
            }
            catch (Exception ex)
            {
                blockSave = true;
                Console.WriteLine($"Error loading settings: {ex.Message}");
                return new AppSettings();
            }

            blockSave = false;
            return new AppSettings();
        }

        public static void SaveSettings(AppSettings settings)
        {
            if (blockSave)
                return;

            try
            {
                Directory.CreateDirectory(SettingsDirectory);
                var copy = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings)) ?? new AppSettings();
                ProtectSecrets(copy);
                File.WriteAllText(SettingsFile, JsonSerializer.Serialize(copy));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving settings: {ex.Message}");
            }
        }

        private static bool HasPlaintextSecrets(AppSettings settings)
        {
            if (SecretProtector.IsPlaintextSecret(settings.CertificatePassword))
                return true;

            return settings.Users?.Any(user => SecretProtector.IsPlaintextSecret(user.Password)) == true;
        }

        // TEMPORARY UNTIL 2027-06. DELETE THIS METHOD AFTER 2027-06.
        private static bool NeedsLinuxSecretRewrite(AppSettings settings)
        {
            if (SecretProtector.NeedsLinuxSecretRewrite(settings.CertificatePassword))
                return true;

            return settings.Users?.Any(user => SecretProtector.NeedsLinuxSecretRewrite(user.Password)) == true;
        }

        private static void UnprotectSecrets(AppSettings settings)
        {
            settings.CertificatePassword = SecretProtector.Unprotect(settings.CertificatePassword);
            if (settings.Users == null)
                return;

            foreach (var user in settings.Users)
                user.Password = SecretProtector.Unprotect(user.Password);
        }

        private static void ProtectSecrets(AppSettings settings)
        {
            settings.CertificatePassword = SecretProtector.Protect(settings.CertificatePassword);
            if (settings.Users == null)
                return;

            foreach (var user in settings.Users)
                user.Password = SecretProtector.Protect(user.Password);
        }
    }
}
