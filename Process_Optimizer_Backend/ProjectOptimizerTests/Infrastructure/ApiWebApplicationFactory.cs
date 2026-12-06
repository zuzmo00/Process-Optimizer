using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProjectOptimizerAPI;
using ProjectOptimizerAPI.Lib.Database;
using ProjectOptimizerAPI.Lib.Interface;

namespace ProjectOptimizerTests.Infrastructure
{
	public sealed class ApiWebApplicationFactory : WebApplicationFactory<Program>
	{
		private readonly SqliteConnection _connection = new("Data Source=:memory:");

		public HttpClient CreateAnonymousClient() => CreateClient();

		public HttpClient CreateAuthenticatedClient(string? email = null)
		{
			var client = CreateClient();
			client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateUserToken(email));
			return client;
		}

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			_connection.Open();
			builder.UseEnvironment("Development");
			builder.ConfigureServices(services =>
			{
				services.RemoveAll<DbContextOptions<ProjectOptimizerDbContext>>();
				services.AddDbContext<ProjectOptimizerDbContext>(options => options.UseSqlite(_connection));
			});
		}

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);
			_connection.Dispose();
		}

		private string CreateUserToken(string? email)
		{
			using var scope = Services.CreateScope();
			var user = TestDataBuilder.NewUser(email);
			var dbContext = scope.ServiceProvider.GetRequiredService<ProjectOptimizerDbContext>();
			dbContext.Users.Add(user);
			dbContext.SaveChanges();
			return scope.ServiceProvider.GetRequiredService<ITokenService>().CreateToken(user).AccessToken;
		}
	}
}
