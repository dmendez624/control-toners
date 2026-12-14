# Guía de despliegue — Control de Tóner (`/toner`)

Orden de trabajo para pasar el sistema de tu PC al servidor de FAFIDESS-CLOUD. Cada parte termina con una
verificación: **si esa verificación falla, no sigas a la siguiente.**

URL final: **http://fafidess-cloud.iso.com.gt/toner**

| Servidor | IP | Qué tiene | Qué se agrega |
|---|---|---|---|
| Aplicaciones (IIS) | `172.16.8.10` | tickets, tickets-api, Fafidess_Adm, Fafidess_Opr | aplicación `/toner` con su propio grupo `toner` |
| Base de datos | `172.16.8.20` | SQL Server 2022 | base `ControlToner` y login `login_toner` |

**Reglas de esta guía**

- ⚠️ **No tocar** tickets, tickets-api, Fafidess_Adm ni Fafidess_Opr, ni sus grupos de aplicaciones.
- Todos los respaldos van en **`C:\Respaldos\toner`**, en el servidor que corresponda. **Nunca** dentro de
  `wwwroot`, porque lo que está ahí se puede descargar por web.
- **No usar la importación `--importar`.** Los datos reales viven en el `.bak` de tu PC.
- Cada comando dice **en qué servidor** y **desde qué carpeta** se corre.

**Tiempo estimado:** 1 a 2 horas la primera vez, **fuera de horario**, porque la Parte C reinicia IIS.

---

## ANTES DE EMPEZAR — reunir esto

- [ ] El paquete `control-toner_DDMMAA.zip` (está en el Escritorio de tu PC).
- [ ] Escritorio remoto a `172.16.8.10` y a `172.16.8.20`, con usuario **administrador**.
- [ ] **La IP pública de la central.** Desde una PC de la central, buscá en el navegador *"cuál es mi IP"* y
      anotala. Es la única IP que va a poder abrir el sistema.
- [ ] Una **clave para `login_toner`**: al menos 12 caracteres y sin `;` `'` `"`. Guardala en un lugar
      seguro.
- [ ] Un momento sin usuarios de tickets: al instalar el Hosting Bundle, IIS se reinicia y todas las
      aplicaciones del servidor se cortan cerca de un minuto.

---

## PARTE A — En tu PC: congelar y respaldar los datos

### A1. Dejar de usar la app local

Desde este momento **no registres nada en la app local**. Todo lo que registres después del respaldo no
llegaría al servidor.

Cerrá la ventana minimizada **«Control de Toner – NO CERRAR»**.

### A2. Sacar el respaldo

**Dónde:** tu PC, PowerShell, en cualquier carpeta.

```powershell
sqlcmd -S .\SQLEXPRESS -E -Q "BACKUP DATABASE ControlToner TO DISK = N'ControlToner.bak' WITH COPY_ONLY, INIT, CHECKSUM"
sqlcmd -S .\SQLEXPRESS -E -d ControlToner -Q "SELECT COUNT(*) AS Movimientos, MAX(Fecha) AS UltimoMovimiento FROM Movimiento"
```

El archivo queda en
`C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup\ControlToner.bak`.

✅ Debe decir `BACKUP DATABASE successfully processed`. **Anotá** el número de movimientos y la fecha del
último: los vas a comparar en B2.

### A3. Copiar los archivos a los servidores

Por escritorio remoto (copiar y pegar):

