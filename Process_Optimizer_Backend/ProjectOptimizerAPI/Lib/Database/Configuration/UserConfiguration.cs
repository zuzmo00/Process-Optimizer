using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProjectOptimizerLib.DTO;
using ProjectOptimizerLib.Model;

namespace ProjectOptimizerAPI.Lib.Database.Configuration
{
	public sealed class UserConfiguration : IEntityTypeConfiguration<User>
	{
		public void Configure(EntityTypeBuilder<User> builder)
		{
			builder.ToTable("Users");
			builder.HasKey(user => user.Id);
			builder.Property(user => user.DisplayName).IsRequired().HasMaxLength(FieldLimits.NameMaxLength);
			builder.Property(user => user.Email).IsRequired().HasMaxLength(FieldLimits.EmailMaxLength);
			builder.Property(user => user.PasswordHash).IsRequired().HasMaxLength(FieldLimits.PasswordHashMaxLength);
			builder.HasIndex(user => user.Email).IsUnique();
		}
	}
}
