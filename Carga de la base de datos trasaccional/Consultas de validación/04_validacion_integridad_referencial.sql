USE SistemaOpiniones;
GO

SELECT COUNT(*) AS ProductosInexistentes
FROM dbo.Opiniones o
LEFT JOIN dbo.Productos p
    ON o.IdProducto = p.IdProducto
WHERE p.IdProducto IS NULL;

SELECT COUNT(*) AS FuentesInexistentes
FROM dbo.Opiniones o
LEFT JOIN dbo.FuenteDatos f
    ON o.IdFuente = f.IdFuente
WHERE f.IdFuente IS NULL;