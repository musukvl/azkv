namespace AzureKvManager.Tui.Services;

public static class SubscriptionService
{
    public static bool TrySetSubscription(string subscription, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(subscription))
        {
            return true;
        }

        try
        {
            // Runs before the TUI starts, so there is no synchronization context to deadlock on.
            AzCliRunner.RunAsync("account", "set", "--subscription", subscription).GetAwaiter().GetResult();
            return true;
        }
        catch (AzureCliException ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
