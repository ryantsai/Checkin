using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Attendance.Kiosk;
using Attendance.Kiosk.Services;
using Radzen;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddRadzenComponents();

var runtimeOptions = KioskRuntimeOptions.FromConfiguration(
    builder.Configuration,
    builder.HostEnvironment.BaseAddress);
builder.Services.AddSingleton(runtimeOptions);
builder.Services.AddScoped<IKioskLocalizer, KioskLocalizer>();
builder.Services.AddScoped<IReaderServiceClient>(_ =>
{
    if (runtimeOptions.TestMode)
    {
        return new TestReaderServiceClient();
    }

    var client = new HttpClient
    {
        BaseAddress = runtimeOptions.ReaderServiceUri,
        Timeout = TimeSpan.FromSeconds(8)
    };
    return new ReaderServiceClient(client, runtimeOptions);
});
builder.Services.AddScoped<KioskSession>();

await builder.Build().RunAsync();
