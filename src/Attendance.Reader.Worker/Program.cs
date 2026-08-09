using Attendance.Reader.Abstractions;
using Attendance.Reader.Pcsc;
using Attendance.Reader.Worker;
using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.LocalApi;
using Attendance.Reader.Worker.Persistence;
using Attendance.Reader.Worker.Scanning;
using Attendance.Reader.Worker.Synchronization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseWindowsService(options =>
    options.ServiceName = "Attendance Card Reader");

builder.Services.AddOptions<ReaderStorageOptions>()
    .BindConfiguration(ReaderStorageOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddOptions<ReaderIdentityOptions>()
    .BindConfiguration(ReaderIdentityOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddOptions<CardReaderOptions>()
    .BindConfiguration(CardReaderOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddOptions<ReaderLocalApiOptions>()
    .BindConfiguration(ReaderLocalApiOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddOptions<ReaderRemoteServerOptions>()
    .BindConfiguration(ReaderRemoteServerOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<ReaderStorageOptions>, ReaderOptionsValidator>();
builder.Services.AddSingleton<IValidateOptions<ReaderIdentityOptions>, ReaderOptionsValidator>();
builder.Services.AddSingleton<IValidateOptions<CardReaderOptions>, ReaderOptionsValidator>();
builder.Services.AddSingleton<IValidateOptions<ReaderLocalApiOptions>, ReaderOptionsValidator>();
builder.Services.AddSingleton<IValidateOptions<ReaderRemoteServerOptions>, ReaderOptionsValidator>();

var configuredUrls = builder.Configuration.GetValue<string>("Urls") ?? "http://127.0.0.1:47621";
var urlValues = configuredUrls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
if (urlValues.Length == 0)
{
    throw new InvalidOperationException("The reader local API must bind to at least one loopback URL.");
}

foreach (var configuredUrl in urlValues)
{
    if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var uri)
        || uri.Scheme is not ("http" or "https")
        || uri.AbsolutePath is not ("" or "/")
        || !ReaderLocalApiSecurity.IsLoopback(uri.Host))
    {
        throw new InvalidOperationException("The reader local API must bind only to loopback addresses.");
    }
}

var dataRoot = builder.Configuration.GetValue<string>("Storage:DataRoot")
    ?? (builder.Environment.IsDevelopment()
        ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        : Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
var relativeDatabasePath = builder.Configuration["Storage:DatabaseFile"]
    ?? Path.Combine("Attendance", "reader.db");
var databasePath = Path.GetFullPath(Path.Combine(dataRoot, relativeDatabasePath));
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

builder.Services.AddDbContextFactory<ReaderDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath};Cache=Shared;Default Timeout=5"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ICardReader>(serviceProvider =>
{
    var options = serviceProvider.GetRequiredService<IOptions<CardReaderOptions>>().Value;
    return options.Mode.Trim().ToLowerInvariant() switch
    {
        "test" => serviceProvider.GetRequiredService<SimulatedCardReader>(),
        "pcsc" => ActivatorUtilities.CreateInstance<UnavailablePcscReader>(serviceProvider),
        _ => ActivatorUtilities.CreateInstance<NoOpCardReader>(serviceProvider)
    };
});
builder.Services.AddSingleton<SimulatedCardReader>();
builder.Services.AddSingleton<ILocalCardEventPublisher, SignalRCardEventPublisher>();
builder.Services.AddSingleton<IScanRecorder, ScanRecorder>();
builder.Services.AddSingleton<ReaderQueueRepository>();
builder.Services.AddSingleton<ReaderRosterRepository>();
builder.Services.AddSingleton<RosterSyncCoordinator>();
builder.Services.AddSingleton<ReaderSyncHealth>();
builder.Services.AddSingleton<ReaderStatusService>();
builder.Services.AddHttpClient("central", (serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<ReaderRemoteServerOptions>>().Value;
    client.BaseAddress = options.BaseUrl;
    client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
});
builder.Services.AddSingleton<IScanEventsSyncClient, ScanEventsSyncClient>();
builder.Services.AddSingleton<IManualAttendanceSyncClient, ManualAttendanceSyncClient>();
builder.Services.AddSingleton<IRosterSyncClient, RosterSyncClient>();
builder.Services.AddHostedService<ReaderDatabaseInitializer>();
builder.Services.AddHostedService<CardReaderWorker>();
builder.Services.AddHostedService<ScanEventsSyncWorker>();
builder.Services.AddHostedService<ManualAttendanceSyncWorker>();
builder.Services.AddHostedService<RosterSyncWorker>();
builder.Services.AddSignalR();
builder.Services.AddHealthChecks();

var allowedOrigins = (builder.Configuration.GetSection("LocalApi:AllowedOrigins").Get<string[]>() ?? [])
    .Select(ReaderLocalApiSecurity.CanonicalOrigin)
    .Where(origin => origin.Length > 0)
    .Distinct(StringComparer.Ordinal)
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Kiosk", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});

var app = builder.Build();

app.UseMiddleware<ReaderLocalApiSecurityMiddleware>();
app.UseCors("Kiosk");
app.MapHealthChecks("/health/live");
app.MapReaderApi();
app.MapHub<CardEventsHub>("/hubs/card-events").RequireCors("Kiosk");

app.Run();
