using System;
using System.ComponentModel.DataAnnotations;

namespace IJKCheckers
{
    [MetadataType(typeof(CheckerMetaData))]
    public partial class Checker
    {
        // leave empty (important)
    }

    public class CheckerMetaData
    {
        [Required(ErrorMessage = "Checker Name is required")]
        [StringLength(50, ErrorMessage = "Checker Name must be max 50 characters")]
        public string CheckerName { get; set; }

        [Required(ErrorMessage = "Full Name is required")]
        [StringLength(100, ErrorMessage = "Full Name must be max 100 characters")]
        public string FullName { get; set; }

        [Required(ErrorMessage = "Email is required")]
        [RegularExpression(
            @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
            ErrorMessage = "Incorrect email format"
        )]
        public string Email { get; set; }

        [Required(ErrorMessage = "Mobile Number is required")]
        [RegularExpression(
            @"^\+92\d{10}$",
            ErrorMessage = "Mobile number must be like +923122869394"
        )]
        public string MobileNumber { get; set; }

        [Required(ErrorMessage = "Password is required")]
        [MinLength(8, ErrorMessage = "Password must be 8 characters or more")]
        [RegularExpression(
            @"^(?=.*[A-Za-z])(?=.*\d).{8,}$",
            ErrorMessage = "Password must contain letters and numbers"
        )]
        public string CheckerPassword { get; set; }

        public DateTime CreatedAtUtc { get; set; }
    }
}