PROYECTO ETL - SISTEMA DE ANÁLISIS DE OPINIONES DE CLIENTES

ARCHIVOS
- sql/01_crear_base_datos.sql: crea BD, tablas con PK/FK, restricciones, vista y procedimiento almacenado.
- etl.py: carga dimensiones y opiniones desde los seis CSV; valida campos, fechas, puntuación, clasifica comentarios y evita duplicados.
- sql/02_consultas_validacion.sql: consultas de validación (más de las cinco solicitadas).
- datos/: archivos CSV del proyecto.
- logs/: logs de ejecución y filas rechazadas.

PASOS EN WINDOWS / SQL SERVER MANAGEMENT STUDIO
1. Abrir sql/01_crear_base_datos.sql en SSMS y ejecutar todo.
2. Instalar Python 3.10+ y Microsoft ODBC Driver 17 o 18 for SQL Server.
3. Abrir CMD en esta carpeta y ejecutar: py -m pip install -r requirements.txt
4. Si tu instancia SQL Server es LMKG\SQLEXPRESS, no cambies nada. Si es diferente, en CMD ejecuta antes:
   set DB_SERVER=TU_EQUIPO\SQLEXPRESS
5. Ejecutar: py etl.py
6. Abrir sql/02_consultas_validacion.sql en SSMS y ejecutar todo.
7. En SSMS, abrir SistemaOpiniones > Tables y hacer clic derecho en dbo.Clientes, dbo.Productos, dbo.FuenteDatos y dbo.Opiniones > Select Top 1000 Rows. Tomar capturas como evidencia.

NOTAS DE INTEGRIDAD
- La carga de dimensiones ocurre antes de las opiniones para respetar las FK.
- Los identificadores externos de cliente/producto que no existen en los CSV maestros se registran como placeholders ('Cliente externo N' / 'Producto externo N') para preservar el dato de origen sin inventar nombre personal o categoría real.
- Las opiniones sin cliente (por ejemplo, comentarios sociales anónimos) permiten IdCliente NULL; producto y fuente deben existir.
- IDs de opiniones de web y redes se desplazan a rangos 100000+ y 200000+ para evitar colisiones con encuestas.
- La ejecución es idempotente respecto a las PK: no vuelve a insertar IDs existentes.
- Si la BD ya contiene tablas y datos, el script SQL de creación las elimina y recrea. Ejecutarlo antes del ETL, no después de cargar datos.
