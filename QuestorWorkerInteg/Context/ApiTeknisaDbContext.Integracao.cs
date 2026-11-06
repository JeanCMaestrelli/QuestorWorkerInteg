using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Models;

namespace QuestorWorkerInteg.Context;

public partial class ApiTeknisaDbContext
{
    public DbSet<IntegracaoLote> IntegracaoLotes => Set<IntegracaoLote>();
    public DbSet<IntegracaoItem> IntegracaoItens => Set<IntegracaoItem>();
    public DbSet<IntegracaoTentativa> IntegracaoTentativas => Set<IntegracaoTentativa>();

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IntegracaoLote>(e =>
        {
            e.ToTable("APP_Q_Integracao_Lote");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnType("bigint").ValueGeneratedOnAdd();
            e.Property(x => x.Tipo).HasMaxLength(20);
            e.Property(x => x.CodigoEmpresa).HasMaxLength(20);
            e.Property(x => x.Status).HasMaxLength(40);
            e.Property(x => x.ValidacaoJson).HasColumnType("longtext");
            e.Property(x => x.Erro).HasColumnType("longtext");
            e.HasIndex(x => new { x.CodigoEmpresa, x.Tipo, x.Finalizado, x.CriadoEm });
            e.HasMany(x => x.Itens).WithOne().HasForeignKey(x => x.LoteId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Tentativas).WithOne().HasForeignKey(x => x.LoteId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<IntegracaoItem>(e =>
        {
            e.ToTable("APP_Q_Integracao_Item");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnType("bigint").ValueGeneratedOnAdd();
            e.Property(x => x.LoteId).HasColumnType("bigint");
            e.Property(x => x.HashChave).HasMaxLength(64);
            e.Property(x => x.CdFilial).HasMaxLength(20);
            e.Property(x => x.NrLancCont).HasMaxLength(30);
            e.Property(x => x.IdQuestor).HasMaxLength(255);
            e.Property(x => x.Status).HasMaxLength(40);
            e.Property(x => x.Erro).HasColumnType("longtext");
            e.HasIndex(x => new { x.LoteId, x.HashChave }).IsUnique();
            e.HasIndex(x => x.HashChave);
        });
        modelBuilder.Entity<IntegracaoTentativa>(e =>
        {
            e.ToTable("APP_Q_Integracao_Tentativa");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnType("bigint").ValueGeneratedOnAdd();
            e.Property(x => x.LoteId).HasColumnType("bigint");
            e.Property(x => x.Etapa).HasMaxLength(30);
            e.Property(x => x.Status).HasMaxLength(40);
            e.Property(x => x.Requisicao).HasColumnType("longtext");
            e.Property(x => x.Resposta).HasColumnType("longtext");
            e.Property(x => x.Erro).HasColumnType("longtext");
            e.HasIndex(x => new { x.LoteId, x.Etapa }).IsUnique();
        });
    }
}
