using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;

namespace FtpsServerLibrary;

class FtpsCertificateLoader(IFtpsServerLog log, IFtpsServerFileSystemProvider fileSystem)
{
    private readonly IFtpsServerLog _log = log;
    private readonly IFtpsServerFileSystemProvider _fileSystem = fileSystem;

    public async Task<X509Certificate2> LoadAsync(FtpsServerSettings settings)
    {
        if (settings.X509Certificate is not null)
        {
            _log.Info($"Loading certificate from X509Certificate.");
            return settings.X509Certificate;
        }

        if (settings.CertificateBytes is not null)
        {
            _log.Info($"Loading certificate from CertificateBytes.");
            return X509CertificateLoader.LoadCertificate(settings.CertificateBytes);
        }

        if (settings.CertificatePkcs12Bytes is not null)
        {
            _log.Info($"Loading certificate from CertificatePkcs12Bytes.");
            return X509CertificateLoader.LoadPkcs12(settings.CertificatePkcs12Bytes, settings.CertificatePassword);
        }

        if (!string.IsNullOrEmpty(settings.CertificatePath))
        {
            _log.Info($"Loading certificate from {settings.CertificatePath}");

            var fileName = await _fileSystem.GetFileName(settings.CertificatePath);
            var extension = System.IO.Path.GetExtension(fileName);
            if (extension is null)
            {
                var exception = new System.IO.InvalidDataException($"Certificate path extension {extension} is not recognizable! CertificatePath extension must end with .pem, .der, .pfx.");
                _log.Fatal(exception, exception.Message);
                throw exception;
            }

            switch (extension.ToLower())
            {
                case ".pem":
                case ".der":
                    return X509CertificateLoader.LoadCertificateFromFile(settings.CertificatePath);

                case ".pfx":
                    return X509CertificateLoader.LoadPkcs12FromFile(settings.CertificatePath, settings.CertificatePassword);

                default:
                    var exception = new System.IO.InvalidDataException($"Certificate path extension {extension} is not recognizable! CertificatePath extension must end with .pem, .der, .pfx.");
                    _log.Fatal(exception, exception.Message);
                    throw exception;
            }
        }

        if (settings.CertificateStoreLocation is not null &&
            settings.CertificateStoreName is not null &&
            settings.CertificateStoreSubject is not null)
        {
            _log.Info($"Loading certificate from Certificate Store StoreName={settings.CertificateStoreName} Location={settings.CertificateStoreLocation} Subject={settings.CertificateStoreSubject}");

            using var store = new X509Store(settings.CertificateStoreName.Value, settings.CertificateStoreLocation.Value);
            store.Open(OpenFlags.ReadOnly);
            var certs = store.Certificates.Find(
                X509FindType.FindBySubjectName,
                settings.CertificateStoreSubject,
                false);

            if (certs.Count == 1)
            {
                _log.Info($"Certificate was found.");
                return certs[0];
            }
            if (certs.Count > 1)
            {
                var exception = new System.IO.InvalidDataException($"More than 1 certificate found!");
                _log.Fatal(exception, exception.Message);
                throw exception;
            }
            else
            {
                var exception = new System.IO.InvalidDataException($"No certificates found!");
                _log.Fatal(exception, exception.Message);
                throw exception;
            }
        }

        _log.Info($"Getting or creating self-signed certificate.");
        return GetOrCreateCertificate(settings);
    }

    private static X509Certificate2 CreateSelfSignedServerCertificate(string password)
    {
        SubjectAlternativeNameBuilder sanBuilder = new();
        sanBuilder.AddIpAddress(IPAddress.Loopback);
        sanBuilder.AddIpAddress(IPAddress.IPv6Loopback);
        sanBuilder.AddDnsName("localhost");
        sanBuilder.AddDnsName(Environment.MachineName);
        foreach (var address in AdvertisedAddresses())
            sanBuilder.AddIpAddress(address);

        X500DistinguishedName distinguishedName = new($"CN=FtpsServerLibrary-SelfSigned-Certificates");

        using RSA rsa = RSA.Create(2048);
        var request = new CertificateRequest(distinguishedName, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.DataEncipherment | X509KeyUsageFlags.KeyEncipherment | X509KeyUsageFlags.DigitalSignature, false));


        request.CertificateExtensions.Add(
           new X509EnhancedKeyUsageExtension(
               [new Oid("1.3.6.1.5.5.7.3.1")], false));

        request.CertificateExtensions.Add(sanBuilder.Build());

