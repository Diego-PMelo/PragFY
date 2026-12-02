using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Categorias;

namespace PragFy.Infrastructure.Persistencia;

public sealed class PragFyDbContext(DbContextOptions<PragFyDbContext> options) : DbContext(options)
{
    public DbSet<Grupo> Grupos => Set<Grupo>();
    public DbSet<Categoria> Categorias => Set<Categoria>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Grupo>(e =>
        {
            e.ToTable("grupos");
            e.HasKey(g => g.Id);
            e.Property(g => g.Id).HasMaxLength(40);
            e.Property(g => g.Nome).HasMaxLength(80);
            e.Property(g => g.Descricao).HasMaxLength(200);
            e.Property(g => g.Cor).HasMaxLength(7);
            e.HasData(CatalogoCategorias.Grupos);
        });

        modelBuilder.Entity<Categoria>(e =>
        {
            e.ToTable("categorias");
            e.HasKey(c => c.Id);
            e.Property(c => c.Id).HasMaxLength(40);
            e.Property(c => c.Nome).HasMaxLength(80);
            e.Property(c => c.Tipo).HasConversion<string>().HasMaxLength(10);
            e.Property(c => c.GrupoId).HasMaxLength(40);
            e.Property(c => c.Cor).HasMaxLength(7);
            e.Property(c => c.Icone).HasMaxLength(40);
            e.HasOne<Grupo>().WithMany().HasForeignKey(c => c.GrupoId).OnDelete(DeleteBehavior.Restrict);
            e.HasData(CatalogoCategorias.Categorias);
        });

        NomesEmSnakeCase.Aplicar(modelBuilder);
    }
}
