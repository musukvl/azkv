using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using AzureKvManager.Tui.Services;
using AzureKvManager.Tui.Views.Controls;

namespace AzureKvManager.Tui.Views.Dialogs;

/// <param name="Name">The new secret name, or <see langword="null"/> when adding a version to an existing secret.</param>
public sealed record SecretFormResult(string? Name, string Value, string? ContentType, DateTime? ExpiresAt);

/// <summary>Collects the fields for a new secret, or for a new version of an existing secret.</summary>
public sealed class SecretFormDialog : Dialog<SecretFormResult>
{
    private readonly TextField? _nameField;
    private readonly MultilineTextView _valueField;
    private readonly TextField _contentTypeField;
    private readonly TextField _expirationDateField;

    private SecretFormDialog(string title, bool includeName)
    {
        Title = title;
        Width = Dim.Percent(60);
        Height = Dim.Auto(minimumContentDim: includeName ? 16 : 14);

        View? previous = null;

        if (includeName)
        {
            var nameLabel = new Label { Text = "Secret _Name:", X = 1, Y = 1 };
            _nameField = new TextField { X = 1, Y = Pos.Bottom(nameLabel), Width = Dim.Fill(1) };
            Add(nameLabel, _nameField);
            previous = _nameField;
        }

        var valueLabel = new Label { Text = "Secret _Value:", X = 1, Y = BelowPrevious(previous) };
        _valueField = new MultilineTextView { X = 1, Y = Pos.Bottom(valueLabel), Width = Dim.Fill(1), Height = 3 };

        var contentTypeLabel = new Label { Text = "_Content Type (optional):", X = 1, Y = Pos.Bottom(_valueField) + 1 };
        _contentTypeField = new TextField { X = 1, Y = Pos.Bottom(contentTypeLabel), Width = Dim.Fill(1) };

        var expirationDateLabel = new Label
        {
            Text = "_Expiration Date (yyyy-MM-dd, optional):",
            X = 1,
            Y = Pos.Bottom(_contentTypeField) + 1
        };
        _expirationDateField = new TextField { X = 1, Y = Pos.Bottom(expirationDateLabel), Width = Dim.Fill(1) };

        Add(valueLabel, _valueField, contentTypeLabel, _contentTypeField, expirationDateLabel, _expirationDateField);

        // AddButton manages layout; last added becomes default
        AddButton(new Button { Text = "Cancel" });
        AddButton(new Button { Text = "OK" });
    }

    public static SecretFormDialog ForNewSecret() => new("Add New Secret", includeName: true);

    public static SecretFormDialog ForNewVersion(string secretName) =>
        new($"Add New Version to '{secretName}'", includeName: false);

    protected override bool OnAccepting(CommandEventArgs args)
    {
        View? source = null;
        args.Context?.Source?.TryGetTarget(out source);

        // Cancel closes with a null Result. Everything else (OK, or Enter inside a field,
        // which bubbles Command.Accept up to the dialog) submits the form.
        if (source is IAcceptTarget { IsDefault: false })
        {
            return base.OnAccepting(args);
        }

        var name = _nameField?.Text.Trim();
        var value = _valueField.Text.Trim();
        var contentType = _contentTypeField.Text.Trim();

        var isValid = _nameField is null
            ? SecretFormValidator.TryValidateNewVersion(value, _expirationDateField.Text, out var expiresAt, out var errorMessage)
            : SecretFormValidator.TryValidateNewSecret(name, value, _expirationDateField.Text, out expiresAt, out errorMessage);

        if (!isValid)
        {
            args.Handled = true;
            MessageBox.ErrorQuery(App!, "Error", errorMessage ?? "Invalid input", "OK");

            return true;
        }

        Result = new SecretFormResult(
            name,
            value,
            string.IsNullOrEmpty(contentType) ? null : contentType,
            expiresAt);

        return base.OnAccepting(args);
    }

    private static Pos BelowPrevious(View? previous) => previous is null ? 1 : Pos.Bottom(previous) + 1;
}
