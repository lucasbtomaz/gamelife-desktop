using gamelife_api.Models;
using gamelife_api.Models.Steam;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Context
{
    public class GameLifeDbContext : DbContext
    {
        public GameLifeDbContext(DbContextOptions<GameLifeDbContext> options) : base(options)
        {
        }

        public DbSet<Jogo> Jogos { get; set; }
        public DbSet<Canal> Canais { get; set; }
        public DbSet<PosseJogo> PossesJogos { get; set; }
        public DbSet<ItemListaDesejos> ItensListaDesejos { get; set; }
        public DbSet<MotivoDesejo> MotivosDesejos { get; set; }
        public DbSet<RegistroPreco> RegistrosPrecos { get; set; }
        public DbSet<RegistroJogo> RegistrosJogos { get; set; }
        public DbSet<PerfilLocal> PerfisLocais { get; set; }
        public DbSet<Colecao> Colecoes { get; set; }
        public DbSet<ColecaoJogo> ColecoesJogos { get; set; }
        public DbSet<Conquista> Conquistas { get; set; }
        public DbSet<AcompanhamentoJogo> AcompanhamentosJogos { get; set; }
        public DbSet<AssinaturaJogo> AssinaturasJogos { get; set; }

        public DbSet<MinhaAssinatura> MinhasAssinaturas { get; set; }
        public DbSet<ContaLoja> ContasLojas { get; set; }
        public DbSet<MeuDispositivo> MeusDispositivos { get; set; }

        public DbSet<ContaSteam> ContasSteam { get; set; }
        public DbSet<VinculoSteamJogo> VinculosSteamJogos { get; set; }
        public DbSet<DadosContaSteamJogo> DadosContasSteamJogos { get; set; }
        public DbSet<PendenciaVinculoSteam> PendenciasVinculoSteam { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<MinhaAssinatura>().HasIndex(item => item.Servico).IsUnique();
            modelBuilder.Entity<ContaLoja>().HasIndex(item => new { item.LojaCodigo, item.Apelido }).IsUnique();
            modelBuilder.Entity<MeuDispositivo>().HasIndex(item => item.DispositivoCodigo).IsUnique();

            ConfigurarSteam(modelBuilder);

            modelBuilder.Entity<ColecaoJogo>()
                .HasKey(item => new { item.ColecaoId, item.JogoId });

            modelBuilder.Entity<ColecaoJogo>()
                .HasOne(item => item.Colecao)
                .WithMany(colecao => colecao.Jogos)
                .HasForeignKey(item => item.ColecaoId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ColecaoJogo>()
                .HasOne(item => item.Jogo)
                .WithMany(jogo => jogo.Colecoes)
                .HasForeignKey(item => item.JogoId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Conquista>()
                .HasOne(item => item.Jogo)
                .WithMany()
                .HasForeignKey(item => item.JogoId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<AcompanhamentoJogo>()
                .HasIndex(item => new { item.JogoId, item.CanalId })
                .IsUnique();

            modelBuilder.Entity<PosseJogo>()
                .HasIndex(item => new { item.JogoId, item.CanalId })
                .IsUnique();

            modelBuilder.Entity<AssinaturaJogo>()
                .HasIndex(item => new { item.JogoId, item.Servico })
                .IsUnique();

            modelBuilder.Entity<AssinaturaJogo>()
                .HasOne(item => item.Jogo)
                .WithMany(jogo => jogo.Assinaturas)
                .HasForeignKey(item => item.JogoId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<AcompanhamentoJogo>()
                .HasOne(item => item.Jogo)
                .WithMany()
                .HasForeignKey(item => item.JogoId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AcompanhamentoJogo>()
                .HasOne(item => item.Canal)
                .WithMany()
                .HasForeignKey(item => item.CanalId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AcompanhamentoJogo>()
                .HasOne(item => item.PosseJogo)
                .WithMany()
                .HasForeignKey(item => item.PosseJogoId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        private static void ConfigurarSteam(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ContaSteam>().ToTable("ContasSteam");
            modelBuilder.Entity<ContaSteam>().HasIndex(item => item.SteamId).IsUnique();

            modelBuilder.Entity<VinculoSteamJogo>().ToTable("VinculosSteamJogos");
            modelBuilder.Entity<VinculoSteamJogo>().HasIndex(item => item.AppId).IsUnique();
            modelBuilder.Entity<VinculoSteamJogo>()
                .HasOne(item => item.Jogo)
                .WithMany()
                .HasForeignKey(item => item.JogoId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DadosContaSteamJogo>().ToTable("DadosContasSteamJogos");
            modelBuilder.Entity<DadosContaSteamJogo>()
                .HasIndex(item => new { item.ContaSteamId, item.AppId })
                .IsUnique();
            modelBuilder.Entity<DadosContaSteamJogo>()
                .HasOne(item => item.ContaSteam)
                .WithMany(conta => conta.Jogos)
                .HasForeignKey(item => item.ContaSteamId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PendenciaVinculoSteam>().ToTable("PendenciasVinculoSteam");
            modelBuilder.Entity<PendenciaVinculoSteam>()
                .HasIndex(item => new { item.AppId, item.Origem })
                .IsUnique();
            modelBuilder.Entity<PendenciaVinculoSteam>()
                .HasOne(item => item.JogoSugerido)
                .WithMany()
                .HasForeignKey(item => item.JogoSugeridoId)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
