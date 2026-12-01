USE SistemaOpinionesDW;
GO

SELECT
    S.TipoFuente,
    COUNT(F.IdOpinion) AS TotalOpiniones,
    AVG(F.PuntajeSatisfaccion) AS PromedioSatisfaccion
FROM FactOpiniones F
INNER JOIN DimFuentes S
    ON F.IdFuente = S.IdFuente
GROUP BY
    S.TipoFuente
ORDER BY TotalOpiniones DESC;