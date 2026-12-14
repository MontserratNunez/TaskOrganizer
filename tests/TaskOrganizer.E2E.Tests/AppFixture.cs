using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Playwright;

namespace TaskOrganizer.E2E.Tests;

/// <summary>
/// Arranca la app compilada con una base de datos temporal y abre un navegador. Usa el Edge instalado;
/// con la variable <c>E2E_BROWSER_CHANNEL</c> se puede elegir otro (p. ej. "chrome").
/// </summary>
public sealed class AppFixture : IAsyncDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("taskorganizer-e2e-").FullName;
    private Process? _app;
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public string BaseUrl { get; private set; } = string.Empty;

    public async Task StartAsync()
    {
        BaseUrl = $"http://127.0.0.1:{FreePort()}";
        var project = Path.Combine(RepositoryRoot(), "src", "TaskOrganizer.Web");
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = project,
            ArgumentList = { Path.Combine(project, "bin", configuration, "net10.0", "TaskOrganizer.Web.dll"), "--urls", BaseUrl },
        };
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["ConnectionStrings__TaskOrganizer"] = $"Data Source={Path.Combine(_directory, "e2e.db")}";
        start.Environment["Logging__LogLevel__Default"] = "Warning";
        _app = Process.Start(start) ?? throw new InvalidOperationException("No se pudo arrancar la app.");

        await WaitForServerAsync();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Channel = Environment.GetEnvironmentVariable("E2E_BROWSER_CHANNEL") ?? "msedge",
        });
    }

    public async Task<IPage> OpenBoardAsync(bool mobile = false)
    {
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = BaseUrl,
            ViewportSize = mobile ? new ViewportSize { Width = 390, Height = 844 } : new ViewportSize { Width = 1280, Height = 900 },
            HasTouch = mobile,
            IsMobile = mobile,
        });
        var page = await context.NewPageAsync();
        await page.GotoAsync("/todo");
        await page.WaitForSelectorAsync(".board[data-ready]");
        return page;
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
        if (_app is not null)
        {
            _app.Kill(entireProcessTree: true);
            await _app.WaitForExitAsync();
            _app.Dispose();
        }

        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // SQLite puede tardar en soltar el archivo; es una carpeta temporal.
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TaskOrganizer.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("No se encuentra la raíz del repositorio.");
    }

    private async Task WaitForServerAsync()
    {
        using var client = new HttpClient();
        for (var attempt = 0; attempt < 60; attempt++)
        {
            try
            {
                if ((await client.GetAsync(new Uri($"{BaseUrl}/todo"))).IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // Todavía está arrancando.
            }

            await Task.Delay(500);
        }

        throw new TimeoutException("La app no respondió a tiempo.");
    }
}