| Archivo de tu PC | Va a |
|---|---|
| `ControlToner.bak` | `172.16.8.20` → `C:\Respaldos\toner\` |
| `control-toner_DDMMAA.zip` | `172.16.8.10` → `C:\Respaldos\toner\` |
| `control-toner_DDMMAA.zip` (solo la carpeta `Sql`) | `172.16.8.20` → `C:\Respaldos\toner\Sql\` |

Si `C:\Respaldos\toner` no existe, crealo como se indica en B1 y C1.

---

## PARTE B — Base de datos (`172.16.8.20`)

### B1. Carpeta de respaldos con permiso para SQL Server

**Dónde:** `172.16.8.20`, PowerShell **como administrador**, en cualquier carpeta.

```powershell
New-Item -ItemType Directory C:\Respaldos\toner -Force
icacls C:\Respaldos\toner /grant "NT Service\MSSQLSERVER:(OI)(CI)M"
```

> Si SQL Server es una **instancia con nombre**, la cuenta es `NT Service\MSSQL$NOMBRE`. Para ver cuál es:
> `Get-Service MSSQL*`.

✅ `icacls C:\Respaldos\toner` debe mostrar `NT SERVICE\MSSQLSERVER:(OI)(CI)(M)`.

### B2. Restaurar la base

**Dónde:** `172.16.8.20`, **SSMS** conectado como administrador.

Abrir `C:\Respaldos\toner\Sql\01_restaurar_ControlToner.sql` → **Ejecutar** (F5).

El script hace lo siguiente:

1. Verifica que el `.bak` esté sano.
2. Si ya existiera una `ControlToner`, la respalda primero en
   `C:\Respaldos\toner\ControlToner_previo_AAAAMMDD_HHMM.bak`.
3. Restaura la base en las carpetas de datos por defecto del servidor.
4. Asigna `sa` como dueño de la base.

✅ La última tabla del resultado muestra `Movimientos` y `UltimoMovimiento`: **deben ser iguales a lo que
anotaste en A2**. Además, `TonerActivos` = 18 y `Migraciones` = 1.

❌ Si dice *"Operating system error 5 (Access is denied)"*: falta el permiso de B1.

### B3. Crear el login de la aplicación

**Dónde:** `172.16.8.20`, SSMS.

1. Abrir `C:\Respaldos\toner\Sql\02_crear_login_toner.sql`.
2. Cambiar `__CONTRASEÑA__` por la clave que preparaste (está en la línea marcada `<<< CAMBIAR AQUÍ`).
3. **Ejecutar.**
4. **Cerrar el archivo sin guardar**, para que la clave no quede escrita en el servidor.

Permisos que recibe `login_toner`, solo en `ControlToner`:

| Rol | Para qué |
|---|---|
| `db_datareader` | Leer los datos. |
| `db_datawriter` | Registrar y corregir salidas y entradas, y editar catálogos. |
| `db_ddladmin` | Que la app aplique sola sus migraciones al iniciar. |

No es dueño de la base ni administrador del servidor.

✅ Mensajes: `Login login_toner creado.` y `Usuario login_toner listo en ControlToner`.

❌ Si dice *"Primero cambiá \_\_CONTRASEÑA\_\_…"*: no se cambió la clave. No se hizo ningún cambio, así que
corregí y volvé a ejecutar.

### B4. Verificar los permisos

**Dónde:** `172.16.8.20`, SSMS. Abrir `Sql\03_verificar.sql` → **Ejecutar**. No cambia nada.

✅ Resultado esperado:

- `MovimientosVisibles` = lo anotado en A2.
- `BloqueoMigracion` = `OK` y `CrearTablaEIndice_Insert_Update_Delete` = `OK`.
- `EsSysadmin` = 0 y `EsDbOwner` = 0.
- Roles: `db_datareader`, `db_datawriter` y `db_ddladmin`.

### B5. Que el servidor de aplicaciones llegue a SQL Server

Si tickets-api ya se conecta a este SQL Server con usuario SQL, probablemente esto ya está listo. Confirmalo
igual:

- *SQL Server Configuration Manager → Protocolos → TCP/IP* habilitado, puerto **1433**.
- *SSMS → Propiedades del servidor → Seguridad →* **Modo de autenticación de SQL Server y Windows**. Si hubo
  que cambiarlo, reiniciar el servicio de SQL Server **fuera de horario**.
- Firewall de `172.16.8.20`: permitir el **TCP 1433** desde `172.16.8.10`.

**Verificación — dónde:** `172.16.8.10`, PowerShell.

```powershell
Test-NetConnection 172.16.8.20 -Port 1433
```

✅ `TcpTestSucceeded : True`.

> Si SQL Server es una instancia con nombre, en C5 la cadena lleva `Server=172.16.8.20\NOMBRE`.

---

## PARTE C — Servidor de aplicaciones (`172.16.8.10`)

### C1. Respaldo de la configuración de IIS antes de tocar nada

**Dónde:** `172.16.8.10`, PowerShell **como administrador**.

```powershell
New-Item -ItemType Directory C:\Respaldos\toner -Force
& "$env:windir\system32\inetsrv\appcmd.exe" add backup "antes-de-toner"
& "$env:windir\system32\inetsrv\appcmd.exe" list app
```

Anotá la lista de aplicaciones: la vas a comparar al final. Cada línea tiene la forma
`APP "NOMBRE-DEL-SITIO/tickets" (applicationPool:…)`. Anotá también **el nombre del sitio** donde vive
`/tickets`, porque ahí va `/toner`.

> Para volver atrás toda la configuración de IIS:
> `appcmd restore backup "antes-de-toner"`.

### C2. Instalar el .NET 10 Hosting Bundle ⚠️ reinicia IIS: hacerlo fuera de horario

Es lo que permite a IIS ejecutar aplicaciones .NET 10. Se instala **al lado** del .NET 8, que tickets-api
sigue usando. **No desinstales el de .NET 8.**

1. Descargar de `https://dotnet.microsoft.com/download/dotnet/10.0` → *ASP.NET Core Runtime* →
   *Windows* → **Hosting Bundle**.
