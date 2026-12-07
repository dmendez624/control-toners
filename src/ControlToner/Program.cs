using ControlToner.Components;
using ControlToner.Data;
using ControlToner.Data.Seed;
using ControlToner.Services;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using MudBlazor.Services;

var builder = WebApplication.CreateBuilder(args);

// Sirve los assets de paquetes (MudBlazor) también al ejecutar desde bin/ fuera de Development.
// En la versión publicada no hace nada: los archivos ya están en wwwroot.
builder.WebHost.UseStaticWebAssets();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddDbContextFactory<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("ControlToner")));

builder.Services.AddMudServices(c =>
{
    c.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomCenter;
    c.SnackbarConfiguration.ShowCloseIcon = false;
    c.SnackbarConfiguration.RequireInteraction = false; // sin esto, los avisos con botón (ej. Deshacer) nunca se cierran
    c.SnackbarConfiguration.VisibleStateDuration = 2600;
    c.SnackbarConfiguration.ShowTransitionDuration = 180;
    c.SnackbarConfiguration.HideTransitionDuration = 180;
    c.SnackbarConfiguration.SnackbarVariant = Variant.Filled;
    c.SnackbarConfiguration.MaxDisplayedSnackbars = 3;
});

builder.Services.AddSingleton<EventosInventario>();
builder.Services.AddScoped<InventarioService>();
builder.Services.AddScoped<MovimientoService>();
builder.Services.AddScoped<ConteoService>();
builder.Services.AddScoped<CatalogoService>();
builder.Services.AddScoped<ReporteService>();
builder.Services.AddScoped<PedidoService>();

var app = builder.Build();

// Crea/actualiza la base de datos con las migraciones pendientes.
using (var scope = app.Services.CreateScope())
{
    var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
    await db.Database.MigrateAsync();
}

// Importación inicial: dotnet run -- --importar [--si]
if (args.Contains("--importar"))
{
    var dbf = app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
    var ruta = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "seed.json");
    return await ImportadorSeed.EjecutarAsync(dbf, ruta, confirmado: args.Contains("--si"));
}

// Ruta base: en el servidor la app vive en /toner (http://fafidess-cloud.iso.com.gt/toner). IIS ya entrega la ruta
// base de la aplicación, pero se configura también aquí ("PathBase" en appsettings.Production.json) para que funcione
// igual detrás de cualquier proxy. En local no se configura y la app sigue en la raíz (http://localhost:5171/).
// Debe ir antes de UseRouting: por eso UseRouting se llama explícito.
var rutaBase = app.Configuration["PathBase"];
if (!string.IsNullOrWhiteSpace(rutaBase) && rutaBase != "/")
{
    app.UsePathBase("/" + rutaBase.Trim('/'));
}
app.UseRouting();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();
return 0;
