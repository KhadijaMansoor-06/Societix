namespace Societix.Models
{
    public class UserRegisterViewModel
    {
        public string Role { get; set; } // "Student" ya "Admin"
        public string Name { get; set; } // Student ke liye Name, Admin ke liye Username
        public string Email { get; set; }
        public string Password { get; set; }
        public string? SocietyName { get; set; } // Sirf Admin ke liye
        public string? UniversityVerification { get; set; } // Sirf Admin ke liye
    }
}