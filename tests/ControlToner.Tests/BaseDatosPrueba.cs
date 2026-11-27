using ControlToner.Data;
using ControlToner.Data.Seed;
using Microsoft.EntityFrameworkCore;

namespace ControlToner.Tests;

/// <summary>
/// Base de datos de prueba en el mismo SQL Express (ControlToner_Pruebas). Se crea al inicio y se borra al final.
/// Cada prueba vuelve a cargar el seed para partir del mismo estado.
/// </summary>
public sealed class BaseDatosPrueba : IAsyncLifetime
{
    public const string Cadena = @"Server=.\SQLEXPRESS;Database=ControlToner_Pruebas;Trusted_Connection=True;TrustServerCertificate=True";

    public IDbContextFactory<AppDbContext> Fabrica { get; } = new FabricaPrueba();

    public static string RutaSeed
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ControlToner.slnx"))) dir = dir.Parent;
            return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("No se encontró la raíz del repo"),
                "src", "ControlToner", "Data", "Seed", "seed.json");
        }
    }

    public async Task InitializeAsync()
    {
        await using var db = Fabrica.CreateDbContext();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = Fabrica.CreateDbContext();
        await db.Database.EnsureDeletedAsync();
    }

    public async Task CargarSeedAsync()
    {
        var r = await ImportadorSeed.EjecutarAsync(Fabrica, RutaSeed, confirmado: true);
        Assert.Equal(0, r);
    }

    private sealed class FabricaPrueba : IDbContextFactory<AppDbContext>
    {
        private readonly DbContextOptions<AppDbContext> _opciones =
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cadena).Options;

        public AppDbContext CreateDbContext() => new(_opciones);
    }
}

[CollectionDefinition("bd")]
public class ColeccionBd : ICollectionFixture<BaseDatosPrueba>;
