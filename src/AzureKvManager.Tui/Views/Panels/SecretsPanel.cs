using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using AzureKvManager.Tui.Models;
using AzureKvManager.Tui.ViewModels;
using AzureKvManager.Tui.Views.Dialogs;
using SecretModel = AzureKvManager.Tui.Models.Secret;

namespace AzureKvManager.Tui.Views.Panels;

public sealed class SecretsPanel : FrameView
{
    private readonly IApplication _app;
    private readonly SecretsViewModel _viewModel;
    private readonly TextField _filterField;
    private readonly TableView _tableView;

    public event Action<SecretModel>? SecretSelected;
    public event Action<string>? StatusChanged;

    public SecretsPanel(IApplication app, SecretsViewModel viewModel)
    {
        _app = app;
        _viewModel = viewModel;

        Title = "Secrets";
        TabStop = TabBehavior.TabGroup;

        var filterLabel = new Label
        {
            Text = "_Filter:",
            X = 0,
            Y = 0,
            Width = 7
        };

        _filterField = new TextField
        {
            X = Pos.Right(filterLabel),
            Y = 0,
            Width = Dim.Fill(),
            Height = 1,
            TabStop = TabBehavior.TabStop
        };
        _filterField.TextChanged += (s, e) => _viewModel.ApplyFilter(_filterField.Text?.ToString());

        _tableView = new TableView
        {
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(1),
            TabStop = TabBehavior.TabStop
        };

        _tableView.FullRowSelect = true;
        _tableView.MultiSelect = false;
        _tableView.Style.ShowVerticalCellLines = false;
        _tableView.Style.ShowVerticalHeaderLines = false;
        _tableView.Style.ShowHeaders = false;
        _tableView.Style.ExpandLastColumn = true;
        _tableView.Style.ShowHorizontalHeaderOverline = false;
        _tableView.Style.ShowHorizontalHeaderUnderline = false;

        SetTableSource([]);
        _tableView.ValueChanged += OnSecretSelectionChanged;

        var addSecretButton = new Button
        {
            Text = "New _Secret",
            X = 0,
            Y = Pos.Bottom(_tableView)
        };
        addSecretButton.Accepted += (s, e) => ShowAddSecretDialog();

        var reloadButton = new Button
        {
            Text = "_Reload",
            X = Pos.Right(addSecretButton) + 1,
            Y = Pos.Bottom(_tableView)
        };
        reloadButton.Accepted += (s, e) => ReloadSecrets();

        _viewModel.StateChanged += () => _app.Invoke(RenderFromViewModel);

        Add(filterLabel, _filterField, _tableView, addSecretButton, reloadButton);
    }

    public string? CurrentVaultName { get; private set; }

    public void Clear()
    {
        CurrentVaultName = null;
        _filterField.Text = string.Empty;
        // ClearForVaultSwitch on VM raises StateChanged → RenderFromViewModel
    }

    public Task LoadForVaultAsync(string vaultName)
    {
        CurrentVaultName = vaultName;
        return LoadSecretsAsync(vaultName, $"Loading secrets for kv {vaultName}...");
    }

    private async Task LoadSecretsAsync(string vaultName, string progressMessage)
    {
        StatusChanged?.Invoke(progressMessage);

        var result = await _viewModel.LoadForVaultAsync(vaultName);

        if (CurrentVaultName != vaultName || result.IsStale)
        {
            StatusChanged?.Invoke("Secrets load canceled.");
            return;
        }

        if (!result.Success)
        {
            StatusChanged?.Invoke($"Error loading secrets for kv {vaultName}: {result.ErrorMessage ?? "Unknown error"}");
            return;
        }

        // LoadForVaultAsync calls ApplyFilter internally, which raises StateChanged → RenderFromViewModel.
        StatusChanged?.Invoke($"Secrets loaded for kv {vaultName}. ({_viewModel.AllSecrets.Count} secret(s))");
    }

    private void RenderFromViewModel()
    {
        SetTableSource(_viewModel.FilteredSecrets);

        // Sync filter field if VM was cleared (e.g., vault switch)
        var vmFilterText = _viewModel.FilterText;
        var fieldText = _filterField.Text?.ToString()?.Trim() ?? string.Empty;
        if (vmFilterText != fieldText)
        {
            _filterField.Text = vmFilterText;
        }
    }

    private void SetTableSource(IEnumerable<SecretModel> secrets)
    {
        var snapshot = secrets.ToArray();

        _tableView.Table = new EnumerableTableSource<SecretModel>(
            snapshot,
            new Dictionary<string, Func<SecretModel, object>>
            {
                ["Secret Name"] = secret => string.IsNullOrWhiteSpace(secret.Name) ? "(unnamed secret)" : secret.Name,
                ["Expiration"] = secret => DisplayFormat.Date(secret.Expires),
                ["Content Type"] = secret => string.IsNullOrWhiteSpace(secret.ContentType) ? " " : secret.ContentType
            }
        );

        _tableView.Update();
    }

    private void OnSecretSelectionChanged(object? sender, ValueChangedEventArgs<TableSelection?> args)
    {
        if (_viewModel.TryGetAt(args.NewValue?.SelectedCell.Y ?? -1, out var secret))
        {
            SecretSelected?.Invoke(secret);
        }
    }

    private void ShowAddSecretDialog()
    {
        if (CurrentVaultName is null)
        {
            MessageBox.ErrorQuery(_app, "Error", "Please select a Key Vault first", "OK");
            return;
        }

        using var dialog = SecretFormDialog.ForNewSecret();
        _app.Run(dialog);

        if (dialog.Result is { Name: { } name } form)
        {
            _ = CreateSecretAsync(CurrentVaultName, name, form);
        }
    }

    private async Task CreateSecretAsync(string vaultName, string name, SecretFormResult form)
    {
        StatusChanged?.Invoke($"Creating secret '{name}' in kv {vaultName}...");

        var result = await _viewModel.CreateSecretAsync(vaultName, name, form.Value, form.ContentType, form.ExpiresAt);

        if (!result.Success)
        {
            StatusChanged?.Invoke($"Error creating secret '{name}': {result.ErrorMessage ?? $"Failed to create secret '{name}'"}");
            return;
        }

        StatusChanged?.Invoke($"Secret '{name}' created in kv {vaultName}.");
        MessageBox.Query(_app, "Success", $"Secret '{name}' has been created successfully!", "OK");

        await LoadSecretsAsync(vaultName, $"Reloading secrets for kv {vaultName}...");
    }

    private void ReloadSecrets()
    {
        if (CurrentVaultName is null)
        {
            MessageBox.ErrorQuery(_app, "Error", "Please select a Key Vault first", "OK");
            return;
        }

        _ = LoadSecretsAsync(CurrentVaultName, $"Reloading secrets for kv {CurrentVaultName}...");
    }
}
