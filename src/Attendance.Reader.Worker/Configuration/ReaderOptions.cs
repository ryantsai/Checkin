using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker.Configuration;

public sealed class ReaderStorageOptions
{
    public const string SectionName = "Storage";

    [Required]
    public string DatabaseFile { get; init; } = Path.Combine("Attendance", "reader.db");

    public string? DataRoot { get; init; }
}

public sealed class ReaderIdentityOptions
{
    public const string SectionName = "Terminal";

    public Guid TerminalId { get; init; }
    public Guid SiteId { get; init; }
    public string? Credential { get; init; }
}

public sealed class CardReaderOptions
{
    public const string SectionName = "CardReader";

    /// <summary>None, Test, or Pcsc. Pcsc currently reports unavailable until a model is qualified.</summary>
    public string Mode { get; init; } = "None";
    public string? PreferredReaderName { get; init; }
    public TimeSpan DuplicateObservationWindow { get; init; } = TimeSpan.FromSeconds(2);
    public int TestQueueCapacity { get; init; } = 256;
}

public sealed class ReaderLocalApiOptions
{
    public const string SectionName = "LocalApi";
    public string[] AllowedOrigins { get; init; } = [];
    public string[] AllowedHosts { get; init; } = ["127.0.0.1", "localhost"];
    public string? PairingToken { get; init; }
}

public sealed class ReaderRemoteServerOptions
{
    public const string SectionName = "RemoteServer";
    public Uri BaseUrl { get; init; } = new("https://localhost:7045");
    public int SyncBatchSize { get; init; } = 100;
    public TimeSpan SyncInterval { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan RosterRefreshInterval { get; init; } = TimeSpan.FromMinutes(15);
    public TimeSpan LeaseDuration { get; init; } = TimeSpan.FromMinutes(2);
    public int RequestTimeoutSeconds { get; init; } = 30;
}

public sealed class ReaderOptionsValidator : IValidateOptions<ReaderStorageOptions>, IValidateOptions<ReaderIdentityOptions>, IValidateOptions<CardReaderOptions>, IValidateOptions<ReaderLocalApiOptions>, IValidateOptions<ReaderRemoteServerOptions>
{
    public ValidateOptionsResult Validate(string? name, ReaderStorageOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.DatabaseFile) || Path.IsPathRooted(options.DatabaseFile) || options.DatabaseFile.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part == ".."))
        {
            return ValidateOptionsResult.Fail("Storage:DatabaseFile must be a relative path without parent traversal.");
        }

        return ValidateOptionsResult.Success;
    }

    public ValidateOptionsResult Validate(string? name, ReaderIdentityOptions options)
    {
        return options.TerminalId == Guid.Empty || options.SiteId == Guid.Empty
            ? ValidateOptionsResult.Fail("Terminal:TerminalId and Terminal:SiteId are required.")
            : ValidateOptionsResult.Success;
    }

    public ValidateOptionsResult Validate(string? name, CardReaderOptions options)
    {
        var mode = options.Mode.Trim();
        if (!mode.Equals("None", StringComparison.OrdinalIgnoreCase) && !mode.Equals("Test", StringComparison.OrdinalIgnoreCase) && !mode.Equals("Pcsc", StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail("CardReader:Mode must be None, Test, or Pcsc.");
        }

        return options.DuplicateObservationWindow < TimeSpan.Zero || options.DuplicateObservationWindow > TimeSpan.FromMinutes(5) || options.TestQueueCapacity is < 1 or > 10_000
            ? ValidateOptionsResult.Fail("CardReader duplicate window or test queue capacity is outside the supported range.")
            : ValidateOptionsResult.Success;
    }

    public ValidateOptionsResult Validate(string? name, ReaderLocalApiOptions options)
    {
        if (options.AllowedOrigins.Any(origin =>
                string.IsNullOrWhiteSpace(origin)
                || Reader.Worker.LocalApi.ReaderLocalApiSecurity.CanonicalOrigin(origin) is ""))
        {
            return ValidateOptionsResult.Fail("LocalApi:AllowedOrigins must contain exact absolute HTTP(S) origins without a path, query, or wildcard.");
        }

        if (options.AllowedHosts.Length == 0
            || options.AllowedHosts.Any(host =>
                host.Contains('*', StringComparison.Ordinal)
                || !Reader.Worker.LocalApi.ReaderLocalApiSecurity.IsLoopback(
                    Reader.Worker.LocalApi.ReaderLocalApiSecurity.NormalizeHost(host))))
        {
            return ValidateOptionsResult.Fail("LocalApi:AllowedHosts must contain one or more exact loopback hosts.");
        }

        return ValidateOptionsResult.Success;
    }

    public ValidateOptionsResult Validate(string? name, ReaderRemoteServerOptions options)
    {
        if (!options.BaseUrl.IsAbsoluteUri || options.BaseUrl.Scheme is not ("http" or "https") || options.BaseUrl.AbsolutePath != "/" && options.BaseUrl.AbsolutePath.Length > 0)
        {
            return ValidateOptionsResult.Fail("RemoteServer:BaseUrl must be an absolute HTTP(S) origin.");
        }

        return options.SyncBatchSize is < 1 or > 500 || options.RequestTimeoutSeconds is < 1 or > 300 || options.LeaseDuration <= TimeSpan.Zero
            ? ValidateOptionsResult.Fail("RemoteServer sync limits are outside the supported range.")
            : ValidateOptionsResult.Success;
    }
}
