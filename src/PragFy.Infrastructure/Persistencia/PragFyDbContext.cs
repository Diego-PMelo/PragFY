using System.Linq.Expressions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PragFy.Domain.Categorias;
using PragFy.Domain.Diagnosticos;
using PragFy.Domain.IA;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;
using PragFy.Domain.Push;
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
    public DbSet<CredencialPluggy> CredenciaisPluggy => Set<CredencialPluggy>();
    public DbSet<Conexao> Conexoes => Set<Conexao>();
    public DbSet<Conta> Contas => Set<Conta>();
    public DbSet<Transacao> Transacoes => Set<Transacao>();
    public DbSet<RegraCategoria> RegrasCategoria => Set<RegraCategoria>();
    public DbSet<CategoriaDoUsuario> CategoriasDoUsuario => Set<CategoriaDoUsuario>();
    public DbSet<RegraNatureza> RegrasNatureza => Set<RegraNatureza>();
    public DbSet<Divida> Dividas => Set<Divida>();
    public DbSet<Investimento> Investimentos => Set<Investimento>();
    public DbSet<Notificacao> Notificacoes => Set<Notificacao>();
    public DbSet<PreferenciasPlano> PreferenciasPlano => Set<PreferenciasPlano>();
    public DbSet<LeituraIA> LeiturasIA => Set<LeituraIA>();
    public DbSet<EconomiaSugerida> EconomiasSugeridas => Set<EconomiaSugerida>();
    public DbSet<AnaliseMensal> AnalisesMensais => Set<AnaliseMensal>();
    public DbSet<UsoIA> UsosIA => Set<UsoIA>();
    public DbSet<LoteAnalises> LotesAnalises => Set<LoteAnalises>();
    public DbSet<Dispositivo> Dispositivos => Set<Dispositivo>();

    protected override void ConfigureConventions(ModelConfigurationBuilder convencoes)
    {
        // Dinheiro em centavos exatos (a taxa de juros da dívida tem precisão própria)
        convencoes.Properties<decimal>().HavePrecision(14, 2);
        // Enums gravados pelo nome
        convencoes.Properties<Direcao>().HaveConversion<string>().HaveMaxLength(10);
        convencoes.Properties<NaturezaDoGrupo>().HaveConversion<string>().HaveMaxLength(10);
        convencoes.Properties<Dificuldade>().HaveConversion<string>().HaveMaxLength(10);
        convencoes.Properties<OrigemCategoria>().HaveConversion<string>().HaveMaxLength(12);
        convencoes.Properties<TipoMovimento>().HaveConversion<string>().HaveMaxLength(15);
        convencoes.Properties<TipoConta>().HaveConversion<string>().HaveMaxLength(20);
        convencoes.Properties<TipoDivida>().HaveConversion<string>().HaveMaxLength(20);
        convencoes.Properties<EstrategiaQuitacao>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Identity com nomes em português
        modelBuilder.Entity<Usuario>(e =>
        {
            e.ToTable("usuarios");
            e.Property(u => u.Nome).HasMaxLength(120);
            // As contas que já existem ficam com as duas preferências ligadas (sentinela true: um false é sempre gravado)
            e.Property(u => u.IaAtivada).HasDefaultValue(true).HasSentinel(true);
            e.Property(u => u.NotificacoesAtivadas).HasDefaultValue(true).HasSentinel(true);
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
            e.Property(g => g.Id).HasMaxLength(40);
            e.Property(g => g.Nome).HasMaxLength(80);
            e.Property(g => g.Descricao).HasMaxLength(200);
            e.Property(g => g.Cor).HasMaxLength(7);
            e.HasData(CatalogoCategorias.Grupos);
        });

        modelBuilder.Entity<Categoria>(e =>
        {
            e.ToTable("categorias");
            e.Property(c => c.Id).HasMaxLength(40);
            e.Property(c => c.Nome).HasMaxLength(80);
            e.Property(c => c.GrupoId).HasMaxLength(40);
            e.Property(c => c.Cor).HasMaxLength(7);
            e.Property(c => c.Icone).HasMaxLength(40);
            e.Ignore(c => c.Extra);
            e.Ignore(c => c.ForaDoPlano);
            e.HasOne<Grupo>().WithMany().HasForeignKey(c => c.GrupoId).OnDelete(DeleteBehavior.Restrict);
            e.HasData(CatalogoCategorias.Categorias);
        });

        modelBuilder.Entity<Diagnostico>(e =>
        {
            e.DaConta("diagnosticos");
            e.HasIndex(d => d.UsuarioId).IsUnique();   // um diagnóstico por usuário
            foreach (var campo in new[] { nameof(Diagnostico.Vinculo), nameof(Diagnostico.Dependentes), nameof(Diagnostico.GastoGrande),
                                          nameof(Diagnostico.OutraDivida), nameof(Diagnostico.Investe), nameof(Diagnostico.ReacaoQueda),
                                          nameof(Diagnostico.Experiencia) })
                e.Property(campo).HasMaxLength(20);
        });

        ConfigurarOpenFinance(modelBuilder);

        ConfigurarIA(modelBuilder);

        modelBuilder.Entity<PreferenciasPlano>(e =>
        {
            e.DaConta("preferencias_plano");
            e.HasIndex(p => p.UsuarioId).IsUnique();
        });

        modelBuilder.Entity<Dispositivo>(e =>
        {
            e.DaConta("dispositivos");
            e.HasIndex(d => d.Token).IsUnique();
            e.HasIndex(d => d.UsuarioId);
            e.Property(d => d.Token).HasMaxLength(Dispositivo.TamanhoMaximoToken);
            e.Property(d => d.Plataforma).HasMaxLength(Dispositivo.TamanhoMaximoPlataforma);
        });

        AplicarFiltroPorUsuario(modelBuilder);
        NomesEmSnakeCase.Aplicar(modelBuilder);
    }

    private static void ConfigurarIA(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LeituraIA>(e =>
        {
            e.DaConta("leituras_ia");
            e.HasIndex(x => x.UsuarioId).IsUnique();
        });

        modelBuilder.Entity<EconomiaSugerida>(e =>
        {
            e.DaConta("economias_sugeridas");
            e.HasIndex(x => new { x.UsuarioId, x.CategoriaId }).IsUnique();
            // Sem chave estrangeira para categorias: a categoria pode ser uma criada pelo usuário (u.<grupo>.<id>), que fica em outra tabela
            e.Property(x => x.CategoriaId).HasMaxLength(40);
            e.Property(x => x.Titulo).HasMaxLength(80);
            e.Property(x => x.Detalhe).HasMaxLength(400);
        });

        modelBuilder.Entity<AnaliseMensal>(e =>
        {
            e.DaConta("analises_mensais");
            e.HasIndex(x => new { x.UsuarioId, x.Mes }).IsUnique();
            e.Property(x => x.Mes).HasMaxLength(7);
            e.Property(x => x.Titulo).HasMaxLength(120);
            e.Property(x => x.Texto).HasMaxLength(1500);
            e.Property(x => x.ProximoMes).HasMaxLength(300);
        });

        modelBuilder.Entity<UsoIA>(e =>
        {
            e.DaConta("uso_ia");
            e.HasIndex(x => new { x.UsuarioId, x.CriadoEm });
            e.Property(x => x.Tarefa).HasMaxLength(30);
            e.Property(x => x.Modelo).HasMaxLength(60);
        });

        modelBuilder.Entity<LoteAnalises>(e =>
        {
            e.ToTable("lotes_analises");
            e.HasIndex(x => x.LoteIdExterno).IsUnique();
            e.Property(x => x.LoteIdExterno).HasMaxLength(100);
            e.Property(x => x.Mes).HasMaxLength(7);
        });
    }

    private static void ConfigurarOpenFinance(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CredencialPluggy>(e =>
        {
            e.DaConta("credenciais_pluggy");
            e.HasIndex(c => c.UsuarioId).IsUnique();   // uma credencial por conta
            e.Property(c => c.ClientId).HasMaxLength(100);
        });

        modelBuilder.Entity<Conexao>(e =>
        {
            e.DaConta("conexoes");
            e.HasIndex(c => c.ItemId).IsUnique();   // um item da Pluggy pertence a uma conta só, no sistema inteiro
            e.HasIndex(c => c.UsuarioId);
            e.Property(c => c.ItemId).HasMaxLength(64);
            e.Property(c => c.Origem).HasMaxLength(20);
            e.Property(c => c.Banco).HasMaxLength(120);
            e.Property(c => c.CorBanco).HasMaxLength(16);
            e.Property(c => c.Status).HasMaxLength(40);
            e.Property(c => c.StatusExecucao).HasMaxLength(40);
            e.Property(c => c.ErroSincronizacao).HasMaxLength(500);
        });

        modelBuilder.Entity<Conta>(e =>
        {
            e.ToTable("contas");
            e.HasIndex(c => new { c.ConexaoId, c.IdExterno }).IsUnique();
            e.HasIndex(c => c.UsuarioId);
            e.HasOne<Conexao>().WithMany().HasForeignKey(c => c.ConexaoId).OnDelete(DeleteBehavior.Cascade);
            e.Property(c => c.IdExterno).HasMaxLength(64);
            e.Property(c => c.Nome).HasMaxLength(120);
            e.Property(c => c.Numero).HasMaxLength(40);
        });

        modelBuilder.Entity<Transacao>(e =>
        {
            e.ToTable("transacoes");
            e.HasIndex(t => new { t.ContaId, t.IdExterno }).IsUnique();
            e.HasIndex(t => new { t.UsuarioId, t.Data });
            e.HasIndex(t => new { t.UsuarioId, t.ChaveDescricao });
            e.HasOne<Conta>().WithMany().HasForeignKey(t => t.ContaId).OnDelete(DeleteBehavior.Cascade);
            // Sem chave estrangeira para categorias: a categoria pode ser uma criada pelo usuário (u.<grupo>.<id>), que fica em outra tabela
            e.Property(t => t.IdExterno).HasMaxLength(64);
            e.Property(t => t.Descricao).HasMaxLength(300);
            e.Property(t => t.DescricaoOriginal).HasMaxLength(300);
            e.Property(t => t.ChaveDescricao).HasMaxLength(300);
            e.Property(t => t.CategoriaAgregador).HasMaxLength(120);
            e.Property(t => t.CategoriaAgregadorId).HasMaxLength(20);
            e.Property(t => t.CategoriaId).HasMaxLength(40);
            e.Property(t => t.SugestaoCategoriaId).HasMaxLength(40);
            e.Property(t => t.SugestaoPorque).HasMaxLength(200);
            e.Property(t => t.MeioDePagamento).HasMaxLength(20);
            e.Property(t => t.Contraparte).HasMaxLength(160);
            e.Property(t => t.NoCartao).HasDefaultValue(false);
            e.Ignore(t => t.Pendente);
            e.Ignore(t => t.Meio);
            e.Ignore(t => t.ContraparteParaExibir);
            e.Ignore(t => t.ChaveContraparte);
            e.Ignore(t => t.Servico);
        });

        modelBuilder.Entity<CategoriaDoUsuario>(e =>
        {
            e.DaConta("categorias_do_usuario");
            e.HasIndex(c => new { c.UsuarioId, c.GrupoId });
            e.Property(c => c.Id).HasMaxLength(40);
            e.Property(c => c.Nome).HasMaxLength(CategoriaDoUsuario.NomeMaximo);
            e.Property(c => c.GrupoId).HasMaxLength(40);
            e.Property(c => c.Cor).HasMaxLength(7);
            e.Property(c => c.Icone).HasMaxLength(48);
        });

        modelBuilder.Entity<RegraCategoria>(e =>
        {
            e.DaConta("regras_categoria");
            e.HasIndex(r => new { r.UsuarioId, r.ChaveDescricao, r.Direcao }).IsUnique();
            // Sem chave estrangeira para categorias: a categoria pode ser uma criada pelo usuário (u.<grupo>.<id>), que fica em outra tabela
            e.Property(r => r.ChaveDescricao).HasMaxLength(300);
            e.Property(r => r.CategoriaId).HasMaxLength(40);
        });

        modelBuilder.Entity<RegraNatureza>(e =>
        {
            e.DaConta("regras_natureza");
            e.HasIndex(r => new { r.UsuarioId, r.ChaveGrupo, r.Direcao }).IsUnique();
            e.Property(r => r.ChaveGrupo).HasMaxLength(300);
        });

        modelBuilder.Entity<Divida>(e =>
        {
            e.ToTable("dividas");
            e.HasIndex(d => new { d.ConexaoId, d.IdExterno }).IsUnique();
            e.HasIndex(d => d.UsuarioId);
            e.HasOne<Conexao>().WithMany().HasForeignKey(d => d.ConexaoId).OnDelete(DeleteBehavior.Cascade);
            e.Property(d => d.IdExterno).HasMaxLength(100);
            e.Property(d => d.Nome).HasMaxLength(160);
            e.Property(d => d.TaxaMensal).HasPrecision(9, 6);
        });

        modelBuilder.Entity<Investimento>(e =>
        {
            e.ToTable("investimentos");
            e.HasIndex(i => new { i.ConexaoId, i.IdExterno }).IsUnique();
            e.HasIndex(i => i.UsuarioId);
            e.HasOne<Conexao>().WithMany().HasForeignKey(i => i.ConexaoId).OnDelete(DeleteBehavior.Cascade);
            e.Property(i => i.IdExterno).HasMaxLength(100);
            e.Property(i => i.Nome).HasMaxLength(160);
            e.Property(i => i.Tipo).HasMaxLength(30);
            e.Property(i => i.Subtipo).HasMaxLength(30);
        });

        modelBuilder.Entity<Notificacao>(e =>
        {
            e.DaConta("notificacoes");
            e.HasIndex(n => new { n.UsuarioId, n.LidaEm });
            e.HasIndex(n => n.PushEnviadoEm).HasFilter("push_enviado_em IS NULL");   // o job de push só lê as pendentes
            e.Property(n => n.Tipo).HasMaxLength(30);
            e.Property(n => n.Titulo).HasMaxLength(120);
            e.Property(n => n.Texto).HasMaxLength(300);
            e.Property(n => n.Link).HasMaxLength(120);
        });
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

file static class ConfiguracaoDasTabelas
{
    /// <summary>Tabela de dados de uma conta: apagar a conta apaga as linhas dela.</summary>
    public static void DaConta<T>(this EntityTypeBuilder<T> e, string tabela) where T : class, IDadoDoUsuario
    {
        e.ToTable(tabela);
        e.HasOne<Usuario>().WithMany().HasForeignKey(nameof(IDadoDoUsuario.UsuarioId)).OnDelete(DeleteBehavior.Cascade);
    }
}
