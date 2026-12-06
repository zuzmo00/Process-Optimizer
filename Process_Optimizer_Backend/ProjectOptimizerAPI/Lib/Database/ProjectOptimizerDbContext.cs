using Microsoft.EntityFrameworkCore;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Database
{
	public class ProjectOptimizerDbContext(DbContextOptions<ProjectOptimizerDbContext> options) : DbContext(options)
	{
		public DbSet<User> Users => Set<User>();
		public DbSet<Project> Projects => Set<Project>();
		public DbSet<Diagram> Diagrams => Set<Diagram>();

		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			base.OnModelCreating(modelBuilder);
			modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProjectOptimizerDbContext).Assembly);
		}
	}
}
