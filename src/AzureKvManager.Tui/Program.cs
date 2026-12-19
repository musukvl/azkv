using System.Reflection;
using Terminal.Gui.App;
using AzureKvManager.Tui.Views;
using AzureKvManager.Tui.Services;
using AzureKvManager.Tui.ViewModels;
using AzureKvManager.Tui.Themes;
using Spectre.Console;
using Spectre.Console.Cli;

namespace AzureKvManager.Tui;

class Program
{
    static int Main(string[] args)
    {
        if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h"))
        {
            ShowHelp();
            return 0;
        }

        if (args.Length > 0 && (args[0] == "--version" || args[0] == "-v"))
        {
            Console.WriteLine(GetVersion());
            return 0;
        }

        var app = new CommandApp<LaunchCommand>();
        app.Configure(config =>
        {
            config.SetApplicationName("azkv");
        });

        return app.Run(args);
    }

    static string GetVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrWhiteSpace(informational))
        {
            return assembly.GetName().Version?.ToString() ?? "unknown";
        }

        // The SDK appends "+<commit sha>" source-control metadata.
        var metadataIndex = informational.IndexOf('+');

        return metadataIndex < 0 ? informational : informational[..metadataIndex];
    }

    static int RunApplication(string? subscription, string? themeName, string? filter)
    {
        if (!string.IsNullOrEmpty(subscription))
        {
            if (!SubscriptionService.TrySetSubscription(subscription, out var errorMessage))
            {
                AnsiConsole.MarkupLine($"[red]Failed to switch subscription:[/] {errorMessage}");
                return 1;
            }
        }

        var azureService = new AzureCliService();
        var mainWindowViewModel = new MainWindowViewModel(azureService);

        ThemeProvider.Initialize();

        // Terminal.Gui v2 binds Quit to Esc only; keep Esc (also closes dialogs) and add the advertised Ctrl+Q.
        Application.SetDefaultKeyBinding(
            Terminal.Gui.Input.Command.Quit,
            Terminal.Gui.Input.Bind.All(Terminal.Gui.Input.Key.Esc, Terminal.Gui.Input.Key.Q.WithCtrl));

        using IApplication app = Application.Create().Init();

        if (!string.IsNullOrEmpty(themeName))
        {
            ThemeProvider.ApplyTheme(themeName);
        }

        using var mainWindow = new MainWindow(app, mainWindowViewModel, filter);
        app.Run(mainWindow);

        return 0;
    }

    sealed class LaunchCommand : Command<LaunchSettings>
    {
        public override int Execute(CommandContext context, LaunchSettings settings, CancellationToken cancellationToken)
        {
            return RunApplication(settings.Subscription, settings.ThemeName, settings.Filter);
        }
    }

    sealed class LaunchSettings : CommandSettings
    {
        [CommandOption("-s|--subscription <NAME>")]
        public string? Subscription { get; set; }

        [CommandOption("-t|--theme <NAME>")]
        public string? ThemeName { get; set; }

        [CommandArgument(0, "[FILTER]")]
        public string? Filter { get; set; }
    }
    
    static void ShowHelp()
    {
        ThemeProvider.Initialize();
        var availableThemes = string.Join(", ", ThemeProvider.GetThemeNames());

        AnsiConsole.Write(
            new FigletText("Azure KV Manager")
                .LeftJustified()
                .Color(Spectre.Console.Color.Blue));
        
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[bold]USAGE:[/]");
        AnsiConsole.MarkupLine("  azkv [[OPTIONS]] [[FILTER]]");
        AnsiConsole.WriteLine();
        
        AnsiConsole.MarkupLine("[bold]OPTIONS:[/]");
        AnsiConsole.MarkupLine("  [cyan]-s, --subscription[/] [grey]<NAME>[/]   Switch to the specified Azure subscription");
        AnsiConsole.MarkupLine("  [cyan]-t, --theme[/] [grey]<NAME>[/]          Set color theme");
        AnsiConsole.MarkupLine($"                                     [grey]Themes:[/] {Markup.Escape(availableThemes)}");
        AnsiConsole.MarkupLine("  [cyan]-v, --version[/]                        Show the application version");
        AnsiConsole.MarkupLine("  [cyan]-h, --help[/]                           Show this help message");
        AnsiConsole.WriteLine();
        
        AnsiConsole.MarkupLine("[bold]ARGUMENTS:[/]");
        AnsiConsole.MarkupLine("  [cyan]FILTER[/]                  Initial filter text for Key Vault list");
        AnsiConsole.WriteLine();
        
        AnsiConsole.MarkupLine("[bold]EXAMPLES:[/]");
        AnsiConsole.MarkupLine("  azkv                             Launch without any filters");
        AnsiConsole.MarkupLine("  azkv bip                         Launch with 'bip' filter applied to Key Vaults");
        AnsiConsole.MarkupLine("  azkv -s my-subscription          Switch subscription before launching");
        AnsiConsole.MarkupLine("  azkv -s my-sub prod              Switch subscription and filter by 'prod'");
        AnsiConsole.MarkupLine("  azkv -t Dark                     Launch with Dark theme");
        AnsiConsole.MarkupLine("  azkv -t \"Amber Phosphor\"         Launch with Amber Phosphor theme");
        AnsiConsole.WriteLine();
        
        AnsiConsole.MarkupLine("[bold]NAVIGATION:[/]");
        AnsiConsole.MarkupLine("  [dim]Tab/Shift+Tab[/]              Move between controls");
        AnsiConsole.MarkupLine("  [dim]Arrow keys[/]                 Navigate within lists");
        AnsiConsole.MarkupLine("  [dim]Enter[/]                      Select item");
        AnsiConsole.MarkupLine("  [dim]Ctrl+Q / Esc[/]               Quit application");
    }
}
