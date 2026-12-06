namespace ProjectOptimizerAPI.Lib.Interface
{
	public interface IRepository<TEntity> where TEntity : class
	{
		Task<TDto> GetRequiredAsync<TDto>(Guid id);
		void Add(TEntity entity);
		void Remove(TEntity entity);
	}
}
