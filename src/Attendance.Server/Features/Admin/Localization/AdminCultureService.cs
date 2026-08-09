using System.Globalization;
using Microsoft.JSInterop;

namespace Attendance.Server.Features.Admin.Localization;

public sealed class AdminCultureService(IJSRuntime jsRuntime)
{
    public static readonly IReadOnlyDictionary<string, string> SupportedCultures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["en-US"] = "English",
        ["zh-TW"] = "繁體中文",
        ["ja-JP"] = "日本語"
    };

    public string CurrentCultureName { get; private set; } = "en-US";

    public event Action? CultureChanged;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var persisted = await jsRuntime.InvokeAsync<string?>("checkinCulture.get", cancellationToken);
        var browser = await jsRuntime.InvokeAsync<string?>("checkinCulture.browser", cancellationToken);
        var culture = Normalize(persisted) ?? Normalize(browser) ?? "en-US";
        Apply(culture);
    }

    public async Task SetCultureAsync(string cultureName, CancellationToken cancellationToken = default)
    {
        var culture = Normalize(cultureName) ?? "en-US";
        Apply(culture);
        await jsRuntime.InvokeVoidAsync("checkinCulture.set", cancellationToken, culture);
    }

    private void Apply(string cultureName)
    {
        var changed = !string.Equals(CurrentCultureName, cultureName, StringComparison.OrdinalIgnoreCase);
        CurrentCultureName = cultureName;
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        if (changed)
        {
            CultureChanged?.Invoke();
        }
    }

    private static string? Normalize(string? cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName))
        {
            return null;
        }

        if (SupportedCultures.ContainsKey(cultureName))
        {
            return SupportedCultures.Keys.First(x => string.Equals(x, cultureName, StringComparison.OrdinalIgnoreCase));
        }

        var language = cultureName.Split('-', '_')[0];
        return language.ToLowerInvariant() switch
        {
            "zh" => "zh-TW",
            "ja" => "ja-JP",
            "en" => "en-US",
            _ => null
        };
    }
}
