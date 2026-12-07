# Control de Tóner — FAFIDESS · Sistemas

**Contexto completo del proyecto** (actualizado al 07/12/2026)

Sistema web **local** que reemplaza el Excel mensual «CONTROL DE TONER MES X». Lo usa una sola persona en su
computadora, sin usuario ni contraseña. Controla el inventario de tóner, cartuchos y cintas: salidas a
agencias, entradas por pedido, conteos físicos, stock con alertas, reporte mensual y pedido sugerido.

- Carpeta del proyecto: `Desktop\Diego Mendez\CONTROL-TONERS`
- Código en GitHub: https://github.com/dmendez624/control-toners (rama `main`)
- Base de datos: SQL Server Express de esta computadora (`.\SQLEXPRESS`), base **ControlToner**
- **Producción (en preparación):** http://fafidess-cloud.iso.com.gt/toner. La app va en IIS en `172.16.8.10` y la
  base en SQL Server 2022 en `172.16.8.20`. Solo se puede abrir desde la IP de la central. Paso a paso en
  [DESPLIEGUE.md](DESPLIEGUE.md); el paquete se genera con `scripts\empaquetar.ps1`.

---

## 1. Uso diario

### Abrir la app
Doble clic en el acceso directo **«Control de Tóner»** del escritorio. Ese acceso ejecuta
`Control de Toner.bat`, que hace lo siguiente:

1. Inicia SQL Server Express si está apagado (su inicio es *Manual*). Puede que Windows pida permiso de
   administrador.
2. Si la app ya está abierta, solo abre el navegador.
3. Si no, la levanta en una ventana minimizada llamada **«Control de Toner – NO CERRAR»** y abre
   http://localhost:5171.

### Cerrar la app
Cierra la ventana minimizada «NO CERRAR». Cerrar solo el navegador **no** apaga la app.

### Si algo se ve raro después de un cambio
Presiona **Ctrl + F5** en el navegador para recargar sin caché.

### Respaldar los datos (recomendado una vez por semana)
Todo vive en la base ControlToner. Para sacar una copia, abre PowerShell y ejecuta:

```
sqlcmd -S .\SQLEXPRESS -E -Q "BACKUP DATABASE ControlToner TO DISK = N'ControlToner.bak' WITH COPY_ONLY, INIT"
```

El archivo queda en `C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup\ControlToner.bak`.
Conviene copiarlo a otra carpeta o unidad. El 07/12/2026 se hizo una prueba que dejó `ControlToner_prueba.bak`
en esa misma carpeta.

---

## 2. Pantallas

| Pantalla | Para qué sirve |
|---|---|
| **Stock actual** (inicio) | Stock de cada tóner, aviso de los que están bajo mínimo o agotados, búsqueda y filtros por estado o marca. |
| **Registrar salida** | En pocos clics: agencia (con atajos a las más usadas), tóner (con atajos a los más usados), cantidad y fecha. Botón «Guardar y otra». El aviso trae **Deshacer**. |
| **Registrar entrada** | Ingreso de un pedido con varias líneas, referencia (factura) y opción «Usar pedido sugerido». |
| **Movimientos** | Historial con filtros (fechas, tipo, tóner, agencia), edición y eliminación. |
| **Conteo físico** | Se escribe lo contado y el sistema genera **ajustes** por las diferencias. Guarda el historial de conteos. |
| **Reporte mensual** | Formato «CONTROL DE TONER» + RESUMEN + salidas por agencia. **Exporta a Excel y a PDF.** |
| **Pedido sugerido** | Tóner bajo mínimo con la cantidad sugerida (editable). Exporta a Excel con columnas **Suministro \| Cantidad**. |
| **Catálogos** | Alta, edición y baja de tóner (mínimo, objetivo, descripción para pedido) y de agencias. |

El diseño está inspirado en iOS, con modo claro y oscuro (el selector está en el menú y la app recuerda la
elección).

---

## 3. Reglas de negocio

- **El stock se calcula siempre**: entradas − salidas ± ajustes. No hay un número de stock guardado aparte,
  así que no se puede «descuadrar».
- **Alerta** cuando el stock es menor o igual al mínimo. **Agotado** cuando es 0 o menos.
- **Consumo promedio** = salidas de los últimos 3 meses ÷ 3.
- **Pedido sugerido** = stock objetivo − stock actual, solo para los tóner bajo mínimo. Se muestra el consumo
  promedio como referencia y la cantidad siempre se puede cambiar.
