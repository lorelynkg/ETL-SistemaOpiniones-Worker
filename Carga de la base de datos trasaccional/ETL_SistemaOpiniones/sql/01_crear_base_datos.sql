/* Sistema de Análisis de Opiniones - SQL Server */
IF DB_ID('SistemaOpiniones') IS NULL CREATE DATABASE SistemaOpiniones;
GO
USE SistemaOpiniones;
GO
IF OBJECT_ID('dbo.vw_ResumenOpiniones','V') IS NOT NULL DROP VIEW dbo.vw_ResumenOpiniones;
IF OBJECT_ID('dbo.usp_ResumenCarga','P') IS NOT NULL DROP PROCEDURE dbo.usp_ResumenCarga;
IF OBJECT_ID('dbo.Opiniones','U') IS NOT NULL DROP TABLE dbo.Opiniones;
IF OBJECT_ID('dbo.FuenteDatos','U') IS NOT NULL DROP TABLE dbo.FuenteDatos;
IF OBJECT_ID('dbo.Productos','U') IS NOT NULL DROP TABLE dbo.Productos;
IF OBJECT_ID('dbo.Clientes','U') IS NOT NULL DROP TABLE dbo.Clientes;
GO
CREATE TABLE dbo.Clientes (
 IdCliente INT NOT NULL PRIMARY KEY,
 Nombre VARCHAR(100) NOT NULL,
 Email VARCHAR(150) NULL
);
CREATE TABLE dbo.Productos (
 IdProducto INT NOT NULL PRIMARY KEY,
 Nombre VARCHAR(150) NOT NULL,
 Categoria VARCHAR(100) NULL
);
CREATE TABLE dbo.FuenteDatos (
 IdFuente INT NOT NULL PRIMARY KEY,
 TipoFuente VARCHAR(50) NOT NULL,
 FechaCarga DATETIME NOT NULL
);
CREATE TABLE dbo.Opiniones (
 IdOpinion INT NOT NULL PRIMARY KEY,
 IdCliente INT NULL,
 IdProducto INT NOT NULL,
 IdFuente INT NOT NULL,
 Fecha DATETIME NOT NULL,
 Comentario VARCHAR(MAX) NOT NULL,
 Clasificacion VARCHAR(20) NULL,
 PuntajeSatisfaccion DECIMAL(5,2) NULL,
 CONSTRAINT CK_Opiniones_Clasificacion CHECK (Clasificacion IS NULL OR Clasificacion IN ('Positiva','Negativa','Neutra')),
 CONSTRAINT CK_Opiniones_Puntaje CHECK (PuntajeSatisfaccion IS NULL OR PuntajeSatisfaccion BETWEEN 0 AND 5),
 CONSTRAINT FK_Opiniones_Clientes FOREIGN KEY (IdCliente) REFERENCES dbo.Clientes(IdCliente),
 CONSTRAINT FK_Opiniones_Productos FOREIGN KEY (IdProducto) REFERENCES dbo.Productos(IdProducto),
 CONSTRAINT FK_Opiniones_FuenteDatos FOREIGN KEY (IdFuente) REFERENCES dbo.FuenteDatos(IdFuente)
);
GO
CREATE OR ALTER VIEW dbo.vw_ResumenOpiniones AS
SELECT p.IdProducto, p.Nombre AS Producto, COUNT(o.IdOpinion) AS TotalOpiniones,
 SUM(CASE WHEN o.Clasificacion='Positiva' THEN 1 ELSE 0 END) AS Positivas,
 SUM(CASE WHEN o.Clasificacion='Negativa' THEN 1 ELSE 0 END) AS Negativas,
 SUM(CASE WHEN o.Clasificacion='Neutra' THEN 1 ELSE 0 END) AS Neutras,
 CAST(AVG(o.PuntajeSatisfaccion) AS DECIMAL(5,2)) AS PromedioSatisfaccion
FROM dbo.Productos p LEFT JOIN dbo.Opiniones o ON o.IdProducto=p.IdProducto
GROUP BY p.IdProducto,p.Nombre;
GO
CREATE OR ALTER PROCEDURE dbo.usp_ResumenCarga AS
BEGIN
 SET NOCOUNT ON;
 SELECT 'Clientes' AS Tabla, COUNT(*) AS Registros FROM dbo.Clientes
 UNION ALL SELECT 'Productos',COUNT(*) FROM dbo.Productos
 UNION ALL SELECT 'FuenteDatos',COUNT(*) FROM dbo.FuenteDatos
 UNION ALL SELECT 'Opiniones',COUNT(*) FROM dbo.Opiniones;
END;
GO