        var certificate = request.CreateSelfSigned(new DateTimeOffset(DateTime.UtcNow.AddDays(-1)), new DateTimeOffset(DateTime.UtcNow.AddDays(3650)));
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx, password), password, KeyStorageFlags);
    }

    private X509Certificate2 GetOrCreateCertificate(FtpsServerSettings ftpsServerSettings)
    {
        var directory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FtpsServerLibrary",
            OperatingSystem.IsAndroid() ? "Certificates-Android-V1" : "Certificates");
        System.IO.Directory.CreateDirectory(directory);

        var certificateFile = System.IO.Path.Combine(directory, "Self-Signed.pfx")!;
        var passwordFile = System.IO.Path.Combine(directory, "Self-Signed.password");
        var callerPassword = ftpsServerSettings.CertificatePassword;
        var protectPassword = (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsAndroid()) &&
            string.IsNullOrEmpty(callerPassword);
        const string legacyPassword = "test";

        string? storedPassword = null;
        if (protectPassword && System.IO.File.Exists(passwordFile))
        {
            try
            {
                var stored = System.IO.File.ReadAllText(passwordFile);
                storedPassword = FtpsCertificatePasswordProtector.Unprotect(stored);
                // TEMPORARY UNTIL 2027-06. DELETE THIS REWRITE AFTER 2027-06.
                if (FtpsCertificatePasswordProtector.NeedsLinuxSecretRewrite(stored) && storedPassword is not null)
                    System.IO.File.WriteAllText(passwordFile, FtpsCertificatePasswordProtector.Protect(storedPassword));
            }
            catch (Exception e)
            {
                Trace.TraceError(e.Message);
            }
        }

        var password = protectPassword ? storedPassword : (callerPassword ?? legacyPassword);
        X509Certificate2? certificate = null;
        var migratedFromLegacy = false;

        if (System.IO.File.Exists(certificateFile))
        {
            _log.Info($"Loading self-signed certificate from file {certificateFile}.");
            if (password is not null)
                certificate = TryLoadPkcs12(certificateFile, password);

            if (certificate is null && protectPassword)
            {
                certificate = TryLoadPkcs12(certificateFile, legacyPassword);
                migratedFromLegacy = certificate is not null;
            }

            if (certificate is not null && IsCertificateCurrent(certificate) && !migratedFromLegacy)
                return certificate;

            if (certificate is not null && IsCertificateCurrent(certificate) && migratedFromLegacy)
            {
                password = CreateProtectedPassword(passwordFile);
                var exported = certificate.Export(X509ContentType.Pfx, password);
                System.IO.File.WriteAllBytes(certificateFile, exported);
                _log.Info($"Re-protected self-signed certificate {certificateFile}.");
                return certificate;
            }

            certificate?.Dispose();
            certificate = null;
        }

        if (protectPassword && string.IsNullOrEmpty(password))
            password = CreateProtectedPassword(passwordFile);

        _log.Info($"Creating self-signed certificate for file {certificateFile}.");
        certificate = CreateSelfSignedServerCertificate(password!);
        var pfxBytes = certificate.Export(X509ContentType.Pfx, password);
        System.IO.File.WriteAllBytes(certificateFile, pfxBytes);

        return certificate;
    }

    private static bool IsCertificateCurrent(X509Certificate2 certificate)
    {
        if (certificate.NotAfter <= DateTime.UtcNow.AddDays(7) || certificate.NotBefore > DateTime.UtcNow)
            return false;

        var present = new HashSet<IPAddress>();
        foreach (var extension in certificate.Extensions)
        {
            if (extension is X509SubjectAlternativeNameExtension san)
            {
                foreach (var address in san.EnumerateIPAddresses())
                    present.Add(address);
            }
        }

        foreach (var address in AdvertisedAddresses())
        {
            if (!present.Contains(address))
                return false;
        }

        return true;
    }

    // Global and unique-local addresses go on the certificate. Link-local addresses need a
    // zone id the certificate cannot store, and temporary privacy addresses change often
    // enough that including them would replace the certificate and its fingerprint.
    private static IEnumerable<IPAddress> AdvertisedAddresses()
    {
        var seen = new HashSet<IPAddress>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;

            foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
            {
                if (!IsAdvertised(unicast))
                    continue;
                if (seen.Add(unicast.Address))
                    yield return unicast.Address;
            }
        }
    }

    private static bool IsAdvertised(UnicastIPAddressInformation unicast)
    {
        var address = unicast.Address;
        if (IPAddress.IsLoopback(address) || address.IsIPv4MappedToIPv6)
            return false;
        if (address.AddressFamily == AddressFamily.InterNetwork)
            return true;
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return false;
        if (address.IsIPv6LinkLocal || address.IsIPv6Multicast)
            return false;
        // Windows temporary privacy addresses change often enough to replace the certificate
        // and its fingerprint. Other systems do not assign that origin.
        if (!OperatingSystem.IsWindows())
            return true;
        return unicast.SuffixOrigin != SuffixOrigin.Random;
    }

    // The key lives in Self-Signed.pfx. On Windows the default key set imports it into a
    // per-user container that is deleted again when the certificate is disposed. PersistKeySet
    // left a container behind on every start, and MachineKeySet put one under ProgramData.
    // Exportable is needed to write the PFX after creating or re-protecting it.
    private const X509KeyStorageFlags KeyStorageFlags = X509KeyStorageFlags.Exportable;

    private X509Certificate2? TryLoadPkcs12(string certificateFile, string password)
    {
        try
        {
            return X509CertificateLoader.LoadPkcs12FromFile(certificateFile, password, KeyStorageFlags);
        }
        catch (Exception e)
        {
            Trace.TraceError(e.Message);
            return null;
        }
    }

    private static string CreateProtectedPassword(string passwordFile)
    {
        var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        System.IO.File.WriteAllText(passwordFile, FtpsCertificatePasswordProtector.Protect(password));
        return password;
    }
}
