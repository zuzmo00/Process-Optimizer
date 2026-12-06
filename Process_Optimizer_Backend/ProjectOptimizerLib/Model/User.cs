namespace ProjectOptimizerLib.Model
{
	public class User
	{
		public Guid Id { get; set; }
		public string DisplayName { get; set; } = string.Empty;
		public string Email { get; set; } = string.Empty;
		public string PasswordHash { get; set; } = string.Empty;
		public DateTime CreatedAt { get; set; }
		public ICollection<Project> Projects { get; set; } = new List<Project>();
	}
}
