USE SistemaOpiniones;
GO

SELECT TOP 10 *
FROM dbo.vw_ResumenOpiniones
ORDER BY TotalOpiniones DESC;