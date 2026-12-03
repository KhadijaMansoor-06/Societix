using System.ComponentModel.DataAnnotations;

namespace Societix.Models;

public class RegisterStudentViewModel
{
    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(60, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a username.")]
    [RegularExpression(@"^[a-zA-Z0-9_.]{3,20}$", ErrorMessage = "3-20 characters: letters, numbers, _ or . only.")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm your password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class RegisterAdminViewModel
{
    [Required(ErrorMessage = "Choose a username.")]
    [RegularExpression(@"^[a-zA-Z0-9_.]{3,20}$", ErrorMessage = "3-20 characters: letters, numbers, _ or . only.")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your society name.")]
    [StringLength(80, MinimumLength = 3)]
    public string SocietyName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Upload the university verification letter.")]
    public IFormFile VerificationLetter { get; set; } = default!;

    [Required(ErrorMessage = "Enter a password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm your password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}