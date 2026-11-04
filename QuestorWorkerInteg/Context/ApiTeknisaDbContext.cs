using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using QuestorWorkerInteg.Models;

namespace QuestorWorkerInteg.Context;

public partial class ApiTeknisaDbContext : DbContext
{
    public ApiTeknisaDbContext(DbContextOptions<ApiTeknisaDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AppGUsuario> AppGUsuarios { get; set; }

    public virtual DbSet<AppQContaContabil> AppQContaContabils { get; set; }

    public virtual DbSet<AppQContaContabilMapeamento> AppQContaContabilMapeamentos { get; set; }

    public virtual DbSet<AppTLancamentoContabil> AppTLancamentoContabils { get; set; }

    public virtual DbSet<AppTRateio> AppTRateios { get; set; }

    public virtual DbSet<AppVCentroCusto> AppVCentroCustos { get; set; }

    public virtual DbSet<AppVCliente> AppVClientes { get; set; }

    public virtual DbSet<AppVContaContabil> AppVContaContabils { get; set; }

    public virtual DbSet<AppVFilial> AppVFilials { get; set; }

    public virtual DbSet<AppVFornecedor> AppVFornecedors { get; set; }

    public virtual DbSet<AppVHistoricoPadrao> AppVHistoricoPadraos { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .UseCollation("utf8mb4_unicode_ci")
            .HasCharSet("utf8mb4");

        modelBuilder.Entity<AppGUsuario>(entity =>
        {
            entity.HasKey(e => e.CdUsuario).HasName("PRIMARY");

            entity.ToTable("APP_G_Usuarios");

            entity.HasIndex(e => e.Email, "EMAIL").IsUnique();

            entity.Property(e => e.CdUsuario)
                .ValueGeneratedNever()
                .HasColumnName("CD_USUARIO");
            entity.Property(e => e.DtCriacao)
                .HasDefaultValueSql("now()")
                .HasColumnType("datetime")
                .HasColumnName("DT_CRIACAO");
            entity.Property(e => e.DtUltAtualizacao)
                .HasColumnType("datetime")
                .HasColumnName("DT_ULT_ATUALIZACAO");
            entity.Property(e => e.Email)
                .HasMaxLength(100)
                .HasColumnName("EMAIL");
            entity.Property(e => e.Nome)
                .HasMaxLength(75)
                .HasColumnName("NOME");
            entity.Property(e => e.Senha)
                .HasMaxLength(200)
                .HasColumnName("SENHA");
            entity.Property(e => e.Status).HasColumnName("STATUS");
            entity.Property(e => e.UsrCriacao).HasColumnName("USR_CRIACAO");
            entity.Property(e => e.UsrUltAtualizacao).HasColumnName("USR_ULT_ATUALIZACAO");
        });

        modelBuilder.Entity<AppQContaContabil>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");
            entity.ToTable("APP_Q_Conta_Contabil");

            entity.HasIndex(e => e.Contactb, "IX_APP_Q_Conta_Contabil_Contactb");
            entity.HasIndex(e => e.ClassifConta, "IX_APP_Q_Conta_Contabil_ClassifConta");
            entity.HasIndex(e => new { e.CodigoEmpresa, e.Contactb }, "IX_APP_Q_Conta_Contabil_CodigoEmpresa_Contactb");
            entity.HasIndex(e => new { e.CodigoEmpresa, e.Contactb, e.ClassifConta }, "IX_APP_Q_Conta_Contabil_CodigoEmpresa_Contactb_ClassifConta");

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("Id");
            entity.Property(e => e.CodigoEmpresa)
                .IsRequired()
                .HasMaxLength(20)
                .HasColumnName("CodigoEmpresa");
            entity.Property(e => e.Contactb)
                .IsRequired()
                .HasMaxLength(20)
                .HasColumnName("Contactb");
            entity.Property(e => e.TipoConta)
                .HasMaxLength(10)
                .HasColumnName("TipoConta");
            entity.Property(e => e.ClassifConta)
                .HasMaxLength(60)
                .HasColumnName("ClassifConta");
            entity.Property(e => e.DescrConta)
                .HasMaxLength(60)
                .HasColumnName("DescrConta");
            entity.Property(e => e.ApelidoConta)
                .HasMaxLength(60)
                .HasColumnName("ApelidoConta");
            entity.Property(e => e.ContaImob)
                .HasMaxLength(60)
                .HasColumnName("ContaImob");
            entity.Property(e => e.TipoControleContabil)
                .HasMaxLength(60)
                .HasColumnName("TipoControleContabil");
            entity.Property(e => e.DescrContaAux)
                .HasMaxLength(500)
                .HasColumnName("DescrContaAux");
            entity.Property(e => e.TipoContaAux)
                .HasMaxLength(60)
                .HasColumnName("TipoContaAux");
            entity.Property(e => e.InscrFederal)
                .HasMaxLength(60)
                .HasColumnName("InscrFederal");
            entity.Property(e => e.DescrContaCliFor)
                .HasMaxLength(60)
                .HasColumnName("DescrContaCliFor");
            entity.Property(e => e.DataCriacao)
                .HasColumnType("datetime")
                .HasColumnName("DataCriacao");
            entity.Property(e => e.DataAtualizacao)
                .HasColumnType("datetime")
                .HasColumnName("DataAtualizacao");
        });

