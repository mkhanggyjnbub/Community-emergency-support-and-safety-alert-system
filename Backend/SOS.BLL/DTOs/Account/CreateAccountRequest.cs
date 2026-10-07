using System.ComponentModel.DataAnnotations;

namespace SOS.BLL.DTOs.Account;

public class CreateAccountRequest
{
    [Required]
    public string AccountType { get; set; } = null!; // "User" or "Staff"

    [Required]
    [EmailAddress]
    public string Email { get; set; } = null!;

    [Required]
    [MinLength(6)]
    public string Password { get; set; } = null!;

    [Required]
    public string FullName { get; set; } = null!;

    [Required]
    public string PhoneNumber { get; set; } = null!;

    [Required]
    public string Role { get; set; } = null!; // Customer, Supporter (For User) OR Administrator, Dispatcher, MapModerator (For Staff)
}
