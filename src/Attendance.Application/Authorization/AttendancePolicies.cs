namespace Attendance.Application.Authorization;

public static class AttendanceRoles
{
    public const string Administrator = "Administrator";
    public const string AttendanceManager = "AttendanceManager";
    public const string Auditor = "Auditor";
    public const string ReadOnlyOperator = "ReadOnlyOperator";
}

public static class AttendancePolicies
{
    public const string ManageUsers = "attendance.manage-users";
    public const string ManageSites = "attendance.manage-sites";
    public const string ManagePeople = "attendance.manage-people";
    public const string ViewAttendance = "attendance.view-attendance";
    public const string CreateCorrection = "attendance.create-correction";
    public const string ReconcileAttendance = "attendance.reconcile-attendance";
    public const string ViewAudit = "attendance.view-audit";
    public const string SyncTerminal = "attendance.sync-terminal";
    public const string SyncRoster = "attendance.sync-roster";
}
