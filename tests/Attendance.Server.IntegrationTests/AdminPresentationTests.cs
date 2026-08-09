using Attendance.Server.Features.Admin;

namespace Attendance.Server.IntegrationTests;

public sealed class AdminPresentationTests
{
    [Fact]
    public void Admin_localization_resources_have_matching_keys_for_supported_cultures()
    {
        var root = FindRepositoryRoot();
        var resourceDirectory = Path.Combine(root, "src", "Attendance.Server", "Features", "Admin", "Localization");
        var neutral = ReadKeys(Path.Combine(resourceDirectory, "AdminResources.resx"));
        foreach (var culture in new[] { "zh-TW", "ja-JP" })
        {
            var localized = ReadKeys(Path.Combine(resourceDirectory, $"AdminResources.{culture}.resx"));
            Assert.Equal(neutral, localized);
        }
    }

    [Theory]
    [InlineData(-1, TerminalPresence.Online)]
    [InlineData(4, TerminalPresence.Online)]
    [InlineData(6, TerminalPresence.Degraded)]
    [InlineData(30, TerminalPresence.Degraded)]
    [InlineData(31, TerminalPresence.Offline)]
    public void Terminal_presence_uses_heartbeat_age(int ageMinutes, TerminalPresence expected)
    {
        var now = new DateTimeOffset(2026, 8, 9, 12, 0, 0, TimeSpan.Zero);
        var result = AdminQueryService.GetPresence(now.AddMinutes(-ageMinutes), now);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Terminal_without_heartbeat_is_never_seen()
    {
        var now = new DateTimeOffset(2026, 8, 9, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(TerminalPresence.NeverSeen, AdminQueryService.GetPresence(null, now));
    }

    private static HashSet<string> ReadKeys(string path)
    {
        using var stream = File.OpenRead(path);
        var document = System.Xml.Linq.XDocument.Load(stream);
        return document.Root!.Elements("data").Select(x => (string)x.Attribute("name")!).ToHashSet(StringComparer.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Attendance.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }
}
