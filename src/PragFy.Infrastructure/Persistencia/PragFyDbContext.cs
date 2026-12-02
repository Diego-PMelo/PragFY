using System.Linq.Expressions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Categorias;
using PragFy.Domain.Diagnosticos;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Identidade;

namespace PragFy.Infrastructure.Persistencia;

public sealed class PragFyDbContext(DbContextOptions<PragFyDbContext> options, IUsuarioAtual usuarioAtual)
    : IdentityDbContext<Usuario>(options), IDataProtectionKeyContext
{
    /// <summary>
    /// Usuário da requisição. As entidades <see cref="IDadoDoUsuario"/> são filtradas por ele:
    /// sem usuário logado, nenhuma linha dessas tabelas aparece.
    /// </summary>
    public string? UsuarioAtualId => usuarioAtual.Id;

    public DbSet<Grupo> Grupos => Set<Grupo>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Diagnostico> Diagnosticos => Set<Diagnostico>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Identity com nomes em português
        modelBuilder.Entity<Usuario>(e =>
        {
            e.ToTable("usuarios");
            e.Property(u => u.Nome).HasMaxLength(120);
        });
        modelBuilder.Entity<IdentityRole>().ToTable("papeis");
        modelBuilder.Entity<IdentityUserRole<string>>().ToTable("usuarios_papeis");
        modelBuilder.Entity<IdentityUserClaim<string>>().ToTable("usuarios_claims");
        modelBuilder.Entity<IdentityUserLogin<string>>().ToTable("usuarios_logins");
        modelBuilder.Entity<IdentityUserToken<string>>().ToTable("usuarios_tokens");
        modelBuilder.Entity<IdentityRoleClaim<string>>().ToTable("papeis_claims");
        modelBuilder.Entity<DataProtectionKey>().ToTable("chaves_protecao_dados");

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

        modelBuilder.Entity<Diagnostico>(e =>
        {
            e.ToTable("diagnosticos");
            e.HasKey(d => d.Id);
            e.HasIndex(d => d.UsuarioId).IsUnique();   // um diagnóstico por usuário
            e.HasOne<Usuario>().WithMany().HasForeignKey(d => d.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            foreach (var campo in new[] { nameof(Diagnostico.Vinculo), nameof(Diagnostico.Dependentes), nameof(Diagnostico.GastoGrande),
                                          nameof(Diagnostico.OutraDivida), nameof(Diagnostico.Investe), nameof(Diagnostico.ReacaoQueda),
                                          nameof(Diagnostico.Experiencia) })
                e.Property(campo).HasMaxLength(20);
            e.Property(d => d.RendaMensal).HasPrecision(14, 2);
            e.Property(d => d.CustoDeVidaMensal).HasPrecision(14, 2);
            e.Property(d => d.ReservaAtual).HasPrecision(14, 2);
        });

        AplicarFiltroPorUsuario(modelBuilder);
        NomesEmSnakeCase.Aplicar(modelBuilder);
    }

    /// <summary>Toda entidade <see cref="IDadoDoUsuario"/> só mostra as linhas do usuário logado.</summary>
    private void AplicarFiltroPorUsuario(ModelBuilder modelBuilder)
    {
        foreach (var tipo in modelBuilder.Model.GetEntityTypes().Select(t => t.ClrType).Where(typeof(IDadoDoUsuario).IsAssignableFrom))
        {
            var metodo = typeof(PragFyDbContext)
                .GetMethod(nameof(FiltroPorUsuario), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .MakeGenericMethod(tipo);
            modelBuilder.Entity(tipo).HasQueryFilter((LambdaExpression)metodo.Invoke(this, null)!);
        }
    }

    private Expression<Func<T, bool>> FiltroPorUsuario<T>() where T : IDadoDoUsuario =>
        e => UsuarioAtualId != null && e.UsuarioId == UsuarioAtualId;
}
