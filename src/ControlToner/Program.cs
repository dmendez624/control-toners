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

// http://servidor/toner (sin barra final) -> /toner/. Sin la barra, el navegador resuelve mal las rutas relativas.
// Se compara con la URL original (RawTarget) porque IIS puede entregar la ruta como "" o como "/".
app.Use(async (ctx, next) =>
{
    var pathBase = ctx.Request.PathBase;
    if (pathBase.HasValue && (HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method)))
    {
        var original = ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget ?? "";
        var ruta = original.Split('?', 2)[0];
        if (!ctx.Request.Path.HasValue || string.Equals(ruta, pathBase.Value, StringComparison.OrdinalIgnoreCase))
        {
            ctx.Response.Redirect(pathBase.Value + "/" + ctx.Request.QueryString);
            return;
        }
    }
    await next();
});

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
