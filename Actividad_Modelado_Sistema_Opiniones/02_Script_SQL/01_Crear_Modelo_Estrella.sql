-- CREACIÓN DEL MODELO ESTRELLA
-- Sistema de Análisis de Opiniones de Clientes

CREATE DATABASE SistemaOpinionesDW;
GO

USE SistemaOpinionesDW;
GO

-- 1. DIMENSIÓN CLIENTES
CREATE TABLE DimClientes (
    IdCliente INT PRIMARY KEY,
    Nombre VARCHAR(100),
    Email VARCHAR(150)
);
GO

-- 2. DIMENSIÓN PRODUCTOS
CREATE TABLE DimProductos (
    IdProducto INT PRIMARY KEY,
    Nombre VARCHAR(150),
    Categoria VARCHAR(100)
);
GO

-- 3. DIMENSIÓN FUENTES
CREATE TABLE DimFuentes (
    IdFuente INT PRIMARY KEY,
    TipoFuente VARCHAR(50)
);
GO

-- 4. DIMENSIÓN FECHA
CREATE TABLE DimFecha (
    IdFecha INT PRIMARY KEY,
    Fecha DATE NOT NULL,
    Dia INT,
    Mes INT,
    Trimestre INT,
    Anio INT
);
GO

-- 5. TABLA DE HECHOS
CREATE TABLE FactOpiniones (
    IdHecho INT IDENTITY(1,1) PRIMARY KEY,
    IdOpinion INT NOT NULL,
    IdCliente INT NULL,
    IdProducto INT NOT NULL,
    IdFuente INT NOT NULL,
    IdFecha INT NOT NULL,
    Comentario VARCHAR(MAX),
    Clasificacion VARCHAR(20),
    PuntajeSatisfaccion DECIMAL(5,2),

    CONSTRAINT FK_Fact_Clientes
        FOREIGN KEY (IdCliente)
        REFERENCES DimClientes(IdCliente),

    CONSTRAINT FK_Fact_Productos
        FOREIGN KEY (IdProducto)
        REFERENCES DimProductos(IdProducto),

    CONSTRAINT FK_Fact_Fuentes
        FOREIGN KEY (IdFuente)
        REFERENCES DimFuentes(IdFuente),

    CONSTRAINT FK_Fact_Fecha
        FOREIGN KEY (IdFecha)
        REFERENCES DimFecha(IdFecha),

    CONSTRAINT UQ_Fact_IdOpinion
        UNIQUE (IdOpinion),

    CONSTRAINT CK_Fact_Clasificacion
        CHECK (Clasificacion IS NULL OR Clasificacion IN ('Positiva', 'Negativa', 'Neutra')),

    CONSTRAINT CK_Fact_Puntaje
        CHECK (PuntajeSatisfaccion IS NULL OR PuntajeSatisfaccion BETWEEN 0 AND 5)
);
GO