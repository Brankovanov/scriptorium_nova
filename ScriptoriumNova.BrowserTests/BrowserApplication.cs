using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Data.SqlClient;

namespace ScriptoriumNova.BrowserTests;

public sealed class BrowserApplication : IAsyncLifetime
{
    private readonly string databaseName = $"ScriptoriumNova_BrowserTest_{Guid.NewGuid():N}";
    private readonly List<string> logs = [];
    private Process? process;
    private Process? additionalProcess;
    public string BaseUrl { get; private set; } = string.Empty;
    public string Root { get; } = FindRoot();

    public async Task InitializeAsync()
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            BaseUrl = $"http://127.0.0.1:{port}";
            string configuration = Directory.GetParent(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar))!.Name;
            string webRoot = Path.Combine(Root, "Scriptorium_Nova.Web");
            string assembly = Path.Combine(webRoot, "bin", configuration, "net10.0", "Scriptorium_Nova.Web.dll");
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = webRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            start.ArgumentList.Add(assembly);
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            start.Environment["ASPNETCORE_URLS"] = BaseUrl;
            start.Environment["ConnectionStrings__DefaultConnection"] = $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";
            start.Environment["Seed__DemoUsers"] = "false";
            start.Environment["Seed__AdminEmail"] = "";
            start.Environment["Seed__AdminPassword"] = "";
            start.Environment["Email__Smtp__Enabled"] = "false";
            process = new Process { StartInfo = start };
            process.OutputDataReceived += (_, e) => Capture(e.Data);
            process.ErrorDataReceived += (_, e) => Capture(e.Data);
            if (!process.Start()) throw new InvalidOperationException("Could not start the browser test server.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            DateTime deadline = DateTime.UtcNow.AddSeconds(90);
            while (DateTime.UtcNow < deadline)
            {
                if (process.HasExited) throw new InvalidOperationException($"Test server exited: {LogText()}");
                try
                {
                    using HttpResponseMessage response = await client.GetAsync(BaseUrl);
                    if (response.IsSuccessStatusCode) return;
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) { }
                await Task.Delay(500);
            }
            throw new TimeoutException($"Test server did not become ready: {LogText()}");
        }
        catch (Exception initializationError)
        {
            try
            {
                await DisposeAsync();
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException("Browser test initialization and cleanup both failed.", initializationError, cleanupError);
            }
            throw;
        }
    }

    public async Task<string> StartAdditionalAsync()
    {
        if (additionalProcess != null) throw new InvalidOperationException("The second test server is already running.");
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        string url = $"http://127.0.0.1:{port}";
        string configuration = Directory.GetParent(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar))!.Name;
        string webRoot = Path.Combine(Root, "Scriptorium_Nova.Web");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = webRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(Path.Combine(webRoot, "bin", configuration, "net10.0", "Scriptorium_Nova.Web.dll"));
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_URLS"] = url;
        start.Environment["ConnectionStrings__DefaultConnection"] = $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";
        start.Environment["Seed__DemoUsers"] = "false";
        start.Environment["Seed__AdminEmail"] = "";
        start.Environment["Seed__AdminPassword"] = "";
        start.Environment["Email__Smtp__Enabled"] = "false";
        additionalProcess = new Process { StartInfo = start };
        additionalProcess.OutputDataReceived += (_, e) => Capture(e.Data);
        additionalProcess.ErrorDataReceived += (_, e) => Capture(e.Data);
        if (!additionalProcess.Start()) throw new InvalidOperationException("Could not start the second browser test server.");
        additionalProcess.BeginOutputReadLine();
        additionalProcess.BeginErrorReadLine();
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        DateTime deadline = DateTime.UtcNow.AddSeconds(90);
        while (DateTime.UtcNow < deadline)
        {
            if (additionalProcess.HasExited) throw new InvalidOperationException($"Second test server exited: {LogText()}");
            try
            {
                using HttpResponseMessage response = await client.GetAsync(url);
                if (response.IsSuccessStatusCode) return url;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(500);
        }
        throw new TimeoutException($"Second test server did not become ready: {LogText()}");
    }

    public async Task DisposeAsync()
    {
        if (additionalProcess != null)
        {
            if (!additionalProcess.HasExited)
            {
                additionalProcess.Kill(entireProcessTree: true);
                await additionalProcess.WaitForExitAsync();
            }
            additionalProcess.Dispose();
            additionalProcess = null;
        }
        if (process != null)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
            process.Dispose();
            process = null;
        }
        SqlConnection.ClearAllPools();
        await using var connection = new SqlConnection("Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True;");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID(@name) IS NOT NULL BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END";
        command.Parameters.AddWithValue("@name", databaseName);
        await command.ExecuteNonQueryAsync();
    }

    private void Capture(string? line)
    {
        if (line == null) return;
        lock (logs) logs.Add(line);
    }

    public string LogText()
    {
        lock (logs) return string.Join(Environment.NewLine, logs.TakeLast(100));
    }

    private static string FindRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "Scriptorium_Nova.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Could not locate the solution root.");
    }
}
