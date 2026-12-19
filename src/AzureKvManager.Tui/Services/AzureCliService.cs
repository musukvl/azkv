using System.Globalization;
using System.Text.Json;
using AzureKvManager.Tui.Models;

namespace AzureKvManager.Tui.Services;

public sealed class AzureCliService : IAzureKeyVaultDataService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<List<KeyVault>> GetAllKeyVaultsAsync()
    {
        var vaults = await RunAndParseAsync<List<AzKeyVaultDto>>("key vault list", "keyvault", "list");

        return vaults?.Select(kv => new KeyVault
        {
            Name = kv.Name ?? string.Empty,
            ResourceGroup = kv.ResourceGroup ?? string.Empty,
            Id = kv.Id ?? string.Empty,
            Subscription = ExtractSubscriptionFromId(kv.Id)
        }).ToList() ?? [];
    }

    public async Task<List<Secret>> GetSecretsAsync(string keyVaultName)
    {
        var secrets = await RunAndParseAsync<List<AzSecretDto>>(
            "secret list", "keyvault", "secret", "list", "--vault-name", keyVaultName);

        return secrets?.Select(s => new Secret
        {
            Name = s.Name ?? string.Empty,
            ContentType = s.ContentType,
            Enabled = s.Attributes?.Enabled ?? false,
            Expires = s.Attributes?.Expires,
            Created = s.Attributes?.Created,
            Updated = s.Attributes?.Updated,
            Id = s.Id ?? string.Empty
        }).ToList() ?? [];
    }

    public async Task<List<SecretVersion>> GetSecretVersionsAsync(string keyVaultName, string secretName)
    {
        var versions = await RunAndParseAsync<List<AzSecretDto>>(
            "secret versions", "keyvault", "secret", "list-versions", "--vault-name", keyVaultName, "--name", secretName);

        return versions?.Select(v => new SecretVersion
        {
            Version = v.Id?.Split('/').Last() ?? string.Empty,
            Enabled = v.Attributes?.Enabled ?? false,
            Created = v.Attributes?.Created,
            Updated = v.Attributes?.Updated,
            Expires = v.Attributes?.Expires,
            ContentType = v.ContentType
        }).ToList() ?? [];
    }

    public async Task<SecretVersion?> GetSecretVersionDetailsAsync(string keyVaultName, string secretName, string version)
    {
        var secret = await RunAndParseAsync<AzSecretDto>(
            "secret version details",
            "keyvault", "secret", "show", "--vault-name", keyVaultName, "--name", secretName, "--version", version);

        return secret is null
            ? null
            : new SecretVersion
            {
                Version = version,
                Value = secret.Value,
                ContentType = secret.ContentType,
                Enabled = secret.Attributes?.Enabled ?? false,
                Created = secret.Attributes?.Created,
                Updated = secret.Attributes?.Updated,
                Expires = secret.Attributes?.Expires
            };
    }

    public async Task<bool> SetSecretAsync(string keyVaultName, string secretName, string value, string? contentType = null, DateTime? expires = null)
    {
        List<string> args = ["keyvault", "secret", "set", "--vault-name", keyVaultName, "--name", secretName, "--value", value];

        if (!string.IsNullOrWhiteSpace(contentType))
        {
            args.AddRange(["--content-type", contentType]);
        }

        if (expires.HasValue)
        {
            args.AddRange(["--expires", FormatAzUtcDateTime(expires.Value)]);
        }

        var result = await AzCliRunner.RunAsync([.. args]);

        return !string.IsNullOrWhiteSpace(result);
    }

    private static async Task<T?> RunAndParseAsync<T>(string description, params string[] arguments)
    {
        var json = await AzCliRunner.RunAsync(arguments);

        if (string.IsNullOrWhiteSpace(json))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new AzureCliException($"Failed to parse {description}: {ex.Message}", ex);
        }
    }

    private static string FormatAzUtcDateTime(DateTime dateTime)
    {
        var utc = dateTime.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
            : dateTime.ToUniversalTime();

        return utc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
    }

    private static string ExtractSubscriptionFromId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return string.Empty;
        }

        var parts = id.Split('/');
        var subIndex = Array.IndexOf(parts, "subscriptions");

        return subIndex >= 0 && subIndex + 1 < parts.Length
            ? parts[subIndex + 1]
            : string.Empty;
    }

    // DTOs for Azure CLI JSON responses
    private sealed record AzKeyVaultDto(string? Name, string? ResourceGroup, string? Id);

    private sealed record AzSecretDto(string? Name, string? Id, string? Value, string? ContentType, AzAttributesDto? Attributes);

    private sealed record AzAttributesDto(bool Enabled, DateTime? Created, DateTime? Updated, DateTime? Expires);
}
