using System.ComponentModel.DataAnnotations;

namespace ProjectOptimizerLib.DTO
{
	public sealed class LoginDTO
	{
		[Required(ErrorMessage = "The e-mail address is required.")]
		[EmailAddress(ErrorMessage = "The e-mail address is not valid.")]
		[StringLength(FieldLimits.EmailMaxLength, ErrorMessage = "The e-mail address must be at most 254 characters long.")]
		public string Email { get; set; } = string.Empty;

		[Required(ErrorMessage = "The password is required.")]
		[StringLength(FieldLimits.PasswordMaxLength, ErrorMessage = "The password must be at most 128 characters long.")]
		public string Password { get; set; } = string.Empty;
	}
}
