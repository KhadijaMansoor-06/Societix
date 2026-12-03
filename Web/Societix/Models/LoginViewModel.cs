using System.ComponentModel.DataAnnotations;

namespace Societix.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your username.")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }

    // "Student" or "Admin"
    public string Role { get; set; } = "Student";
}