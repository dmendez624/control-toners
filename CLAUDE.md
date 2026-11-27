# Control de Tóner — FAFIDESS (Sistemas)

## Contexto
- Control de inventario de tóner/cartuchos/cintas del área de Sistemas de FAFIDESS:
  conteos físicos, salidas por agencia, entradas por pedido y pedidos sugeridos.
- Reemplaza el Excel mensual "CONTROL DE TONER MES X".
- App **local, un solo usuario** (sin login, sin despliegue en servidor).
- Idioma: toda la UI, los mensajes y los commits van en **español**.

## Stack (todo gratuito)
- ASP.NET Core **Blazor Server** (.NET 10)
- **SQL Server Express** local: `.\SQLEXPRESS`, autenticación de Windows, BD `ControlToner`
  - Cadena: `Server=.\SQLEXPRESS;Database=ControlToner;Trusted_Connection=True;TrustServerCertificate=True`
  - **EF Core** con migraciones (code-first)
- **MudBlazor** para la UI
- **ClosedXML** para exportar a Excel

## Entorno (verificado 2026-11-27)
- SDK instalado: solo .NET 8.0.424. **Falta instalar el SDK de .NET 10** (hay runtime 10.0.11, pero no ASP.NET Core 10).
- Servicio `MSSQL$SQLEXPRESS` en ejecución, pero con inicio **Manual**: el .bat de arranque debe
  comprobarlo/iniciarlo (o cambiarlo a Automático con permisos de admin).
- `dotnet-ef` no está instalado (usar herramienta local: `dotnet new tool-manifest` + `dotnet tool install dotnet-ef`).
- Python no está instalado.

## Git
- Un commit por cada avance funcional, mensajes claros en español; push después de cada commit.
- Remoto: **pendiente** (el usuario aún no ha proporcionado la URL).

## Datos de origen (Excel históricos)
Ubicados fuera del repo, en `..\ARCHIVOS MESES\<Mes>\`:
- `Junio\INVENTARIO JUNIO\TONER JUNIO 2026 (2).xlsx` — hoja "Solicitud Toner": conteo físico + solicitud
  (Codigo toner | Modelo impresora | Color | Existencia Actual | Cantidad a Solicitar).
- `Julio\CONTROL DE TONER JULIO.xlsx` — formato antiguo (modelo, color, impresora, cantidad, fecha de salida).
- `Septiembre\...\CONTROL DE TONER SEPTIEMBRE 26.xlsx`, `Octubre\CONTROL TONER OCTUBRE.xlsx`,
  `Noviembre\CONTROL TONER NOVIEMBRE.xlsx`, `Noviembre\CONTROL DE TONER NOVIEMBRE 26.xlsx` —
  formato vigente "CONTROL DE TONER": **CANTIDAD | EVENTO | SUMINISTRO | FECHA | DESTINO**
  - EVENTO = `SALIDA` / `ENTRADA`; en entradas DESTINO = `CENTRAL`.
  - FECHA es fecha serial de Excel.
  - SUMINISTRO y DESTINO son texto libre, con variantes del mismo artículo/agencia.
  - Hay filas repetidas entre archivos de meses contiguos.
- `Octubre\Pedido_Toner.xlsx` — formato de pedido: **Suministro | Cantidad** (descripción larga del artículo).
- No hay columna de stock en los controles mensuales; el stock solo aparece en el conteo de junio.

## Decisiones
_(Se irán registrando aquí conforme se aprueben.)_

## Pendiente de aprobación
- Modelo de datos y pantallas (propuesta enviada al usuario el 2026-11-27).
- Normalización del catálogo y de las agencias a partir de los Excel históricos.
- Cómo fijar el stock inicial (conteo físico nuevo vs. importar el historial).
- Fórmula del pedido sugerido.
