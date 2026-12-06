using ProjectOptimizerAPI.Lib.Interface;

namespace ProjectOptimizerTests.Infrastructure
{
	public sealed class TestCurrentUserService : ICurrentUserService
	{
		public Guid UserId { get; set; }
	}
}
