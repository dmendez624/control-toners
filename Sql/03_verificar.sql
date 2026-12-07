/* ============================================================================
   03 · Verificar que login_toner puede hacer lo que la app necesita (y nada más)
   Dónde:  servidor de base de datos 172.16.8.20, SSMS conectado como administrador, DESPUÉS de 01 y 02.
   No cambia nada: lo que prueba de escritura lo deshace (ROLLBACK).
   ============================================================================ */
SET NOCOUNT ON;
USE ControlToner;

EXECUTE AS LOGIN = N'login_toner';

SELECT SUSER_SNAME() AS Login, USER_NAME() AS UsuarioEnBase;

-- Permisos efectivos en la base (deben salir SELECT, INSERT, UPDATE, DELETE, CREATE TABLE, ALTER ANY SCHEMA…).
SELECT permission_name AS PermisoEnLaBase
FROM fn_my_permissions(NULL, 'DATABASE')
WHERE permission_name IN ('SELECT', 'INSERT', 'UPDATE', 'DELETE', 'CREATE TABLE', 'ALTER ANY SCHEMA', 'REFERENCES')
ORDER BY permission_name;

-- Lectura real.
SELECT COUNT(*) AS MovimientosVisibles FROM dbo.Movimiento;

-- Escritura y DDL (como en una migración), deshechos al final.
BEGIN TRAN;
    DECLARE @r int;
    EXEC @r = sp_getapplock @Resource = N'__EFMigrationsLock', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000;
    CREATE TABLE dbo.__prueba_permisos (Id int IDENTITY PRIMARY KEY, Texto nvarchar(20) NOT NULL);
    CREATE INDEX IX_prueba ON dbo.__prueba_permisos (Texto);
    INSERT dbo.__prueba_permisos (Texto) VALUES (N'ok');
    UPDATE dbo.__prueba_permisos SET Texto = N'ok2';
    DELETE dbo.__prueba_permisos;
    SELECT CASE WHEN @r >= 0 THEN N'OK' ELSE N'FALLÓ' END AS BloqueoMigracion,
           N'OK' AS CrearTablaEIndice_Insert_Update_Delete;
ROLLBACK;

-- Lo que NO debe poder hacer (debe salir 0 en ambas).
SELECT IS_SRVROLEMEMBER('sysadmin') AS EsSysadmin, IS_MEMBER('db_owner') AS EsDbOwner;

REVERT;

-- Desde fuera, visto como administrador: roles del usuario.
SELECT r.name AS RolDeLoginToner
FROM sys.database_role_members m
JOIN sys.database_principals r ON r.principal_id = m.role_principal_id
JOIN sys.database_principals u ON u.principal_id = m.member_principal_id
WHERE u.name = N'login_toner'
ORDER BY r.name;
