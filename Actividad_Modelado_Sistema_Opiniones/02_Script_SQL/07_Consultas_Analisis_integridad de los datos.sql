USE SistemaOpinionesDW;
GO

SELECT
    COUNT(*) AS TotalOpiniones,
    SUM(CASE WHEN C.IdCliente IS NULL AND F.IdCliente IS NOT NULL
        THEN 1 ELSE 0 END) AS ClientesNoEncontrados,
    SUM(CASE WHEN P.IdProducto IS NULL
        THEN 1 ELSE 0 END) AS ProductosNoEncontrados,
    SUM(CASE WHEN S.IdFuente IS NULL
        THEN 1 ELSE 0 END) AS FuentesNoEncontradas,
    SUM(CASE WHEN D.IdFecha IS NULL
        THEN 1 ELSE 0 END) AS FechasNoEncontradas
FROM FactOpiniones F
LEFT JOIN DimClientes C ON F.IdCliente = C.IdCliente
LEFT JOIN DimProductos P ON F.IdProducto = P.IdProducto
LEFT JOIN DimFuentes S ON F.IdFuente = S.IdFuente
LEFT JOIN DimFecha D ON F.IdFecha = D.IdFecha;