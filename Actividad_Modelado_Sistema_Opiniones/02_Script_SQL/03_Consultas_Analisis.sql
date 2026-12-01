USE SistemaOpinionesDW;
GO

SELECT
    P.Nombre AS Producto,
    P.Categoria,
    COUNT(F.IdOpinion) AS TotalOpiniones,
    AVG(F.PuntajeSatisfaccion) AS PromedioSatisfaccion
FROM FactOpiniones F
INNER JOIN DimProductos P
    ON F.IdProducto = P.IdProducto
GROUP BY
    P.Nombre,
    P.Categoria
ORDER BY TotalOpiniones DESC;