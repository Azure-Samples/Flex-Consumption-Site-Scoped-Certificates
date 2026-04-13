using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography.X509Certificates;

namespace Company.Function;

public class LoadCertInfo
{
    private readonly ILogger<LoadCertInfo> _logger;

    public LoadCertInfo(ILogger<LoadCertInfo> logger)
    {
        _logger = logger;
    }

    [Function("LoadCertInfo")]
    public IActionResult Run([HttpTrigger(AuthorizationLevel.Function, "get")] HttpRequest req)
    {
        _logger.LogInformation("C# HTTP trigger function processed a request.");

        try
        {
            // Check for thumbprint query parameter
            if (!req.Query.TryGetValue("thumbprint", out var thumbprintValues) || 
                string.IsNullOrWhiteSpace(thumbprintValues.FirstOrDefault()))
            {
                _logger.LogWarning("Missing or empty thumbprint query parameter");
                return new BadRequestObjectResult(new
                {
                    error = "Missing required query parameter 'thumbprint'",
                    message = "Please provide a certificate thumbprint via the 'thumbprint' query parameter"
                });
            }

            string thumbprint = thumbprintValues.First()!.Trim();
            _logger.LogInformation("Searching for certificate with thumbprint: {Thumbprint}", thumbprint);

            // Search for certificate in different stores
            X509Certificate2? certificate = FindCertificateByThumbprint(thumbprint);

            if (certificate == null)
            {
                _logger.LogWarning("Certificate with thumbprint {Thumbprint} not found", thumbprint);
                return new NotFoundObjectResult(new
                {
                    error = "Certificate not found",
                    thumbprint = thumbprint,
                    message = "No certificate found with the specified thumbprint in any accessible certificate store"
                });
            }

            _logger.LogInformation("Certificate found: {Subject}", certificate.Subject);

            // Create response with certificate information
            var certInfo = new
            {
                thumbprint = certificate.Thumbprint,
                subject = certificate.Subject,
                issuer = certificate.Issuer,
                serialNumber = certificate.SerialNumber,
                notBefore = certificate.NotBefore,
                notAfter = certificate.NotAfter,
                isValid = certificate.NotBefore <= DateTime.Now && certificate.NotAfter >= DateTime.Now,
                hasPrivateKey = certificate.HasPrivateKey,
                keyAlgorithm = certificate.PublicKey.Oid.FriendlyName,
                keySize = GetKeySize(certificate),
                signatureAlgorithm = certificate.SignatureAlgorithm.FriendlyName,
                version = certificate.Version,
                subjectAlternativeNames = GetSubjectAlternativeNames(certificate)
            };

            return new OkObjectResult(new
            {
                success = true,
                certificate = certInfo,
                message = "Certificate information retrieved successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while processing certificate request");
            return new ObjectResult(new
            {
                error = "Internal server error",
                message = "An error occurred while processing the certificate request"
            })
            {
                StatusCode = 500
            };
        }
    }

    private X509Certificate2? FindCertificateByThumbprint(string thumbprint)
    {
        // Remove any spaces or special characters from thumbprint
        thumbprint = thumbprint.Replace(" ", "").Replace(":", "").ToUpperInvariant();

        try
        {
            // Try loading certificate from file (Linux Flex Consumption hosting)
            string certFilePath = $"/var/ssl/private/{thumbprint}.p12";
            
            if (File.Exists(certFilePath))
            {
                _logger.LogInformation("Loading certificate from file: {FilePath}", certFilePath);
                var certificate = new X509Certificate2(certFilePath);
                
                if (certificate != null)
                {
                    _logger.LogInformation("Certificate loaded successfully from file");
                    return certificate;
                }
            }
            else
            {
                _logger.LogWarning("Certificate file not found: {FilePath}", certFilePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load certificate from file for thumbprint: {Thumbprint}", thumbprint);
        }

        // Fallback: Try loading from certificate stores (for local development)
        try
        {
            using var certStore = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            certStore.Open(OpenFlags.ReadOnly);
            
            var certificates = certStore.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, false);
            
            if (certificates.Count > 0)
            {
                _logger.LogInformation("Certificate found in CurrentUser/My store (fallback)");
                return certificates[0];
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to access certificate store CurrentUser/My");
        }

        return null;
    }

    private int? GetKeySize(X509Certificate2 certificate)
    {
        try
        {
            // Try RSA first (most common)
            var rsa = certificate.GetRSAPublicKey();
            if (rsa != null)
                return rsa.KeySize;

            // Try ECDSA
            var ecdsa = certificate.GetECDsaPublicKey();
            if (ecdsa != null)
                return ecdsa.KeySize;

            // Try DSA (less common)
            var dsa = certificate.GetDSAPublicKey();
            if (dsa != null)
                return dsa.KeySize;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to determine key size for certificate");
        }

        return null;
    }

    private List<string> GetSubjectAlternativeNames(X509Certificate2 certificate)
    {
        var sanList = new List<string>();
        
        try
        {
            foreach (var extension in certificate.Extensions)
            {
                if (extension.Oid?.Value == "2.5.29.17") // Subject Alternative Name OID
                {
                    var sanExtension = extension as X509SubjectAlternativeNameExtension;
                    if (sanExtension != null)
                    {
                        sanList.AddRange(sanExtension.EnumerateDnsNames());
                        sanList.AddRange(sanExtension.EnumerateIPAddresses().Select(ip => ip.ToString()));
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse Subject Alternative Names");
        }

        return sanList;
    }
}