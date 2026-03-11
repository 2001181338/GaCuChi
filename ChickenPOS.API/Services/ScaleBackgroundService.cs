using System.IO.Ports;
using Microsoft.AspNetCore.SignalR;
using ChickenPOS.API.Hubs;

namespace ChickenPOS.API.Services;

public class ScaleBackgroundService(
    IHubContext<ScaleHub> hub,
    IConfiguration config,
    ILogger<ScaleBackgroundService> logger) : BackgroundService
{
    private const int RetryDelayMs = 3000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var portName = config["Scale:PortName"] ?? "COM3";
        var baudRate = int.TryParse(config["Scale:BaudRate"], out var baud) ? baud : 9600;

        while (!stoppingToken.IsCancellationRequested)
        {
            SerialPort? port = null;
            try
            {
                port = new SerialPort(portName, baudRate) { ReadTimeout = 2000 };
                port.Open();
                logger.LogInformation("Scale connected on {Port} at {Baud} baud.", portName, baudRate);

                while (!stoppingToken.IsCancellationRequested)
                {
                    try
                    {
                        var line = port.ReadLine();
                        if (decimal.TryParse(line.Trim(), out var weight))
                        {
                            await hub.Clients.All.SendAsync("ReceiveWeight", weight, stoppingToken);
                        }
                    }
                    catch (TimeoutException)
                    {
                        // Normal when no data; continue looping
                    }
                }
            }
            catch (FileNotFoundException) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogInformation("Scale not found on {Port}. Retrying in {Delay}ms...", portName, RetryDelayMs);
            }
            catch (UnauthorizedAccessException) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogInformation("Scale port {Port} in use. Retrying in {Delay}ms...", portName, RetryDelayMs);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Scale service error on {Port}. Retrying in {Delay}ms...", portName, RetryDelayMs);
            }
            finally
            {
                try { port?.Close(); } catch { /* ignore */ }
                port?.Dispose();
            }

            if (!stoppingToken.IsCancellationRequested)
                await Task.Delay(RetryDelayMs, stoppingToken);
        }
    }
}