2. Instalar.
3. Reiniciar IIS. **Dónde:** `172.16.8.10`, CMD **como administrador**:

   ```
   iisreset
   ```

✅ Verificación (PowerShell):

```powershell
dotnet --list-runtimes
```

Deben aparecer `Microsoft.AspNetCore.App 10.x` **y** `Microsoft.AspNetCore.App 8.x`. Además, tickets debe
seguir abriendo.

### C3. Activar WebSocket Protocol e IP and Domain Restrictions

**Dónde:** `172.16.8.10`, PowerShell como administrador.

```powershell
Install-WindowsFeature Web-WebSockets, Web-IP-Security
```

✅ `Get-WindowsFeature Web-WebSockets, Web-IP-Security` → ambas en **Installed**.

¿Para qué sirven?

- **WebSocket Protocol:** Blazor mantiene una conexión en vivo con el navegador. Sin esto funciona, pero
  más lento.
- **IP and Domain Restrictions:** hace la restricción por IP de la central.

### C4. Permitir que `/toner` defina su restricción por IP

Por defecto IIS no deja que una aplicación configure sus propias reglas de IP. Si no se habilita, la app da
**error 500.19**.

**Dónde:** `172.16.8.10`, PowerShell como administrador.

```powershell
& "$env:windir\system32\inetsrv\appcmd.exe" unlock config -section:system.webServer/security/ipSecurity
```

✅ Mensaje: `Unlocked section "system.webServer/security/ipSecurity"`.

> Esto **no** cambia nada en las otras aplicaciones: solo les permite tener reglas de IP propias en su
> `web.config`. Ninguna de las otras tiene, así que siguen igual.

### C5. Copiar la aplicación y configurarla

**Dónde:** `172.16.8.10`, PowerShell como administrador. Cambiá `DDMMAA` por la fecha del zip.

```powershell
Expand-Archive C:\Respaldos\toner\control-toner_DDMMAA.zip -DestinationPath C:\Respaldos\toner\control-toner_DDMMAA
robocopy C:\Respaldos\toner\control-toner_DDMMAA\toner C:\inetpub\wwwroot\toner /E
```

> Si tickets no está en `C:\inetpub\wwwroot\...`, usá la misma carpeta padre que tickets. Para verla:
> `& "$env:windir\system32\inetsrv\appcmd.exe" list vdir`.

Ahora editá **dos archivos** en `C:\inetpub\wwwroot\toner`, con el Bloc de notas abierto como
administrador.

**1. `appsettings.Production.json`:** reemplazar `__CONTRASEÑA__` por la clave de `login_toner` (B3).

```json
"ControlToner": "Server=172.16.8.20;Database=ControlToner;User Id=login_toner;Password=LA_CLAVE;Encrypt=True;TrustServerCertificate=True;Application Name=ControlToner"
```

> Este archivo, ya con la clave, existe **solo en el servidor**. Nunca va a git ni se copia a otro lado.

**2. `web.config`:** en el bloque marcado `IP PÚBLICA DE LA CENTRAL`, reemplazar `0.0.0.0` por la IP que
anotaste.

```xml
<add ipAddress="200.x.x.x" allowed="true" />
```

> Mientras siga en `0.0.0.0`, **nadie** entra, salvo el propio servidor (`localhost`). Es a propósito: si se
> olvida este paso, el sistema queda cerrado, no abierto.

### C6. Crear el grupo de aplicaciones y la aplicación `/toner`

**Dónde:** `172.16.8.10`, PowerShell como administrador. En `$sitio` poné el nombre del sitio que anotaste
en C1.

