USE SistemaOpiniones;
GO

SELECT COUNT(*) AS OpinionesSinCliente
FROM dbo.Opiniones
WHERE IdCliente IS NULL;