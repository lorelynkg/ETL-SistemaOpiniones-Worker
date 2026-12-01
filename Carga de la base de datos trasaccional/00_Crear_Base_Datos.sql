USE master;
GO

IF DB_ID('SistemaOpiniones') IS NULL
BEGIN
    CREATE DATABASE SistemaOpiniones;
END;
GO