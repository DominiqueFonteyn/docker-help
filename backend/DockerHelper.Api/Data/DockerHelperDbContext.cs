using Microsoft.EntityFrameworkCore;

namespace DockerHelper.Api.Data;

public sealed class DockerHelperDbContext(DbContextOptions<DockerHelperDbContext> options)
    : DbContext(options)
{
    public DbSet<DockerScript> DockerScripts => Set<DockerScript>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DockerScript>(entity =>
        {
            entity.ToTable("docker_scripts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(200);
            entity.Property(e => e.Content)
                .IsRequired();
            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();
        });
    }
}
