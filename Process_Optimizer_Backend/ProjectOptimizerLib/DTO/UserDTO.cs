namespace ProjectOptimizerLib.DTO
{
	public sealed class UserDTO
	{
		public Guid Id { get; init; }
		public string DisplayName { get; init; } = string.Empty;
		public string Email { get; init; } = string.Empty;
		public DateTime CreatedAt { get; init; }
	}
}
