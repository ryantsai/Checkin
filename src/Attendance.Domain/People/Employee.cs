namespace Attendance.Domain.People;

public sealed class Employee
{
    private Employee()
    {
    }

    private Employee(Guid id, string employeeNumber, string displayName, DateTimeOffset createdAtUtc)
    {
        Id = id;
        EmployeeNumber = Require(employeeNumber, nameof(employeeNumber), 64);
        DisplayName = Require(displayName, nameof(displayName), 200);
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public string EmployeeNumber { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Employee Create(Guid id, string employeeNumber, string displayName, DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Employee identifier is required.", nameof(id));
        }

        return new Employee(id, employeeNumber, displayName, createdAtUtc);
    }

    public void Rename(string displayName, DateTimeOffset changedAtUtc)
    {
        DisplayName = Require(displayName, nameof(displayName), 200);
        UpdatedAtUtc = changedAtUtc.ToUniversalTime();
    }

    public void SetActive(bool isActive, DateTimeOffset changedAtUtc)
    {
        IsActive = isActive;
        UpdatedAtUtc = changedAtUtc.ToUniversalTime();
    }

    private static string Require(string value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A value is required.", parameterName);
        }

        var normalized = value.Trim();
        return normalized.Length > maxLength
            ? throw new ArgumentOutOfRangeException(parameterName, $"Value cannot exceed {maxLength} characters.")
            : normalized;
    }
}
