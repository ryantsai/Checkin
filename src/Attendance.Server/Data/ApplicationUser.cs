using Microsoft.AspNetCore.Identity;

namespace Attendance.Server.Data;

// Add profile data for application users by adding properties to the ApplicationUser class
public class ApplicationUser : IdentityUser
{
    public Guid? EmployeeId { get; set; }
}
