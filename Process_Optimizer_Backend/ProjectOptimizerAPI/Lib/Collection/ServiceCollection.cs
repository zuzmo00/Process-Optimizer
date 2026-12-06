using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using Mapster;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using ProjectOptimizerAPI.Lib.Analysis;
using ProjectOptimizerAPI.Lib.Database;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerAPI.Lib.Middleware;
using ProjectOptimizerAPI.Lib.Repository;
using ProjectOptimizerAPI.Lib.Service;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Collection
{
	public static class ServiceCollection
	{
		public const string ApiTitle = "Project Optimizer API";
		public const string CorsPolicyName = "Frontend";
		private const string ConnectionStringName = "DefaultConnection";
		private const string CorsSectionName = "Cors:AllowedOrigins";
		private const int PasswordHashIterations = 210_000;
		private const long AnalysisCacheSizeLimit = 200_000;
		private static readonly TimeSpan TokenClockSkew = TimeSpan.FromMinutes(1);

		public static IServiceCollection AddApiControllers(this IServiceCollection services)
		{
			services
				.AddControllers(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
				.AddJsonOptions(options =>
				{
					options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
					options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
				})
				.ConfigureApiBehaviorOptions(options =>
					options.InvalidModelStateResponseFactory = context =>
						new BadRequestObjectResult(ApiResponseFactory.ValidationError(context.ModelState)));

			services.AddExceptionHandler<ApiExceptionHandler>();
			services.AddProblemDetails();
			return services;
		}

		public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
		{
			services.AddDbContext<ProjectOptimizerDbContext>(options =>
				options.UseSqlite(configuration.GetConnectionString(ConnectionStringName)));
			return services;
		}

		public static IServiceCollection AddMappings(this IServiceCollection services)
		{
			TypeAdapterConfig.GlobalSettings.Scan(Assembly.GetExecutingAssembly());
			services.AddMapster();
			return services;
		}

		public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
		{
			services.AddEndpointsApiExplorer();
			services.AddSwaggerGen(options =>
			{
				options.SwaggerDoc("v1", new OpenApiInfo { Title = ApiTitle, Version = "v1" });
				options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml"));
				options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, BearerSecurityScheme);
				options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
				{
					[new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, document)] = []
				});
			});
			return services;
		}

		public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
		{
			var jwtSection = configuration.GetSection(JwtOptions.SectionName);
			var jwtOptions = jwtSection.Get<JwtOptions>() ?? throw new InvalidOperationException("The Jwt configuration section is missing.");
			EnsureSigningKey(jwtOptions.SigningKey);
			services.Configure<JwtOptions>(jwtSection);
			services.Configure<PasswordHasherOptions>(options => options.IterationCount = PasswordHashIterations);

			services
				.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
				.AddJwtBearer(options =>
				{
					options.MapInboundClaims = false;
					options.TokenValidationParameters = new TokenValidationParameters
					{
						ValidIssuer = jwtOptions.Issuer,
						ValidAudience = jwtOptions.Audience,
						IssuerSigningKey = JwtTokenService.CreateSigningKey(jwtOptions.SigningKey),
						ValidAlgorithms = [JwtTokenService.Algorithm],
						ClockSkew = TokenClockSkew,
						NameClaimType = JwtRegisteredClaimNames.Name
					};
					options.Events = new JwtBearerEvents { OnChallenge = WriteUnauthorizedAsync };
				});

			services.AddAuthorization();
			return services;
		}

		public static IServiceCollection AddCorsPolicy(this IServiceCollection services, IConfiguration configuration)
		{
			var allowedOrigins = configuration.GetSection(CorsSectionName).Get<string[]>() ?? [];
			services.AddCors(options => options.AddPolicy(CorsPolicyName, policy => policy
				.WithOrigins(allowedOrigins)
				.WithHeaders("Authorization", "Content-Type")
				.WithExposedHeaders("Content-Disposition", "Location")
				.AllowAnyMethod()));
			return services;
		}

		public static IServiceCollection AddAnalysisComponents(this IServiceCollection services)
		{
			services.AddMemoryCache(options => options.SizeLimit = AnalysisCacheSizeLimit);

			services.AddSingleton<IBpmnGraphParser, BpmnGraphParser>();
			services.AddSingleton<IProcessStructureAnalyzer, ProcessStructureAnalyzer>();
			services.AddSingleton<IDiagramValidator, DiagramValidator>();
			services.AddSingleton<IScenarioIndexer, ScenarioIndexer>();
			services.AddSingleton<ICriticalPathCalculator, CriticalPathCalculator>();
			services.AddSingleton<IScenarioBuilder, ScenarioBuilder>();
			services.AddSingleton<IResourceLimitCalculator, ResourceLimitCalculator>();
			services.AddSingleton<IDependencyMatrixBuilder, DependencyMatrixBuilder>();
			services.AddSingleton<IProcessOptimizer, ProcessOptimizer>();
			services.AddSingleton<IDiagramAnalyzer, DiagramAnalyzer>();
			services.AddSingleton<IDiagramFactory, DiagramFactory>();
			services.AddSingleton<IProcessJsonConverter, ProcessJsonConverter>();
			return services;
		}

		public static IServiceCollection AddLocalServices(this IServiceCollection services)
		{
			services.AddHttpContextAccessor();
			services.AddSingleton(TimeProvider.System);
			services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
			services.AddSingleton<ITokenService, JwtTokenService>();
			services.AddScoped<ICurrentUserService, CurrentUserService>();

			services.AddScoped<IUserRepository, UserRepository>();
			services.AddScoped<IProjectRepository, ProjectRepository>();
			services.AddScoped<IDiagramRepository, DiagramRepository>();
			services.AddScoped<IUnitOfWork, UnitOfWork>();

			services.AddScoped<IProjectAccessGuard, ProjectAccessGuard>();
			services.AddScoped<IDiagramResolver, DiagramResolver>();
			services.AddScoped<IScenarioCatalog, ScenarioCatalog>();

			services.AddScoped<IAuthService, AuthService>();
			services.AddScoped<IProjectService, ProjectService>();
			services.AddScoped<IDiagramService, DiagramService>();
			services.AddScoped<IScenarioService, ScenarioService>();
			services.AddScoped<IOptimizationService, OptimizationService>();
			return services;
		}

		private static OpenApiSecurityScheme BearerSecurityScheme => new()
		{
			Name = "Authorization",
			Type = SecuritySchemeType.Http,
			Scheme = "bearer",
			BearerFormat = "JWT",
			In = ParameterLocation.Header,
			Description = "Paste the accessToken returned by POST /api/auth/login."
		};

		private static void EnsureSigningKey(string signingKey)
		{
			if (Encoding.UTF8.GetByteCount(signingKey) < JwtOptions.MinimumSigningKeyBytes)
			{
				throw new InvalidOperationException($"Jwt:SigningKey must be at least {JwtOptions.MinimumSigningKeyBytes} bytes long.");
			}
		}

		private static async Task WriteUnauthorizedAsync(JwtBearerChallengeContext context)
		{
			context.HandleResponse();
			context.Response.StatusCode = StatusCodes.Status401Unauthorized;
			context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
			await context.Response.WriteAsJsonAsync(ApiResponseFactory.Error(StatusCodes.Status401Unauthorized, ErrorMessages.AuthenticationRequired));
		}
	}
}
