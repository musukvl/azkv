using System.Diagnostics.CodeAnalysis;
using AzureKvManager.Tui.Models;
using AzureKvManager.Tui.Services;

namespace AzureKvManager.Tui.ViewModels;

public sealed class SecretsViewModel
{
    private readonly IAzureKeyVaultDataService _dataService;
    private List<Secret> _allSecrets = [];
    private List<Secret> _filteredSecrets = [];
    private long _loadGeneration;

    public SecretsViewModel(IAzureKeyVaultDataService dataService)
    {
        _dataService = dataService;
    }

    public event Action? StateChanged;

    public IReadOnlyList<Secret> AllSecrets => _allSecrets;

    public IReadOnlyList<Secret> FilteredSecrets => _filteredSecrets;

    public string FilterText { get; private set; } = string.Empty;

    public void ClearForVaultSwitch()
    {
        FilterText = string.Empty;
        _allSecrets = [];
        _filteredSecrets = [];
        Interlocked.Increment(ref _loadGeneration);
        StateChanged?.Invoke();
    }

    public async Task<OperationResult> LoadForVaultAsync(string vaultName)
    {
        var requestGeneration = Interlocked.Increment(ref _loadGeneration);

        try
        {
            var loadedSecrets = await _dataService.GetSecretsAsync(vaultName);

            if (requestGeneration != Volatile.Read(ref _loadGeneration))
            {
                return OperationResult.Stale();
            }

            _allSecrets = loadedSecrets;
            ApplyFilter(FilterText);

            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            return OperationResult.Fail(ex.Message);
        }
    }

    public void ApplyFilter(string? filterText)
    {
        FilterText = filterText?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(FilterText))
        {
            _filteredSecrets = [.. _allSecrets];
        }
        else
        {
            _filteredSecrets = _allSecrets
                .Where(secret =>
                    secret.Name.Contains(FilterText, StringComparison.OrdinalIgnoreCase) ||
                    (secret.ContentType ?? string.Empty).Contains(FilterText, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        StateChanged?.Invoke();
    }

    public bool TryGetAt(int index, [NotNullWhen(true)] out Secret? secret)
    {
        secret = index >= 0 && index < _filteredSecrets.Count ? _filteredSecrets[index] : null;
        return secret is not null;
    }

    public async Task<OperationResult> CreateSecretAsync(string vaultName, string name, string value, string? contentType, DateTime? expiresAt)
    {
        try
        {
            var success = await _dataService.SetSecretAsync(vaultName, name, value, contentType, expiresAt);
            return success
                ? OperationResult.Ok()
                : OperationResult.Fail($"Failed to create secret '{name}'");
        }
        catch (Exception ex)
        {
            return OperationResult.Fail(ex.Message);
        }
    }
}
