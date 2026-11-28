namespace backend_dotnet.Security;

// Các tên ROLE_* được dùng trong JWT và React.
public static class HrmRoles
{
    public const string Admin = "ROLE_ADMIN";
    public const string Manager = "ROLE_MANAGER";
    public const string Hr = "ROLE_HR";
    public const string Employee = "ROLE_USER";
    public const string AdminManager = Admin + "," + Manager;
    public const string StaffManagement = AdminManager + "," + Hr;
    public const string All = StaffManagement + "," + Employee;
}