```powershell
Import-Module WebAdministration
$sitio = 'Default Web Site'   # <<< el sitio donde está /tickets (ver C1)

New-WebAppPool -Name toner
Set-ItemProperty IIS:\AppPools\toner -Name managedRuntimeVersion -Value ''            # "Sin código administrado"
Set-ItemProperty IIS:\AppPools\toner -Name processModel.loadUserProfile -Value $true  # guarda las claves de sesión

New-WebApplication -Site $sitio -Name toner -PhysicalPath C:\inetpub\wwwroot\toner -ApplicationPool toner

icacls C:\inetpub\wwwroot\toner /grant "IIS AppPool\toner:(OI)(CI)RX"
icacls C:\inetpub\wwwroot\toner\logs /grant "IIS AppPool\toner:(OI)(CI)M"
```

✅ Verificación:

```powershell
& "$env:windir\system32\inetsrv\appcmd.exe" list app
(Get-ItemProperty IIS:\AppPools\toner).managedRuntimeVersion
```

- Aparece `APP "<sitio>/toner" (applicationPool:toner)`.
- **El resto de la lista es idéntico al de C1.**
- La segunda línea sale **vacía**, que significa "Sin código administrado".

### C7. Probar desde el propio servidor

**Dónde:** `172.16.8.10`, navegador. Abrir **http://localhost/toner/**

✅ Abre **Stock actual** con los mismos números que tu PC.

✅ F12 → *Network* → filtro **WS**: aparece `_blazor?id=…` con estado **101**. Eso confirma que WebSockets
funciona.

❌ Si algo falla, ver **Errores frecuentes** al final. Para ver el error real:

1. En `web.config`, poner `stdoutLogEnabled="true"`.
2. Abrir la página de nuevo.
3. Revisar `C:\inetpub\wwwroot\toner\logs`.
4. Volver a poner `false`.

---

## PARTE D — Verificación final

- [ ] **Desde una PC de la central**, http://fafidess-cloud.iso.com.gt/toner abre *Stock actual* con los
      mismos datos que tu PC.
- [ ] Recorrer las pantallas: Salida, Entrada, Movimientos, Reporte, Pedido y Catálogos.
- [ ] Abrir **http://fafidess-cloud.iso.com.gt/toner** (sin la barra final): debe pasar solo a `.../toner/`.
- [ ] *Reporte mensual* → **Exportar a PDF** y **Exportar a Excel**: ambos descargan.
- [ ] Registrar una salida de prueba → **Deshacer** en el aviso → el stock vuelve a quedar igual.
- [ ] **Desde el celular con datos móviles** (WiFi apagado), la misma URL **NO abre**: debe salir
      **403 – Prohibido**.
- [ ] tickets, tickets-api, Fafidess_Adm y Fafidess_Opr **siguen funcionando**.
- [ ] La lista de `appcmd list app` es la misma de C1, más `/toner`.
- [ ] En `C:\Respaldos\toner` de cada servidor están el `.bak` y el zip. En `C:\inetpub\wwwroot\toner` no hay
      ningún `.bak` ni `.zip`.
- [ ] En tu PC, reemplazar el acceso directo del escritorio por uno a la URL del servidor, y no volver a
      abrir la app local. **Dónde:** tu PC, PowerShell.

      ```powershell
      Remove-Item "$env:USERPROFILE\Desktop\Control de Tóner.lnk" -ErrorAction SilentlyContinue
      Set-Content "$env:USERPROFILE\Desktop\Control de Tóner.url" "[InternetShortcut]`r`nURL=http://fafidess-cloud.iso.com.gt/toner/" -Encoding ASCII
      ```

