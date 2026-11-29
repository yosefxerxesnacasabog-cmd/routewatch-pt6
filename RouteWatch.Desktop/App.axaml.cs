using System.Text.Json;
using Microsoft.Data.Sqlite;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RouteWatch.Core;

namespace RouteWatch.Desktop;

public sealed partial class App : Application
{
    private ServiceProvider? _services;
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RouteWatch-Student");
            Directory.CreateDirectory(folder);
            var connection = new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, "shipments.db") };
            var options = new DbContextOptionsBuilder<ShipmentDb>().UseSqlite(connection.ToString()).Options;
            var services = new ServiceCollection();
            services.AddSingleton(options);
            services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(15) });
            services.AddSingleton<ShipmentService>();
            services.AddSingleton<MainViewModel>();
            _services = services.BuildServiceProvider();
            var vm = _services.GetRequiredService<MainViewModel>();
            string? configurationWarning = null;
            try
            {
                var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
                var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? throw new InvalidDataException("Settings are empty.");
                vm.BaseAddress = settings.ApiBaseAddress?.Trim() ?? "";
                vm.BranchCode = settings.DefaultBranch?.Trim() ?? "";
                if (!ShipmentRules.ValidBranch(vm.BranchCode) ||
                    !Uri.TryCreate(vm.BaseAddress, UriKind.Absolute, out var address) ||
                    (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
                    configurationWarning = "Check appsettings.json. Enter an HTTP or HTTPS service address and a branch such as BR-001.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                configurationWarning = "Configuration could not be read. Enter a service URL and branch. " + ex.Message;
            }
            desktop.MainWindow = new MainWindow { DataContext = vm, StartupConfigurationWarning = configurationWarning };
            desktop.Exit += (_, _) => _services.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
    private sealed record Settings(string? ApiBaseAddress, string? DefaultBranch);
}
