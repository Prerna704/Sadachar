namespace Sadachar.Core.Enums;

public enum UserRole
{
    Student = 1,
    Teacher = 2,
    Admin = 3,
    Parent = 5,
    Volunteer = 6,
    [Obsolete("Use Teacher. Existing Educator records are treated as teachers.")]
    Educator = Teacher,
    [Obsolete("Use Admin. Existing Auditor records are treated as administrators.")]
    Auditor = Admin
}

