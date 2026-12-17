using System;
using System.IO;
using HERALD.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace HERALD.Services;
//usługa serwera http
public class TruthwatcherHost
{
    private readonly TruthwatcherService _service;
    private WebApplication? _app;

    public TruthwatcherHost(TruthwatcherService service)
    {
        _service = service;
    }

    public void Start()
    {
        try
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string webRoot = Path.Combine(baseDir, "wwwroot");

            var options = new WebApplicationOptions
            {
                Args = Array.Empty<string>(),
                ContentRootPath = baseDir,
                WebRootPath = Directory.Exists(webRoot) ? webRoot : null
            };

            var builder = WebApplication.CreateBuilder(options);

            builder.WebHost.UseUrls("http://0.0.0.0:5000");

            var app = builder.Build();

            app.UseDefaultFiles();
            app.UseStaticFiles();

            app.MapGet("/api/health", () => new { ok = true, status = "TRUTHWATCHER ONLINE" });
            app.MapGet("/api/state", () => _service.GetState());
            app.MapGet("/api/scenarios", () => new { files = _service.GetScenarios() });
            app.MapPost("/api/arm", (ArmRequest req) => _service.Arm(req.FileName));
            app.MapPost("/api/preflight", () => _service.StartPreflight());
            app.MapPost("/api/incident/trigger", () => _service.TriggerIncident());
            app.MapPost("/api/incident/repair", () => _service.RepairIncident());
            app.MapPost("/api/chat", (ChatRequest req) => _service.SubmitGmChat(req.Sender, req.Text));
            app.MapGet("/api/ports", () =>
            {
                var snap = _service.GetState();
                return new
                {
                    ports = snap.SerialPorts,
                    detecting = snap.SerialDetecting,
                    connected = snap.UsbConnected,
                    port = snap.UsbPort
                };
            });
            app.MapPost("/api/serial/detect", () => _service.DetectSerial());
            app.MapPost("/api/serial/connect", (SerialConnectRequest req) => _service.ConnectSerial(req.PortName));

            _app = app;

            _ = StartKestrelAsync(app);
        }
        catch (Exception ex)
        {
            _service.AddGameLog("SESJA", "Błąd startu serwera: " + ex.Message);
        }
    }

    private async System.Threading.Tasks.Task StartKestrelAsync(WebApplication app)
    {
        try
        {
            await app.StartAsync();
            _service.AddGameLog("SESJA", "TRUTHWATCHER nasłuchuje na porcie 5000 (LAN / Tailscale / localhost).");
        }
        catch (Exception ex)
        {
            _service.AddGameLog("SESJA", "Port 5000 zajęty albo błąd serwera: " + ex.Message);
        }
    }

    public void Stop()
    {
        if (_app != null)
        {
            var app = _app;
            _app = null;
            try
            {

                app.StopAsync().Wait(TimeSpan.FromSeconds(2));
                app.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(1));
            }
            catch
            {
            }
        }
    }
}
