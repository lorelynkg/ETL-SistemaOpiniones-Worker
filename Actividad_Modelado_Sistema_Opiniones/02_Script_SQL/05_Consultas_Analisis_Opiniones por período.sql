USE SistemaOpinionesDW;
GO

SELECT
    D.Anio,
    D.Mes,
    COUNT(F.IdOpinion) AS TotalOpiniones,
    AVG(F.PuntajeSatisfaccion) AS PromedioSatisfaccion
FROM FactOpiniones F
INNER JOIN DimFecha D
    ON F.IdFecha = D.IdFecha
GROUP BY
    D.Anio,
    D.Mes
ORDER BY
    D.Anio,
    D.Mes;