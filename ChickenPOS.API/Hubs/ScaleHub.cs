using Microsoft.AspNetCore.SignalR;

namespace ChickenPOS.API.Hubs;

/// <summary>
/// SignalR hub that clients connect to for receiving live scale weight readings.
/// The server pushes "ReceiveWeight" messages to all connected clients.
/// </summary>
public class ScaleHub : Hub
{
    // No methods needed — server pushes via IHubContext<ScaleHub>
}
