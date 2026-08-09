using Microsoft.Extensions.Localization;

namespace Attendance.Server.Features.Admin.Localization;

public sealed class AdminText(IStringLocalizer<AdminResources> localizer)
{
    public LocalizedString this[string key] => localizer[key];

    public LocalizedString this[string key, params object[] arguments] => localizer[key, arguments];
}
