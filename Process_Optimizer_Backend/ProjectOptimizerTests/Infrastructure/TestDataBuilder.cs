using ProjectOptimizerAPI.Lib.Analysis;
using ProjectOptimizerAPI.Lib.Database;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Enum;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerTests.Infrastructure
{
	public sealed class TestDataBuilder(ProjectOptimizerDbContext dbContext, DateTime now, IDiagramFactory diagramFactory, Guid defaultOwnerId)
	{
		private const string DefaultCurrency = "EUR";

		public static User NewUser(string? email = null) => new()
		{
			Id = Guid.NewGuid(),
			DisplayName = "Test user",
			Email = email ?? $"user-{Guid.NewGuid():N}@test.local",
			PasswordHash = "not-a-real-hash",
			CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
		};

		public async Task<User> AddUserAsync(string? email = null)
		{
			var user = NewUser(email);
			dbContext.Users.Add(user);
			await dbContext.SaveChangesAsync();
			return user;
		}

		public async Task<Project> AddProjectAsync(string? name = null, string? bpmnXml = null, ETimeUnit timeUnit = ETimeUnit.Days, string currency = DefaultCurrency, Guid? ownerId = null)
		{
			var projectName = name ?? $"Project {Guid.NewGuid():N}";
			var project = new Project
			{
				Id = Guid.NewGuid(),
				OwnerId = ownerId ?? defaultOwnerId,
				Name = projectName,
				NormalizedName = NameNormalizer.Normalize(projectName),
				TimeUnit = timeUnit,
				Currency = currency,
				CreatedAt = now,
				UpdatedAt = now
			};
			project.Diagram = diagramFactory.Create(project.Id, bpmnXml ?? DefaultDiagram.Xml, now);
			dbContext.Projects.Add(project);
			await dbContext.SaveChangesAsync();
			return project;
		}

		public async Task<Diagram> SetDiagramAsync(Project project, string bpmnXml)
		{
			diagramFactory.Apply(project.Diagram, bpmnXml, now);
			await dbContext.SaveChangesAsync();
			return project.Diagram;
		}
	}
}
