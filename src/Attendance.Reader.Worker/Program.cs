using Attendance.Reader.Abstractions;
using Attendance.Reader.Worker;
using Attendance.Reader.Worker.LocalApi;
using Attendance.Reader.Worker.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseWindowsService(options =>
    options.ServiceName = "Attendance Card Reader");

var dataRoot = builder.Environment.IsDevelopment()
    ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
    : Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
var relativeDatabasePath = builder.Configuration["Storage:DatabaseFile"]
    ?? Path.Combine("Attendance", "reader.db");
var databasePath = Path.GetFullPath(Path.Combine(dataRoot, relativeDatabasePath));
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

builder.Services.AddDbContextFactory<ReaderDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath}"));
builder.Services.AddSingleton<ICardReader, NoOpCardReader>();
builder.Services.AddHostedService<ReaderDatabaseInitializer>();
builder.Services.AddHostedService<CardReaderWorker>();
builder.Services.AddSignalR();
builder.Services.AddHealthChecks();

var allowedOrigins = builder.Configuration
    .GetSection("LocalApi:AllowedOrigins")
    .Get<string[]>() ?? [];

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

app.UseCors("Kiosk");
app.MapHealthChecks("/health/live");
app.MapGet("/api/v1/reader/status", () => Results.Ok(new
{
    service = "Attendance.Reader.Worker",
    status = "ready",
    protocolVersion = 1
}));
app.MapHub<CardEventsHub>("/hubs/card-events").RequireCors("Kiosk");

app.Run();
