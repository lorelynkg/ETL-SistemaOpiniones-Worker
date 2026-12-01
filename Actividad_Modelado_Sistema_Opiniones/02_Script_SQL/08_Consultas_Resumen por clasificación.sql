USE SistemaOpinionesDW;
GO

SELECT
    Clasificacion,
    COUNT(*) AS TotalOpiniones,
    AVG(PuntajeSatisfaccion) AS PromedioSatisfaccion
FROM FactOpiniones
GROUP BY Clasificacion
ORDER BY TotalOpiniones DESC;