- Una salida puede dejar el stock negativo: el sistema avisa pero no bloquea, para no frenar el registro.
- Los **ajustes** solo nacen de un conteo físico. Para deshacerlos se elimina el conteo completo.
- Un tóner o agencia **con movimientos no se borra: se desactiva**. Un tóner desactivado no aparece en Stock
  ni en Pedido, y en el reporte solo sale en los meses en que tuvo movimientos.
- **Reporte mensual (Excel)**:
  - Archivo `CONTROL DE TONER <MES> <AA>.xlsx`.
  - Hoja del mes con las columnas CANTIDAD | EVENTO | SUMINISTRO | FECHA | DESTINO. Las entradas van con
    destino CENTRAL y los ajustes no aparecen en esta hoja.
  - Hoja **RESUMEN** con stock inicial, entradas, salidas, ajustes y stock final por tóner, más las salidas
    por agencia.
- **Reporte mensual (PDF)**: el mismo contenido en hoja A4, con los indicadores del mes y «Página X de Y».

---

## 4. Decisiones tomadas

| Tema | Decisión |
|---|---|
| HP 5800 | Es la misma familia que 5700/6700 → **213A** (W2130A–W2133A). |
| HP 4203 / 4303 | Ambas usan **230A** (W2300A–W2303A), según el conteo del 25/11. |
| REGIONAL A.V / ALTA VEREPAZ | Se unificaron como **ALTA VERAPAZ**. AGENCIA QUICHE → **QUICHE**. |
| 2 × 40 W1510A del 20/11 | Era un **duplicado**; se cargó una sola vez (la factura dice 40). |
| Salidas iguales del 13/10 (1 × W1510A a SAN MARCOS, dos veces) | Se tomaron como **reales**. |
| Kyocera ECOSYS MA4500 | **No se controla** en este sistema; se quitó por completo (27/11). |
| Hoja RESUMEN en el reporte | Sí. |
| Exportar el reporte a PDF | Sí, además del Excel (27/11). |
| Mínimo y objetivo de cada tóner | Los propuso Claude a partir del consumo; se cambian en **Catálogos**. W1510A 15/40, CF258A 5/20, S015337 3/15, S015335 1/3, el resto 2/6. |

---

## 5. Carga inicial de datos (27/11/2026)

- **Stock inicial** = conteo físico del **25/11/2026** (`inventario-toners-2026-11-25 (1).xlsx`), registrado
  como conteo #1.
- **Historial** de septiembre a noviembre de 2026, ya limpio, cargado solo para calcular el consumo. Julio
  no se importó porque tiene otro formato.
- **Resultado**: 18 tóner, 28 agencias, 93 movimientos (18 entradas y 75 salidas, del 10/09 al 24/11) y
  17 ajustes del conteo. Stock total al 25/11: **183**.
- **W1510A = 20 y CF258A = 16 son provisionales**: no estaban en el conteo del 25/11, así que se calcularon
  como pedido del 20/11 (40 y 20) menos las salidas hasta el 25/11. **Falta confirmar el conteo real.** Si
  difiere, se corrige con un **Conteo físico** desde la app.
- Desde el 30/11/2026 la base ya tiene **movimientos reales registrados en la app**.

---

## 6. Pendientes

