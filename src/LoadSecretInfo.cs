using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Company.Function;

public class LoadSecretInfo
{
    private readonly ILogger<LoadSecretInfo> _logger;

    public LoadSecretInfo(ILogger<LoadSecretInfo> logger)
    {
        _logger = logger;
    }

    [Function("LoadSecretInfo")]
    public IActionResult Run([HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequest req)
    {
        _logger.LogInformation("C# HTTP trigger function processed a request.");

        try
        {
            // Load the environment variable
            string? secretValue = Environment.GetEnvironmentVariable("mysecretappsetting");

            if (string.IsNullOrEmpty(secretValue))
            {
                _logger.LogWarning("Environment variable 'mysecretappsetting' not found or is empty");
                return new NotFoundObjectResult(new
                {
                    error = "Secret not found",
                    message = "The environment variable 'mysecretappsetting' was not found or is empty"
                });
            }

            _logger.LogInformation("Successfully retrieved environment variable 'mysecretappsetting'");

            return new OkObjectResult(new
            {
                success = true,
                secretName = "mysecretappsetting",
                secretValue = secretValue,
                message = "Secret retrieved successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while retrieving environment variable");
            return new ObjectResult(new
            {
                error = "Internal server error",
                message = "An error occurred while retrieving the secret"
            })
            {
                StatusCode = 500
            };
        }
    }
}