@echo off
setlocal
rem ============================================================
rem  Control de Toner - inicia la app local y abre el navegador
rem  Uso:  "Control de Toner.bat"              (normal)
rem        "Control de Toner.bat" actualizar   (vuelve a publicar tras cambios en el codigo)
rem ============================================================
title Control de Toner
cd /d "%~dp0"
set "URL=http://localhost:5171"
set "SERVICIO=MSSQL$SQLEXPRESS"
set "APP=%~dp0publish\ControlToner.exe"

rem --- 1. SQL Server Express (su inicio es Manual) -------------------------
sc query "%SERVICIO%" | find "RUNNING" >nul
if errorlevel 1 (
    echo Iniciando SQL Server Express...
    net start "%SERVICIO%" >nul 2>&1
    if errorlevel 1 (
        echo Se necesitan permisos de administrador para iniciar SQL Server. Acepta el aviso de Windows.
        powershell -NoProfile -Command "Start-Process sc.exe -ArgumentList 'start','%SERVICIO%' -Verb RunAs -Wait -WindowStyle Hidden"
        timeout /t 5 /nobreak >nul
    )
    sc query "%SERVICIO%" | find "RUNNING" >nul
    if errorlevel 1 (
        echo.
        echo No se pudo iniciar SQL Server Express ^(%SERVICIO%^).
        echo Inicialo desde "Servicios" de Windows y vuelve a abrir este archivo.
        pause
        exit /b 1
    )
)

rem --- 2. Si la app ya esta abierta, solo abrir el navegador ---------------
powershell -NoProfile -Command "try { (Invoke-WebRequest '%URL%' -UseBasicParsing -TimeoutSec 2) | Out-Null; exit 0 } catch { exit 1 }"
if not errorlevel 1 (
    start "" "%URL%"
    exit /b 0
)

rem --- 3. Publicar la primera vez (o si se pide "actualizar") --------------
if /i "%~1"=="actualizar" if exist "%~dp0publish" rmdir /s /q "%~dp0publish"
if not exist "%APP%" (
    echo Preparando la aplicacion por primera vez, espera un momento...
    dotnet publish "%~dp0src\ControlToner\ControlToner.csproj" -c Release -o "%~dp0publish" --nologo -v q
    if errorlevel 1 (
        echo.
        echo Error al compilar la aplicacion. Revisa que el SDK de .NET 10 este instalado.
        pause
        exit /b 1
    )
)

rem --- 4. Iniciar la app (ventana minimizada) y abrir el navegador ---------
echo Iniciando Control de Toner...
start "Control de Toner - NO CERRAR (cierra esta ventana para apagar la app)" /min /d "%~dp0publish" "%APP%" --urls "%URL%"

powershell -NoProfile -Command "for ($i = 0; $i -lt 60; $i++) { try { (Invoke-WebRequest '%URL%' -UseBasicParsing -TimeoutSec 2) | Out-Null; exit 0 } catch { Start-Sleep -Milliseconds 500 } }; exit 1"
if errorlevel 1 (
    echo La aplicacion no respondio. Revisa la ventana minimizada "Control de Toner" para ver el error.
    pause
    exit /b 1
)
start "" "%URL%"
exit /b 0
