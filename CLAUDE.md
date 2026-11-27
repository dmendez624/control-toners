# Control de Tóner — FAFIDESS (Sistemas)

## Contexto
- Control de inventario de tóner/cartuchos/cintas del área de Sistemas de FAFIDESS:
  conteos físicos, salidas por agencia, entradas por pedido y pedidos sugeridos.
- Reemplaza el Excel mensual "CONTROL DE TONER MES X".
- App **local, un solo usuario** (sin login, sin despliegue en servidor).
- Idioma: toda la UI, los mensajes y los commits van en **español**.

## Stack (todo gratuito)
- ASP.NET Core **Blazor Server** (.NET 10, SDK 10.0.404 instalado con winget)
- **SQL Server Express** local: `.\SQLEXPRESS`, autenticación de Windows, BD `ControlToner`
  - Cadena: `Server=.\SQLEXPRESS;Database=ControlToner;Trusted_Connection=True;TrustServerCertificate=True`
  - **EF Core** con migraciones (code-first). `dotnet-ef` como herramienta local (`dotnet tool restore`).
- **MudBlazor** para la UI (tema personalizado, ver Diseño)
- **ClosedXML** para exportar a Excel

## Entorno
- Servicio `MSSQL$SQLEXPRESS` con inicio **Manual**: el .bat de arranque lo inicia si está detenido.
- Python no está instalado; los scripts auxiliares van en PowerShell o C#.

## Git
- Remoto: https://github.com/dmendez624/control-toners.git (rama `main`).
- Un commit por cada avance funcional, mensajes claros en español; **push después de cada commit**.
- **Los Excel nunca se suben** (`*.xlsx`, `*.xls` en .gitignore).

## Modelo de datos (aprobado)
- `Toner`: Codigo (único, ej. W1510A), Modelo (151A), Marca, Color, Tipo (Tóner/Cartucho/Cinta),
  ImpresorasCompatibles (texto), DescripcionPedido (nombre largo para el pedido), StockMinimo, StockObjetivo, Activo.
- `Agencia`: Nombre (único, MAYÚSCULAS como en el Excel), Region, Activa. **CENTRAL** es una agencia más.
- `Movimiento`: Fecha, Tipo (Entrada | Salida | Ajuste), TonerId, Cantidad (Ajuste puede ser negativo),
  AgenciaId (obligatoria en Salida), Referencia, Observacion, ConteoId, CreadoEn.
- `ConteoFisico` + `ConteoDetalle` (StockSistema, StockContado): al aplicarse genera Ajustes por la diferencia.
- **El stock se calcula siempre** = Σ movimientos (entradas − salidas ± ajustes). No hay columna de stock guardada.

## Pantallas (aprobadas)
Inicio/Stock actual (alerta bajo mínimo) · Registrar salida (pocos clics, "Guardar y otra") ·
Registrar entrada (varias líneas) · Movimientos (historial filtrable) · Conteo físico ·
Reporte mensual · Pedido sugerido · Catálogos (Tóner, Agencias).

## Reglas de negocio
- **Pedido sugerido**: para tóner con stock ≤ mínimo, sugerido = `StockObjetivo − stock actual`;
  se muestra el **consumo promedio mensual de los últimos 3 meses** como referencia; la cantidad es editable.
  Exporta `Pedido_Toner_AAAA-MM-DD.xlsx` con columnas **Suministro | Cantidad** (Suministro = DescripcionPedido).
- **Reporte mensual**: `CONTROL DE TONER <MES> <AA>.xlsx`, hoja con el nombre del mes y columnas
  **CANTIDAD | EVENTO | SUMINISTRO | FECHA | DESTINO** (entradas con DESTINO = CENTRAL; los ajustes no salen ahí),
  más hoja **RESUMEN** (stock inicial, entradas, salidas, ajustes, stock final por tóner).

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
- En los movimientos, el tóner se reconoce por la familia (4003, M404, 202A/M254, 213A, 230A, 26A, LQ-590, Kyocera)
  más el color del texto; el código de color escrito en el Excel no es confiable.
- Filas repetidas entre archivos de meses contiguos: por cada clave (fecha, evento, tóner, cantidad, destino)
  se toma el máximo de apariciones en un archivo, no la suma.
- **Pendiente**: stock del 25/11 de W1510A, CF258A y Kyocera MA4500 (no aparecen en el conteo;
  el usuario dará las cantidades). En el seed van con `"pendiente": true` hasta tenerlas.
- Los Excel de esta carpeta se borran solo cuando el usuario confirme que los datos cuadran; antes se
  verifica que estén en `..\ARCHIVOS MESES\` (el del inventario no está: copiarlo primero a `..\ARCHIVOS MESES\Noviembre\`).

## Diseño
- Moderno y minimalista, inspirado en iOS: mucho espacio en blanco, esquinas redondeadas, sombras suaves,
  barra superior/menú con efecto vidrio (`backdrop-filter: blur`).
- Tipografía Inter / fuente del sistema, jerarquía clara, pocos colores y **un color de acento** (azul iOS).
- Animaciones rápidas y sutiles: transición entre páginas, botones que responden al clic (escala), listas con
  fade/slide escalonado, toasts de confirmación. Respetar `prefers-reduced-motion`.
- Modo claro y oscuro (se recuerda la elección).
- Tema de MudBlazor personalizado + CSS propio; que **no** se vea como Material por defecto.