1. Confirmar el conteo real de **W1510A** y **CF258A** (hoy tienen 20 y 16 provisionales).
2. Borrar los Excel de la carpeta del proyecto, cuando el usuario lo confirme. Antes, copiar
   `inventario-toners-2026-11-25 (1).xlsx` a `..\ARCHIVOS MESES\Noviembre\`, porque ahí no está. Los demás
   meses ya están en `..\ARCHIVOS MESES\`.
3. Desplegar en FAFIDESS-CLOUD siguiendo [DESPLIEGUE.md](DESPLIEGUE.md) (lo hace el usuario por escritorio
   remoto). Al terminar, dejar de usar la app local y cambiar el acceso directo a la URL del servidor.

---

## 7. Historial de cambios

| Fecha | Commit | Cambio |
|---|---|---|
| 27/11/2026 | `f2efd36` | Repositorio con .gitignore (los Excel nunca se suben) y CLAUDE.md. |
| 27/11/2026 | `c64f92a` | Decisiones aprobadas registradas. |
| 27/11/2026 | `8180de5` | Proyecto Blazor Server .NET 10 con MudBlazor, EF Core 10 y ClosedXML. |
| 27/11/2026 | `a4e5120` | Modelo de datos, servicios de inventario e importación inicial re-ejecutable. |
| 27/11/2026 | `d6370f0` | Interfaz completa estilo iOS (claro/oscuro) con animaciones. |
| 27/11/2026 | `a2b0ec6` | Pruebas automáticas: importación, stock, conteo y exportes a Excel. |
| 27/11/2026 | `a10e74c` | Lanzador `.bat` y acceso directo del escritorio. |
| 27/11/2026 | `8b01358` | Reporte mensual exportable a **PDF**. |
| 27/11/2026 | `02f05cc` | Se quitó la Kyocera; los tóner eliminados ya no salen en el reporte si no tuvieron movimientos ese mes. |
| 07/12/2026 | `a5161c1` | Corregido el botón **Deshacer** del aviso de salida, que se veía como un botón azul sin texto. |
| 07/12/2026 | — | Los avisos de salida se cierran solos a los 6 segundos y ya no se acumulan. |
| 07/12/2026 | `82a66e1` | Diseño pulido estilo Apple: sin parpadeo al cargar, respuesta inmediata al tocar, controles segmentados con píldora deslizante, alturas y colores consistentes, filtros de Movimientos automáticos. |
| 07/12/2026 | — | Empaquetado para producción: ruta `/toner`, `web.config` con restricción por IP, plantilla de configuración sin clave, scripts SQL (restaurar, `login_toner`, verificar), `empaquetar.ps1` y DESPLIEGUE.md. |

---

## 8. Notas técnicas (para quien mantenga el código)

**Stack** (todo gratuito):
- ASP.NET Core Blazor Server (.NET 10)
- SQL Server Express con autenticación de Windows
- EF Core 10 con migraciones
- MudBlazor 9 con tema propio
- ClosedXML para los Excel
- PDFsharp-MigraDoc para el PDF

**Estructura:**
- `src/ControlToner/Data`: entidades, `AppDbContext`, migraciones y `Seed/` (seed.json + importador).
- `src/ControlToner/Services`: inventario, movimientos, conteo, catálogos, reporte (Excel y `ReportePdf.cs`)
  y pedido.
- `src/ControlToner/Components`: layout, páginas y componentes compartidos.
- `wwwroot/app.css`: sistema de diseño. `wwwroot/js/app.js`: descargas y tema.
- `tests/ControlToner.Tests`: pruebas de integración sobre la base `ControlToner_Pruebas`, que se crea y se
  borra sola.
- `scripts/`: `generar-seed.ps1` (lee los Excel y genera seed.json) y `crear-acceso-directo.ps1`.

**Comandos:**
- Probar: `dotnet test`
- Desarrollo: `dotnet run --project src/ControlToner`
- Publicar cambios: cerrar la ventana «NO CERRAR» y ejecutar `"Control de Toner.bat" actualizar`.
- Nueva migración: `dotnet ef migrations add <Nombre> --project src/ControlToner -o Data/Migrations`
  (la base se migra sola al iniciar la app).

**Cuidados:**
- ⚠️ **No volver a correr la importación** (`--importar`): **borra toda la base** y la recarga con los datos
  del 25/11. Se perderían los movimientos registrados desde el 30/11. Si hay que corregir stock, se usa
  **Conteo físico**.
- **PDFsharp-MigraDoc está fijado en 6.2.4**, la última versión con licencia MIT. Desde la 6.5 la licencia es
  AGPL y la librería exige una licencia en tiempo de ejecución. No actualizar.
- **Los `.ps1` deben guardarse en UTF-8 con BOM**: Windows PowerShell 5.1 rompe los acentos si no.
- En MudBlazor 9, los avisos con botón de acción no se cierran solos y el botón sale relleno. Usar
  `RequireInteraction = false` y `ActionVariant = Variant.Text`.
- **Los Excel nunca se suben a git** (`*.xlsx` está en `.gitignore`).
- `CLAUDE.md` contiene el mismo contexto en formato técnico para Claude Code.
