using Microsoft.AspNetCore.SignalR.Client;

namespace ChickenPOS.Client.Services;

public class ScaleHubService : IAsyncDisposable
{
    private HubConnection? _connection;
    public event Action<decimal>? WeightChanged;

    public async Task StartAsync()
    {
        if (_connection is not null) return;

        _connection = new HubConnectionBuilder()
            .WithUrl("http://localhost:5130/hubs/scale")
            .WithAutomaticReconnect()
            .Build();

        _connection.On<decimal>("ReceiveWeight", weight =>
            WeightChanged?.Invoke(weight));

        await _connection.StartAsync();
    }

    public async Task StopAsync()
    {
        if (_connection is not null)
        {
            await _connection.StopAsync();
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}
