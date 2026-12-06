namespace ProjectOptimizerLib.DTO
{
	public sealed class LoginResultDTO
	{
		public const string BearerTokenType = "Bearer";

		public string AccessToken { get; init; } = string.Empty;
		public string TokenType { get; init; } = BearerTokenType;
		public DateTime ExpiresAt { get; init; }
		public UserDTO User { get; init; } = null!;
	}
}
