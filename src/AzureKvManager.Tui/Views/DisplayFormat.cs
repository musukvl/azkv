using System.Globalization;

namespace AzureKvManager.Tui.Views;

internal static class DisplayFormat
{
    private const int ShortVersionLength = 8;

    public static string Date(DateTime? dateTime) =>
        dateTime?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? " ";

    public static string ShortVersion(string version) =>
        string.IsNullOrWhiteSpace(version) ? " " : version[..Math.Min(ShortVersionLength, version.Length)];
}
