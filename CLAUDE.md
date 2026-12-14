# Control de Tóner — FAFIDESS (Sistemas)

## Contexto
- Control de inventario de tóner/cartuchos/cintas del área de Sistemas de FAFIDESS:
  salidas por agencia, entradas por pedido, historial de movimientos, reporte mensual y pedido sugerido.
- Reemplaza el Excel mensual "CONTROL DE TONER MES X".
- Un solo usuario, **sin login**. **Vive en FAFIDESS-CLOUD**: app en IIS del **172.16.8.10** (aplicación `/toner`,
  http://fafidess-cloud.iso.com.gt/toner) y base en SQL Server 2022 del **172.16.8.20**; acceso restringido por IP a
  la central. La copia local (`.\SQLEXPRESS`, http://localhost:5171) queda solo para desarrollo y pruebas.
- Idioma: toda la UI, los mensajes y los commits van en **español**.

## Stack (todo gratuito)
- ASP.NET Core **Blazor Server** (.NET 10, SDK 10.0.404 instalado con winget)
- **SQL Server Express** local: `.\SQLEXPRESS`, autenticación de Windows, BD `ControlToner`
  - Cadena: `Server=.\SQLEXPRESS;Database=ControlToner;Trusted_Connection=True;TrustServerCertificate=True`
  - **EF Core** con migraciones (code-first). `dotnet-ef` como herramienta local (`dotnet tool restore`).
- **MudBlazor** para la UI (tema personalizado, ver Diseño)
- **ClosedXML** para exportar a Excel
- **PDFsharp-MigraDoc 6.2.4** para exportar el reporte mensual a PDF. **Fijado en 6.2.4 (última MIT)**: desde 6.5
  la licencia es AGPL y la librería exige una licencia válida en tiempo de ejecución. No actualizar.
  Fuente Segoe UI (Arial de respaldo) leída de C:\Windows\Fonts con un `IFontResolver` propio.

## Entorno
- Servicio `MSSQL$SQLEXPRESS` con inicio **Manual**: el .bat de arranque lo inicia si está detenido.
- Python no está instalado; los scripts auxiliares van en PowerShell o C#.

## Git
- Remoto: https://github.com/dmendez624/control-toners.git (rama `main`).
- Un commit por cada avance funcional, mensajes claros en español; **push después de cada commit**.
- **Los Excel nunca se suben** (`*.xlsx`, `*.xls` en .gitignore).

## Cómo se usa / comandos
- **Abrir la app**: acceso directo "Control de Tóner" del escritorio → `Control de Toner.bat`
  (inicia SQL Express si está detenido, publica en `publish/` la primera vez, levanta la app minimizada
  en http://localhost:5171 y abre el navegador; si ya está abierta solo abre el navegador).
  Tras cambiar código: `"Control de Toner.bat" actualizar` (cierra antes la ventana de la app).
  Re-crear el acceso directo: `powershell -ExecutionPolicy Bypass -File scripts\crear-acceso-directo.ps1`.
- Desarrollo: `dotnet run --project src/ControlToner` (perfil http, puerto 5171). La BD se migra sola al iniciar.
- Nueva migración: `dotnet ef migrations add <Nombre> --project src/ControlToner -o Data/Migrations`.
- Pruebas: `dotnet test` (usan la BD `ControlToner_Pruebas`, se crea y se borra sola).
- Re-importar datos iniciales (BORRA TODO): `dotnet run --project src/ControlToner -- --importar` (pide escribir SI).
  **⚠️ NO usar ya**: desde el 30/11/2026 la BD tiene movimientos reales. Correcciones de stock: editar/eliminar el
  movimiento equivocado en Movimientos o usar **Ajustar stock** (balanza en Stock).
- Respaldo: `sqlcmd -S .\SQLEXPRESS -E -Q "BACKUP DATABASE ControlToner TO DISK = N'ControlToner.bak' WITH COPY_ONLY, INIT"`
  (queda en `C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup\`).
- `CONTEXTO.md`: resumen completo del proyecto para el usuario (mantenerlo al día junto con este archivo).

## Estructura
- `src/ControlToner/Data`: entidades, `AppDbContext`, migraciones, `Seed/` (seed.json + importador).
- `src/ControlToner/Services`: Inventario (stock/alertas/consumo), Movimiento, Conteo (solo `AplicarAsync`, lo usa la
  importación; sin pantalla ni forma de eliminar), Catalogo, Reporte, Pedido.
  `EventosInventario` (singleton) avisa al menú para refrescar el contador de alertas.
- `src/ControlToner/Components`: `Layout/` (MainLayout, Tema), `Pages/` (una por pantalla), `Shared/` (PageHeader,
  Stepper, ColorDot, EstadoPill, diálogos, `Ui` con helpers de formato y descarga).
- `wwwroot/app.css`: tokens de diseño (claro/oscuro) y ajustes sobre MudBlazor. `wwwroot/js/app.js`: descarga y tema.
- Se usa `IDbContextFactory` (recomendado en Blazor Server), nunca un DbContext inyectado directo.

## Modelo de datos (aprobado)
- `Toner`: Codigo (único, ej. W1510A), Modelo (151A), Marca, Color, Tipo (Tóner/Cartucho/Cinta),
  **Nombre** (MAYÚSCULAS, el que sale en la columna SUMINISTRO del reporte mensual; añadido al modelo aprobado),
  ImpresorasCompatibles (texto), DescripcionPedido (nombre largo para el pedido), StockMinimo, StockObjetivo, Activo.
- `Agencia`: Nombre (único, MAYÚSCULAS como en el Excel), Region, Activa. **CENTRAL** es una agencia más.
- `Movimiento`: Fecha, Tipo (Entrada | Salida | Ajuste), TonerId, Cantidad (Ajuste puede ser negativo),
  AgenciaId (obligatoria en Salida), Referencia, Observacion, ConteoId, CreadoEn.
- `ConteoFisico` + `ConteoDetalle` (StockSistema, StockContado): al aplicarse genera Ajustes por la diferencia.
  Tablas y migración se conservan: el **conteo #1 (25/11/2026) es el stock inicial** de todo el sistema.
- **El stock se calcula siempre** = Σ movimientos (entradas − salidas ± ajustes). No hay columna de stock guardada.

## Pantallas (aprobadas)
Inicio/Stock actual (alerta bajo mínimo) + Ajustar stock (diálogo) · Registrar salida (pocos clics, "Guardar y otra") ·
Registrar entrada (varias líneas) · Movimientos (historial filtrable) · Reporte mensual · Pedido sugerido ·
Catálogos (Tóner, Agencias).
- **«Conteo físico» se quitó** (08/12/2026, pedido del usuario: los técnicos no lo usan). Sin menú, página ni ruta
  `/conteo`. No volver a agregarlo sin que lo pida.

## Reglas de negocio
- **Alerta** cuando stock ≤ StockMinimo (punto de pedido); "Agotado" cuando stock ≤ 0.
- Consumo promedio = salidas de los últimos 3 meses (ventana móvil desde hoy) / 3.
- Las salidas pueden dejar el stock negativo (solo se advierte), para no bloquear el registro si el dato está desfasado.
- Tóner y agencias con movimientos no se borran: se desactivan. Un tóner desactivado no sale en Stock ni
  en Pedido, y en el reporte mensual solo aparece en los meses en que tuvo movimientos.
- Los ajustes del conteo #1 (ConteoId) son el stock inicial y **no se pueden editar ni eliminar** (MovimientoService lo
  rechaza; en Movimientos se ven con candado «Stock inicial»). Siguen sumando al stock y salen en Movimientos y en el RESUMEN.
- **Ajustar stock** (14/12/2026, pedido del usuario): botón de balanza en cada fila de Stock → `AjusteDialog` →
  `MovimientoService.AjustarStockAsync`: Ajuste sin ConteoId por (real − stock actual), fecha de hoy, Referencia = motivo
  (`MotivosAjuste`: Conteo físico por defecto, Error al registrar, Tóner dañado o defectuoso, Otro → comentario
  obligatorio), Observacion = «Sistema X, real Y · comentario». No se editan; **sí se eliminan** en Movimientos.
- **Pedido sugerido**: para tóner con stock ≤ mínimo, sugerido = `StockObjetivo − stock actual`;
  se muestra el **consumo promedio mensual de los últimos 3 meses** como referencia; la cantidad es editable.
  Exporta `Pedido_Toner_AAAA-MM-DD.xlsx` con el **formato exacto de Compras** (no cambiarlo): una sola hoja desde A1,
  sin títulos; fila 1 `Suministro | Cantidad` con relleno #FFFF00 y negrita negra; una fila por tóner con cantidad > 0
  (A = DescripcionPedido a la izquierda, B = cantidad centrada); bordes finos negros en toda la tabla; A ancha, B
  angosta (12). Lo verifica la prueba `El_Excel_del_pedido_tiene_exactamente_el_formato_de_Compras`.
- **Reporte mensual**: `CONTROL DE TONER <MES> <AA>.xlsx`, hoja con el nombre del mes y columnas
  **CANTIDAD | EVENTO | SUMINISTRO | FECHA | DESTINO** (entradas con DESTINO = CENTRAL; los ajustes no salen ahí),
  más hoja **RESUMEN** (stock inicial, entradas, salidas, ajustes, stock final por tóner).
  También se exporta a **PDF** (`CONTROL DE TONER <MES> <AA>.pdf`, A4 vertical, `Services/ReportePdf.cs`):
  indicadores, tabla de control, resumen por tóner y salidas por agencia; encabezados repetidos y "Página X de Y".

## Importación inicial (seed re-ejecutable)
- Datos limpios en `src/ControlToner/Data/Seed/seed.json` (generado una sola vez desde los Excel con
  `scripts/generar-seed.ps1`). La importación **borra y recarga** todo: `dotnet run -- --importar`.
- Stock inicial = **conteo físico del 25/11/2026** (`inventario-toners-2026-11-25 (1).xlsx`), cargado como
  `ConteoFisico` + movimientos posteriores al 25/11 (no hay ninguno en el archivo de noviembre).
- Historial sep–nov 2026 importado solo para consumo histórico (julio no: formato distinto, 2 filas).
- Unificaciones decididas por el usuario:
  - HP 5800 = HP 5700/6700 → familia **213A** (W2130A Negro, W2131A Cian, W2132A Amarillo, W2133A Magenta).
  - 4303 y 4203 → familia **230A** (W2300A–W2303A); lo confirma el conteo del 25/11.
  - REGIONAL A.V y ALTA VEREPAZ → **ALTA VERAPAZ**; AGENCIA QUICHE → **QUICHE**.
  - Entradas 2 × 40 W1510A del 20/11/2026 → **duplicado** (se carga una sola).
- En los movimientos, el tóner se reconoce por la familia (4003, M404, 202A/M254, 213A, 230A, 26A, LQ-590)
  más el color del texto; el código de color escrito en el Excel no es confiable.
- Filas repetidas entre archivos de meses contiguos: por cada clave (fecha, evento, tóner, cantidad, destino)
  se toma el máximo de apariciones en un archivo, no la suma.
- W1510A y CF258A no aparecen en el conteo del 25/11: se cargaron **provisionales** (`"provisional": true`)
  = pedido del 20/11 (factura: 40 y 20) − salidas hasta el 25/11 → 20 y 16. **Pendiente de confirmar por el usuario**
  (si difiere: Ajustar stock con motivo «Conteo físico»).
- **Kyocera ECOSYS MA4500: NO se controla en este sistema** (decisión del usuario 27/11/2026). El generador
  ignora las filas KYOCERA de los Excel; se borró también de la BD en uso (tenía 1 entrada del 11/09).
- StockMinimo/StockObjetivo iniciales los propuso Claude (consumo sep–nov y últimos pedidos); se editan en Catálogos.
- Se conservan 2 salidas idénticas del 13/10 (1 × W1510A a SAN MARCOS, mismo archivo): se asumen reales.
- Resultado verificado de la importación: 18 tóner, 28 agencias, 93 movimientos (18 entradas, 75 salidas,
  10/09–24/11/2026), conteo #1 con 18 tóner y 17 ajustes; stock total 183.
- Los Excel de esta carpeta se borran solo cuando el usuario confirme que los datos cuadran; antes se
  verifica que estén en `..\ARCHIVOS MESES\` (el del inventario no está: copiarlo primero a `..\ARCHIVOS MESES\Noviembre\`).

## Producción (FAFIDESS-CLOUD) — guía completa en DESPLIEGUE.md
- App: IIS en **172.16.8.10**, aplicación `/toner` (http://fafidess-cloud.iso.com.gt/toner) con grupo propio `toner`
  "Sin código administrado"; .NET 10 Hosting Bundle. **No tocar** tickets, tickets-api, Fafidess_Adm, Fafidess_Opr.
- Base: SQL Server 2022 en **172.16.8.20**, `ControlToner` restaurada del `.bak` de la PC (nunca `--importar`);
  login SQL `login_toner` con db_datareader + db_datawriter + db_ddladmin (las migraciones corren al iniciar).
- El despliegue lo hace el usuario a mano por escritorio remoto; Claude no tiene acceso a los servidores.
- Respaldos siempre en `C:\Respaldos\toner` (en cada servidor), nunca dentro de wwwroot.
- Ruta base: `"PathBase"` en configuración → `UsePathBase` antes de `UseRouting` (explícito en Program.cs); `<base href>`
  sale de `Request.PathBase`. En local no hay PathBase y la app sigue en `/`. Nunca usar rutas con `/` inicial.
  `/toner` sin barra final redirige (302) a `/toner/` (middleware en Program.cs, compara con `RawTarget`).
- Actualizar el servidor = `scripts\empaquetar.ps1 -Desde <commit del servidor>` + **Parte E de DESPLIEGUE.md**: el
  robocopy excluye `appsettings.Production.json` (clave) y `web.config` (IP), así que nunca se pisan los del servidor.
- Paquete de solo cambios (`-Desde`, 14/12/2026, pedido del usuario: sin Sql/ ni nada que no cambió): publica también
  ese commit en un worktree temporal y deja en toner/ solo lo distinto (byte a byte; los .json de config sin fines de
  línea; wwwroot y `*.staticwebassets.endpoints.json` siempre byte a byte porque el manifiesto guarda tamaño/hash).
  Trae `CAMBIOS.txt` (archivos + aviso si hay migraciones). Todo paquete lleva `toner\version.txt` con el commit.
  **Instalado en el servidor: `de2b1b2`, hasta que el usuario suba el paquete del 14/12/2026 (`1cd286e`).**
- `deploy/web.config`: ANCM in-process, WebSockets, `ipSecurity allowUnlisted="false"` con marcador `0.0.0.0` para la
  IP pública de la central (cerrado por defecto) + localhost. Requiere desbloquear la sección ipSecurity en IIS.
- `deploy/appsettings.Production.plantilla.json`: PathBase `/toner` y cadena con `__CONTRASEÑA__`. El empaquetado la
  copia como `appsettings.Production.json`; ese nombre está en .gitignore (el real, con clave, solo vive en el servidor).
- `Sql/`: 01 restaurar (respalda la existente antes de reemplazar, MOVE dinámico, dueño sa), 02 login (se niega a
  correr con la clave de ejemplo, re-ejecutable), 03 verificar (EXECUTE AS LOGIN, prueba DDL con ROLLBACK).
- `scripts/empaquetar.ps1` → `Escritorio\control-toner_DDMMAA.zip` (toner/ + Sql/ + DESPLIEGUE.md): publish Release
  win-x64 dependiente del runtime, solo idioma es, sin `Data\Seed` (impide un `--importar` accidental) ni
  appsettings.Development; arma el zip con "/" (el ZipFile de PS 5.1 escribe "\").
- Probado el 07/12/2026: paquete real bajo `/toner` en Production con login SQL de permisos mínimos (Kestrel; IIS no
  está en la PC): base href, WebSocket, escritura, PDF/Excel, enlaces directos, sin 404 ni errores de consola.

## Diseño
- Moderno y minimalista, inspirado en iOS: mucho espacio en blanco, esquinas redondeadas, sombras suaves,
  barra superior/menú con efecto vidrio (`backdrop-filter: blur`).
- Tipografía Inter / fuente del sistema, jerarquía clara, pocos colores y **un color de acento** (azul iOS).
- Animaciones rápidas y sutiles: transición entre páginas, botones que responden al clic (escala), listas con
  fade/slide escalonado, toasts de confirmación. Respetar `prefers-reduced-motion`.
- Modo claro y oscuro (se recuerda la elección).
- Snackbars con acción en MudBlazor 9: se dibujan como botón relleno (usar `ActionVariant = Variant.Text`) y no se
  cierran solos (`RequireInteraction` es true si hay Action; se fija `false` global y en Salida). Salida muestra un
  solo aviso a la vez (quita el anterior).
- Tema de MudBlazor personalizado + CSS propio; que **no** se vea como Material por defecto.
- **Sin prerender** (`InteractiveServerRenderMode(prerender: false)` en App.razor): con prerender Blazor pintaba la
  página, la borraba al conectar y mostraba el esqueleto otra vez (parpadeo medido). `#arranque` (estático) cubre
  el instante de conexión; MainLayout lee el tema por JS en `OnInitializedAsync` y no pinta nada hasta saberlo.
- Tokens de movimiento en `:root` (app.css): `--ease` (ease-out largo), `--ease-spring`, `--t-press` (70 ms al
  presionar), `--t-fast`, `--t`, `--t-slow`; alturas `--control-h` (42) y `--toolbar-h` (36). Patrón de toque:
  `:active { transform: scale(.96); transition-duration: var(--t-press) }` y vuelta con resorte.
- Control segmentado: la píldora es `.segmented::before`; cada uso declara `style="--seg-n:N;--seg-i:@(índice)"`.
- Esqueletos de carga con clase `.esqueleto`: solo se ven si los datos tardan > 220 ms.
- Deshabilitado = gris neutro (`--fill-2` / `--text-3`), nunca el acento lavado.
- Movimientos: los filtros se aplican al cambiar (`@bind-Value:after`), sin botón «Filtrar». Períodos rápidos (Este mes, Mes
  pasado, Últimos 3 meses —por defecto—, Todo) y filtros de Tóner/Agencia que se buscan escribiendo.
- Uso rápido para técnicos (08/12/2026): chips de 40 px (44 en pantallas táctiles) y botones de ícono/stepper de 44
  en táctil; atajos Hoy/Ayer junto a la fecha (Salida, Entrada); en Salida los chips de tóner muestran primero lo que
  pidió la agencia elegida (últimos 6 meses, `CatalogoService.TonersMasPedidosAsync`) y el aviso dice cuánto queda;
  pista de stock roja si no alcanza o se agota y naranja si queda bajo el mínimo; Stock → tocar un tóner abre
  `salida?toner=ID`; Entrada con chips «bajo el mínimo» (un toque = línea con cantidad sugerida) y una línea vacía
  siempre al final; Pedido con buscador «Agregar otro tóner»; Catálogos: tocar la fila edita; Reporte abre en el mes
  anterior los primeros 5 días. En celular el botón Guardar (Salida) y el resumen (Entrada) quedan fijos abajo.
- Para revisar el diseño sin tocar datos reales: restaurar un respaldo como `ControlToner_Diseno` y correr la app
  con `--ConnectionStrings:ControlToner=...Database=ControlToner_Diseno...` en otro puerto (y `--PathBase=/toner`
  para probar como en IIS; desde Git Bash anteponer `MSYS_NO_PATHCONV=1` o convierte "/toner" en ruta de Windows).
