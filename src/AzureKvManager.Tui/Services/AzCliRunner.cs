using System.Diagnostics;

namespace AzureKvManager.Tui.Services;

/// <summary>Runs Azure CLI (<c>az</c>) commands and returns their standard output.</summary>
internal static class AzCliRunner
{
    public static async Task<string> RunAsync(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "az",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo)
                ?? throw new AzureCliException("Failed to start Azure CLI process.");

            // Drain both streams before waiting for exit so a full pipe buffer cannot deadlock the child.
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync());

            if (process.ExitCode != 0)
            {
                var error = errorTask.Result.Trim();
                throw new AzureCliException(string.IsNullOrEmpty(error)
                    ? $"Azure CLI command failed with exit code {process.ExitCode}"
                    : error);
            }

            return outputTask.Result;
        }
        catch (Exception ex) when (ex is not AzureCliException)
        {
            throw new AzureCliException($"Failed to execute Azure CLI: {ex.Message}", ex);
        }
    }
}
