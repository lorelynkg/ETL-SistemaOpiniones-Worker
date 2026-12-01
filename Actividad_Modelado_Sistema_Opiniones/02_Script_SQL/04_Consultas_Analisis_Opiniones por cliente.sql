USE SistemaOpinionesDW;
GO

SELECT
    C.IdCliente,
    C.Nombre AS Cliente,
    COUNT(F.IdOpinion) AS TotalOpiniones,
    AVG(F.PuntajeSatisfaccion) AS PromedioSatisfaccion
FROM FactOpiniones F
INNER JOIN DimClientes C
    ON F.IdCliente = C.IdCliente
GROUP BY
    C.IdCliente,
    C.Nombre
ORDER BY TotalOpiniones DESC;