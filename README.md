# Sistema de Análisis de Opiniones de Clientes

## 1. Descripción del proyecto

El Sistema de Análisis de Opiniones de Clientes es un proyecto orientado a la extracción, transformación y carga de datos (ETL), cuyo propósito es recopilar opiniones provenientes de diferentes fuentes, procesarlas y almacenarlas para facilitar su análisis.

El proyecto utiliza un proceso ETL desarrollado en C# con .NET y SQL Server como sistema de gestión de bases de datos.

## 2. Objetivo general

Desarrollar un sistema que permita recopilar, integrar y organizar opiniones de clientes provenientes de distintas fuentes de datos, almacenándolas en una base de datos transaccional y en un almacén de datos (Data Warehouse) para su posterior análisis.

## 3. Tecnologías utilizadas

- C#
- .NET Worker Service
- Microsoft SQL Server
- SQL Server Management Studio (SSMS)
- Git y GitHub
- Visual Studio

## 4. Arquitectura del proyecto

El sistema está compuesto por los siguientes elementos:

- **Extractores:** obtienen información de diferentes fuentes de datos.
- **Modelos:** representan las estructuras de los datos utilizados.
- **Interfaces:** definen los contratos de los componentes.
- **Configuración:** administra los parámetros y conexiones del sistema.
- **Worker ETL:** coordina la ejecución del proceso de extracción, transformación y carga.
- **SQL Server:** almacena los datos transaccionales y analíticos.

## 5. Fuentes de datos

El proceso ETL contempla las siguientes fuentes:

- Archivos CSV.
- Base de datos SQL Server.
- Comentarios de redes sociales.
- Reseñas de sitios web.
- API JSONPlaceholder.

## 6. Bases de datos

El proyecto utiliza dos bases de datos:

### SistemaOpiniones

Base de datos transaccional que almacena la información de clientes, productos, fuentes de datos y opiniones.

### SistemaOpinionesDW

Almacén de datos que contiene las dimensiones y la tabla de hechos utilizadas para organizar la información con fines analíticos.

## 7. Estructura del repositorio

El repositorio contiene los siguientes componentes:

| Carpeta o archivo | Descripción |
|---|---|
| `Actividad_Modelado_Sistema_Opiniones` | Documentación del modelado dimensional, scripts SQL, evidencias e informe. |
| `Carga de la base de datos transaccional` | Scripts, consultas de validación y evidencias de la carga transaccional. |
| `Cargar de facts del almacén de datos` | Informe y script de carga incremental de hechos. |
| `ETL.SistemaOpiniones.Worker` | Código fuente del proceso ETL desarrollado en .NET. |
| `SQL` | Script de carga de las dimensiones del Data Warehouse. |
| `ETL.SistemaOpiniones.slnx` | Archivo de solución del proyecto. |

*La estructura se actualizará conforme avance la reorganización del repositorio.*

## 8. Servidor y conexiones

El proyecto fue desarrollado utilizando SQL Server.

**Servidor de desarrollo:**

`LMKG\SQLEXPRESS`

**Bases de datos:**

- `SistemaOpiniones`
- `SistemaOpinionesDW`

Las conexiones se administran mediante los archivos de configuración del proyecto.

## 9. Ejecución del proyecto

Para trabajar con el proyecto:

1. Clonar o descargar el repositorio.
2. Abrir la solución `ETL.SistemaOpiniones.slnx` en Visual Studio.
3. Verificar la configuración de conexión a SQL Server.
4. Comprobar que las bases de datos requeridas estén creadas.
5. Revisar y ejecutar los scripts SQL correspondientes.
6. Ejecutar el proyecto Worker ETL desde Visual Studio.

## 10. Documentación y evidencias

El repositorio incluye documentación de las actividades desarrolladas, scripts SQL, diagramas del modelo dimensional y evidencias de las operaciones realizadas.

Cada actividad dispone de sus propios archivos para facilitar la revisión del proceso y sus resultados.

## 11. Repositorio

Proyecto desarrollado como parte de las actividades académicas de la materia Electiva 1.
