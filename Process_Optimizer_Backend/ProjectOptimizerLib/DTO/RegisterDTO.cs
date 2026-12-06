using System.ComponentModel.DataAnnotations;

namespace ProjectOptimizerLib.DTO
{
	public sealed class RegisterDTO
	{
		[Required(ErrorMessage = "The display name is required.")]
		[StringLength(FieldLimits.NameMaxLength, MinimumLength = FieldLimits.DisplayNameMinLength, ErrorMessage = "The display name must be 2 to 100 characters long.")]
		public string DisplayName { get; set; } = string.Empty;

		[Required(ErrorMessage = "The e-mail address is required.")]
		[EmailAddress(ErrorMessage = "The e-mail address is not valid.")]
		[StringLength(FieldLimits.EmailMaxLength, ErrorMessage = "The e-mail address must be at most 254 characters long.")]
		public string Email { get; set; } = string.Empty;

		/// <summary>15 to 128 characters; spaces and any printable character are allowed, no composition rules.</summary>
		[Required(ErrorMessage = "The password is required.")]
		[StringLength(FieldLimits.PasswordMaxLength, MinimumLength = FieldLimits.PasswordMinLength, ErrorMessage = "The password must be 15 to 128 characters long.")]
		public string Password { get; set; } = string.Empty;
	}
}
