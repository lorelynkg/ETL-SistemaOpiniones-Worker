USE SistemaOpiniones;
GO
-- 1. Cantidad de registros por tabla
EXEC dbo.usp_ResumenCarga;
GO
-- 2. Verificar opiniones con cliente inexistente (debe devolver 0)
SELECT COUNT(*) AS OpinionesConClienteInexistente FROM dbo.Opiniones o
LEFT JOIN dbo.Clientes c ON c.IdCliente=o.IdCliente
WHERE o.IdCliente IS NOT NULL AND c.IdCliente IS NULL;
GO
-- 3. Verificar opiniones con producto inexistente (debe devolver 0)
SELECT COUNT(*) AS OpinionesConProductoInexistente FROM dbo.Opiniones o
LEFT JOIN dbo.Productos p ON p.IdProducto=o.IdProducto WHERE p.IdProducto IS NULL;
GO
-- 4. Verificar opiniones con fuente inexistente (debe devolver 0)
SELECT COUNT(*) AS OpinionesConFuenteInexistente FROM dbo.Opiniones o
LEFT JOIN dbo.FuenteDatos f ON f.IdFuente=o.IdFuente WHERE f.IdFuente IS NULL;
GO
-- 5. Resumen de opiniones por clasificación
SELECT Clasificacion, COUNT(*) AS Total FROM dbo.Opiniones GROUP BY Clasificacion ORDER BY Total DESC;
GO
-- 6. Vista de satisfacción por producto
SELECT TOP 20 * FROM dbo.vw_ResumenOpiniones ORDER BY TotalOpiniones DESC;
GO
-- 7. Comprobar duplicados por PK (debe no devolver filas)
SELECT IdOpinion, COUNT(*) AS Veces FROM dbo.Opiniones GROUP BY IdOpinion HAVING COUNT(*)>1;
GO
-- 8. Ver muestra de opiniones cargadas
SELECT TOP 25 * FROM dbo.Opiniones ORDER BY IdOpinion;
GO
