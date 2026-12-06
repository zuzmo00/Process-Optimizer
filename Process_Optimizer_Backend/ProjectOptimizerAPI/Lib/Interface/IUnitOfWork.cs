namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface IUnitOfWork
	{
		IUserRepository UserRepository { get; }
		IProjectRepository ProjectRepository { get; }
		IDiagramRepository DiagramRepository { get; }

		Task SaveChangesAsync();
		Task SaveChangesOrConflictAsync(string conflictMessage);
	}
}
