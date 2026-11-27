using Microsoft.EntityFrameworkCore;

namespace ControlToner.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Toner> Toners => Set<Toner>();
    public DbSet<Agencia> Agencias => Set<Agencia>();
    public DbSet<Movimiento> Movimientos => Set<Movimiento>();
    public DbSet<ConteoFisico> Conteos => Set<ConteoFisico>();
    public DbSet<ConteoDetalle> ConteoDetalles => Set<ConteoDetalle>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Toner>(e =>
        {
            e.ToTable("Toner");
            e.HasIndex(x => x.Codigo).IsUnique();
            e.Property(x => x.Color).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
        });

        b.Entity<Agencia>(e =>
        {
            e.ToTable("Agencia");
            e.HasIndex(x => x.Nombre).IsUnique();
        });

        b.Entity<Movimiento>(e =>
        {
            e.ToTable("Movimiento");
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.Fecha);
            e.HasIndex(x => new { x.TonerId, x.Fecha });
            e.HasOne(x => x.Toner).WithMany(t => t.Movimientos).HasForeignKey(x => x.TonerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Agencia).WithMany().HasForeignKey(x => x.AgenciaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Conteo).WithMany().HasForeignKey(x => x.ConteoId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.Efecto);
            e.ToTable(t => t.HasCheckConstraint("CK_Movimiento_Cantidad",
                "([Tipo] = 'Ajuste' AND [Cantidad] <> 0) OR ([Tipo] <> 'Ajuste' AND [Cantidad] > 0)"));
        });

        b.Entity<ConteoFisico>(e => e.ToTable("ConteoFisico"));

        b.Entity<ConteoDetalle>(e =>
        {
            e.ToTable("ConteoDetalle");
            e.HasOne(x => x.Conteo).WithMany(c => c.Detalles).HasForeignKey(x => x.ConteoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Toner).WithMany().HasForeignKey(x => x.TonerId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ConteoId, x.TonerId }).IsUnique();
            e.Ignore(x => x.Diferencia);
        });
    }
}