        modelBuilder.Entity<AppQContaContabilMapeamento>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");
            entity.ToTable("APP_Q_Conta_Contabil_Mapeamento");

            entity.HasIndex(e => e.CdContCtblTeknisa, "IX_APP_Q_Conta_Contabil_Mapeamento_CdContCtblTeknisa")
                .IsUnique();

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd()
                .HasColumnName("Id");
            entity.Property(e => e.CdContCtblTeknisa)
                .IsRequired()
                .HasMaxLength(14)
                .HasColumnName("CdContCtblTeknisa");
            entity.Property(e => e.ContactbQuestor)
                .IsRequired()
                .HasMaxLength(20)
                .HasColumnName("ContactbQuestor");
        });

        modelBuilder.Entity<AppTLancamentoContabil>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("APP_T_Lancamento_Contabil");

            entity.HasIndex(e => e.DtEntrSaid, "APPLancCont_idx_dt");

            entity.HasIndex(e => e.HashChave, "APPLancCont_uq_hash").IsUnique();

            entity.Property(e => e.CdCliente)
                .HasMaxLength(30)
                .HasColumnName("CD_CLIENTE");
            entity.Property(e => e.CdContCtbl)
                .HasMaxLength(14)
                .HasColumnName("CD_CONT_CTBL");
            entity.Property(e => e.CdDocuCont)
                .HasMaxLength(10)
                .HasColumnName("CD_DOCU_CONT");
            entity.Property(e => e.CdEmpresa)
                .HasMaxLength(2)
                .HasColumnName("CD_EMPRESA");
            entity.Property(e => e.CdFilial)
                .HasMaxLength(4)
                .HasColumnName("CD_FILIAL");
            entity.Property(e => e.CdForneced)
                .HasMaxLength(30)
                .HasColumnName("CD_FORNECED");
            entity.Property(e => e.CdHistPadr)
                .HasMaxLength(4)
                .HasColumnName("CD_HIST_PADR");
            entity.Property(e => e.DsHistLanc)
                .HasMaxLength(255)
                .HasColumnName("DS_HIST_LANC");
            entity.Property(e => e.DtEntrSaid).HasColumnName("DT_ENTR_SAID");
            entity.Property(e => e.DtExcQuestor)
                .HasColumnType("datetime")
                .HasColumnName("DT_EXC_QUESTOR");
            entity.Property(e => e.DtExcTeknisa)
                .HasColumnType("datetime")
                .HasColumnName("DT_EXC_TEKNISA");
            entity.Property(e => e.DtIntQuestor)
                .HasColumnType("datetime")
                .HasColumnName("DT_INT_QUESTOR");
            entity.Property(e => e.DtLancCont).HasColumnName("DT_LANC_CONT");
            entity.Property(e => e.DtSync)
                .HasColumnType("datetime")
                .HasColumnName("DT_SYNC");
            entity.Property(e => e.ExcQuestor)
                .HasDefaultValueSql("'0'")
                .HasColumnName("EXC_QUESTOR");
            entity.Property(e => e.ExcTeknisa)
                .HasDefaultValueSql("'0'")
                .HasColumnName("EXC_TEKNISA");
            entity.Property(e => e.HashChave)
                .IsFixedLength()
                .HasColumnName("HASH_CHAVE");
            entity.Property(e => e.IdQuestor)
                .HasMaxLength(255)
                .HasColumnName("ID_QUESTOR");
            entity.Property(e => e.IdTipoLanc)
                .HasMaxLength(1)
                .IsFixedLength()
                .HasColumnName("ID_TIPO_LANC");
            entity.Property(e => e.IntQuestor)
                .HasDefaultValueSql("'0'")
                .HasColumnName("INT_QUESTOR");
            entity.Property(e => e.NrInsJurNf)
                .HasMaxLength(30)
                .HasColumnName("NR_INS_JUR_NF");
            entity.Property(e => e.NrLancCont)
                .HasMaxLength(12)
                .HasColumnName("NR_LANC_CONT");
            entity.Property(e => e.NrOrg).HasColumnName("NR_ORG");
            entity.Property(e => e.NrSeqLanc)
                .HasMaxLength(5)
                .HasColumnName("NR_SEQ_LANC");
            entity.Property(e => e.VlLancamento)
                .HasPrecision(30, 10)
                .HasColumnName("VL_LANCAMENTO");
        });

        modelBuilder.Entity<AppTRateio>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("APP_T_Rateio");

            entity.Property(e => e.CdCentCusto)
                .HasMaxLength(4)
                .HasColumnName("CD_CENT_CUSTO");
            entity.Property(e => e.CdFilial)
                .HasMaxLength(4)
                .HasColumnName("CD_FILIAL");
            entity.Property(e => e.ContaCredito)
                .HasMaxLength(14)
                .HasColumnName("CONTA_CREDITO");
            entity.Property(e => e.ContaDebico)
                .HasMaxLength(14)
                .HasColumnName("CONTA_DEBICO");
            entity.Property(e => e.IdTipoLanc)
                .HasMaxLength(1)
                .IsFixedLength()
                .HasColumnName("ID_TIPO_LANC");
            entity.Property(e => e.NrLancCont)
                .HasMaxLength(12)
                .HasColumnName("NR_LANC_CONT");
            entity.Property(e => e.VlRateio)
                .HasPrecision(30, 10)
                .HasColumnName("VL_RATEIO");
        });

        modelBuilder.Entity<AppVCentroCusto>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("app_v_centro_custo");

            entity.Property(e => e.CdCentCust)
                .HasMaxLength(4)
                .HasColumnName("CD_CENT_CUST");
            entity.Property(e => e.NmCentCust)
                .HasMaxLength(255)
                .HasColumnName("NM_CENT_CUST");
            entity.Property(e => e.Status).HasColumnName("STATUS");
        });

        modelBuilder.Entity<AppVCliente>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("app_v_cliente");

            entity.Property(e => e.CdCliente)
                .HasMaxLength(20)
                .HasColumnName("CD_CLIENTE");
            entity.Property(e => e.NmRazSocClie)
                .HasMaxLength(255)
                .HasColumnName("NM_RAZ_SOC_CLIE");
            entity.Property(e => e.NrInsJurClie)
                .HasMaxLength(20)
                .HasColumnName("NR_INS_JUR_CLIE");
        });

        modelBuilder.Entity<AppVContaContabil>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("app_v_conta_contabil");

            entity.Property(e => e.CdContCtbl)
                .HasMaxLength(20)
                .HasColumnName("CD_CONT_CTBL");
            entity.Property(e => e.NmContCtbl)
                .HasMaxLength(255)
                .HasColumnName("NM_CONT_CTBL");
            entity.Property(e => e.Status).HasColumnName("STATUS");
        });

        modelBuilder.Entity<AppVFilial>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("app_v_filial");

            entity.Property(e => e.CdFilial)
                .HasMaxLength(4)
                .HasColumnName("CD_FILIAL");
            entity.Property(e => e.NmFilial)
                .HasMaxLength(50)
                .HasColumnName("NM_FILIAL");
            entity.Property(e => e.NrCnpj)
                .HasMaxLength(20)
                .HasColumnName("NR_CNPJ");
        });

        modelBuilder.Entity<AppVFornecedor>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("app_v_fornecedor");

            entity.Property(e => e.CdForneced)
                .HasMaxLength(20)
                .HasColumnName("CD_FORNECED");
            entity.Property(e => e.NmRazSocForn)
                .HasMaxLength(255)
                .HasColumnName("NM_RAZ_SOC_FORN");
            entity.Property(e => e.NrInsJurForn)
                .HasMaxLength(20)
                .HasColumnName("NR_INS_JUR_FORN");
        });

        modelBuilder.Entity<AppVHistoricoPadrao>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("app_v_historico_padrao");

            entity.Property(e => e.CdHistPadr)
                .HasMaxLength(4)
                .HasColumnName("CD_HIST_PADR");
            entity.Property(e => e.DsHistPadr)
                .HasMaxLength(100)
                .HasColumnName("DS_HIST_PADR");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}