> **Si desde la central sale 403:** IIS está viendo otra IP, por ejemplo la de un firewall o proxy. En
> `172.16.8.10`, abrí el log más reciente de `C:\inetpub\logs\LogFiles\W3SVC*\`, buscá la línea de `/toner`
> y mirá la columna **c-ip**. Esa es la IP que va en `web.config`.

---

## PARTE E — Actualizar la app más adelante

**1. Dónde:** tu PC, carpeta del proyecto. Genera un zip nuevo en el Escritorio. Lo normal es el paquete de
**solo cambios**: `-Desde` lleva el commit que está instalado en el servidor (lo dice
`C:\inetpub\wwwroot\toner\version.txt`; los paquetes anteriores al 14/12/2026 no lo traen: ese servidor tenía
`de2b1b2`).

```powershell
powershell -ExecutionPolicy Bypass -File scripts\empaquetar.ps1 -Desde de2b1b2    # <<< commit del servidor
```

Sale `control-toner_cambios_DDMMAA.zip`, con `toner\` (solo los archivos que cambiaron) y `CAMBIOS.txt`, que
lista los archivos y dice si hay cambios en la base de datos. No lleva `Sql\`, `web.config` ni
`appsettings.Production.json`. Sin `-Desde` sale el paquete completo `control-toner_DDMMAA.zip` (instalación
desde cero, Partes A–D). Los pasos de abajo sirven igual para los dos: solo cambia el nombre del zip.

**2. Dónde:** `172.16.8.20`, SSMS. Respaldo de la base. **Solo es obligatorio si `CAMBIOS.txt` dice «HAY
MIGRACIONES NUEVAS»**, aunque nunca está de más.

```sql
DECLARE @f nvarchar(300) = N'C:\Respaldos\toner\ControlToner_' + FORMAT(SYSDATETIME(), 'yyyyMMdd_HHmm') + N'.bak';
BACKUP DATABASE ControlToner TO DISK = @f WITH COPY_ONLY, INIT, CHECKSUM;
```

**3. Dónde:** `172.16.8.10`, PowerShell como administrador, con el zip nuevo copiado a `C:\Respaldos\toner`.

```powershell
$zip   = 'C:\Respaldos\toner\control-toner_cambios_DDMMAA.zip'  # <<< el zip nuevo
$nuevo = 'C:\Respaldos\toner\control-toner_cambios_DDMMAA'
$app   = 'C:\inetpub\wwwroot\toner'
$copia = 'C:\Respaldos\toner\app_' + (Get-Date -Format 'yyyyMMdd_HHmm')

Expand-Archive $zip -DestinationPath $nuevo
robocopy $app $copia /E                                          # respaldo de la versión actual
Set-Content "$app\app_offline.htm" '<h2>Actualizando Control de Tóner, volvé en un minuto…</h2>' -Encoding UTF8
Start-Sleep 5
robocopy "$nuevo\toner" $app /E /XF appsettings.Production.json web.config app_offline.htm /XD logs
Remove-Item "$app\app_offline.htm"
```

Notas:

- `app_offline.htm` apaga la app mientras se copian los archivos.
- `/XF` conserva el `appsettings.Production.json` (con la clave) y el `web.config` (con la IP) que ya
  están en el servidor.
- Con el paquete de solo cambios, robocopy reemplaza únicamente los archivos que trae; el resto queda igual.
- Al terminar, `C:\inetpub\wwwroot\toner\version.txt` dice el commit nuevo: es el que va en `-Desde` la
  próxima vez.

✅ Abrir http://localhost/toner/ en el servidor y después desde la central.

**Para volver a la versión anterior:**

```powershell
robocopy $copia $app /E
```

---

## PARTE F — Respaldo periódico de la base

**Dónde:** `172.16.8.20`. SQL Server 2022 (no Express) tiene **SQL Server Agent**: conviene programar un
trabajo semanal con el `BACKUP` del paso E2, siempre a `C:\Respaldos\toner`.

Si no, corré ese mismo comando a mano una vez por semana y copiá el `.bak` fuera del servidor.

---

## Errores frecuentes

| Síntoma | Causa probable |
|---|---|
| **500.19** al abrir `/toner` | Falta el desbloqueo de `ipSecurity` (C4), falta *IP and Domain Restrictions* (C3) o falta el Hosting Bundle (C2). |
| **500.30** "ASP.NET Core app failed to start" | No conecta a SQL: revisar la clave en `appsettings.Production.json`, B5 (puerto 1433, modo mixto) y los permisos (B4). Activar `stdoutLogEnabled` para ver el detalle. |
| **500.0 / 502.5** | El grupo `toner` no está en "Sin código administrado", o falta el runtime 10 (`dotnet --list-runtimes`). |
| **403 Prohibido** desde la central | La IP en `web.config` no es la que ve IIS: mirar **c-ip** en el log de IIS (Parte D). |
| **Abre desde el celular con datos** | La regla de IP no se aplicó: confirmar `allowUnlisted="false"` en `web.config` y que C3/C4 estén hechos. |
| La página sale **sin estilos** o en blanco, con errores 404 en F12 | `/toner` no se creó como **aplicación** (C6), sino como carpeta o directorio virtual. |
| Aparece **otra aplicación** o un 404 de otro sistema | El `web.config` de la raíz del sitio tiene reglas de *URL Rewrite* que se heredan a `/toner`. Agregar una condición que excluya `^toner` en esas reglas, sin cambiar nada más. |
| Abajo aparece *"Reconectando…"* seguido | WebSockets no está activo (C3), o un proxy corta conexiones largas. |
| Después de reiniciar IIS sale "error inesperado" una vez | Normal: la sesión anterior se cerró. Recargar la página. |
