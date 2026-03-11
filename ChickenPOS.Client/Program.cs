using ChickenPOS.Client;
using ChickenPOS.Client.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// API HttpClient
builder.Services.AddScoped(sp =>
    new HttpClient { BaseAddress = new Uri("http://localhost:5130/") });

// ApiService and ScaleHubService
builder.Services.AddScoped<ApiService>();
builder.Services.AddScoped<ScaleHubService>();

await builder.Build().RunAsync();
