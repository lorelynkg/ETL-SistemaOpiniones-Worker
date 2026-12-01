"""ETL CSV -> SQL Server para Sistema de Análisis de Opiniones de Clientes.
Configurar DB_SERVER (ej. LMKG\\SQLEXPRESS) y opcionalmente DB_NAME.
"""
import os, re, csv, logging
from pathlib import Path
from datetime import datetime
import pandas as pd
import pyodbc

ROOT = Path(__file__).resolve().parent
DATA = Path(os.getenv('ETL_DATA_DIR', ROOT / 'datos'))
SERVER = os.getenv('DB_SERVER', r'LMKG\SQLEXPRESS')
DB = os.getenv('DB_NAME', 'SistemaOpiniones')
DRIVER = os.getenv('DB_DRIVER', 'ODBC Driver 17 for SQL Server')
logging.basicConfig(filename=ROOT/'logs'/'etl.log', level=logging.INFO, format='%(asctime)s %(levelname)s %(message)s')


def connect():
    # Windows Authentication; para SQL auth, adaptar la cadena con credenciales seguras.
    cs = f'DRIVER={{{DRIVER}}};SERVER={SERVER};DATABASE={DB};Trusted_Connection=yes;TrustServerCertificate=yes;'
    return pyodbc.connect(cs, autocommit=False)

def read_csv(name):
    path = DATA / name
    if not path.exists(): raise FileNotFoundError(f'No se encontró el archivo: {path}')
    return pd.read_csv(path, dtype=str, keep_default_na=False, encoding='utf-8-sig')

def val(row, key):
    return str(row.get(key, '')).strip()

def integer(text):
    m = re.search(r'(\d+)$', str(text).strip())
    return int(m.group(1)) if m else None

def parse_date(text):
    return pd.to_datetime(text, errors='coerce').to_pydatetime() if text else None

def classify(text):
    t = (text or '').lower()
    positive = ['excelente','perfecto','recomendable','buena','bueno','genial','rápido','rapido','me encanta','satisfecho','gran relación','gran relacion']
    negative = ['mala','malo','defectuoso','roto','rompió','rompio','no recomiendo','pésimo','pesimo','tarde','decepcion','falló','fallo','problema']
    p, n = any(x in t for x in positive), any(x in t for x in negative)
    return 'Positiva' if p and not n else ('Negativa' if n and not p else 'Neutra')

def run():
    stats = {'procesados':0, 'insertados':0, 'rechazados':0, 'duplicados':0}
    errors=[]
    cn=connect(); cur=cn.cursor()
    try:
        # Cargar dimensiones primero; filas existentes no se duplican.
        for r in read_csv('clients.csv').to_dict('records'):
            stats['procesados']+=1
            try:
                i=integer(val(r,'IdCliente')); name=val(r,'Nombre')
                if not i or not name: raise ValueError('IdCliente/Nombre obligatorio')
                cur.execute("IF NOT EXISTS (SELECT 1 FROM dbo.Clientes WHERE IdCliente=?) INSERT dbo.Clientes(IdCliente,Nombre,Email) VALUES(?,?,?)", i,i,name,val(r,'Email') or None)
                if cur.rowcount: stats['insertados']+=1
                else: stats['duplicados']+=1
            except Exception as e: stats['rechazados']+=1; errors.append(f"clients.csv: {e}")
        for r in read_csv('products.csv').to_dict('records'):
            stats['procesados']+=1
            try:
                i=integer(val(r,'IdProducto')); name=val(r,'Nombre'); cat=val(r,'Categoría') or val(r,'Categoria')
                if not i or not name: raise ValueError('IdProducto/Nombre obligatorio')
                cur.execute("IF NOT EXISTS (SELECT 1 FROM dbo.Productos WHERE IdProducto=?) INSERT dbo.Productos(IdProducto,Nombre,Categoria) VALUES(?,?,?)", i,i,name,cat or None)
                if cur.rowcount: stats['insertados']+=1
                else: stats['duplicados']+=1
            except Exception as e: stats['rechazados']+=1; errors.append(f"products.csv: {e}")
        # Registrar fuentes originales, normalizando F001 -> 1.
        for r in read_csv('fuente_datos.csv').to_dict('records'):
            stats['procesados']+=1
            try:
                i=integer(val(r,'IdFuente')); typ=val(r,'TipoFuente'); dt=parse_date(val(r,'FechaCarga'))
                if not i or not typ or not dt: raise ValueError('IdFuente, TipoFuente o FechaCarga inválido')
                cur.execute("IF NOT EXISTS (SELECT 1 FROM dbo.FuenteDatos WHERE IdFuente=?) INSERT dbo.FuenteDatos(IdFuente,TipoFuente,FechaCarga) VALUES(?,?,?)", i,i,typ,dt)
                if cur.rowcount: stats['insertados']+=1
                else: stats['duplicados']+=1
            except Exception as e: stats['rechazados']+=1; errors.append(f"fuente_datos.csv: {e}")
        # Fuentes funcionales para relacionar cada origen. IDs reservados desde 1001.
        source_types=['EncuestaInterna','Web','Instagram','Twitter','RedSocial']
        for j,typ in enumerate(source_types,1001):
            cur.execute("IF NOT EXISTS (SELECT 1 FROM dbo.FuenteDatos WHERE TipoFuente=?) INSERT dbo.FuenteDatos(IdFuente,TipoFuente,FechaCarga) VALUES(?,?,GETDATE())", typ,j,typ)
        cn.commit()
        cur.execute('SELECT IdFuente,TipoFuente FROM dbo.FuenteDatos')
        source_by_type={str(row.TipoFuente).lower():row.IdFuente for row in cur.fetchall()}
        # Ensure placeholder dimension records only for IDs present in input, without inventing personal details.
        def ensure_client(cid):
            if cid is None: return None
            cur.execute('SELECT 1 FROM dbo.Clientes WHERE IdCliente=?',cid)
            if not cur.fetchone(): cur.execute('INSERT dbo.Clientes(IdCliente,Nombre,Email) VALUES(?,?,NULL)',cid,f'Cliente externo {cid}')
            return cid
        def ensure_product(pid):
            if pid is None: return None
            cur.execute('SELECT 1 FROM dbo.Productos WHERE IdProducto=?',pid)
            if not cur.fetchone(): cur.execute('INSERT dbo.Productos(IdProducto,Nombre,Categoria) VALUES(?,?,?)',pid,f'Producto externo {pid}','Sin clasificar')
            return pid
        opinions=[]
        # Surveys: original IDs 1..; source external client/product IDs are preserved as IDs and placeholder dims are created if needed.
        for r in read_csv('surveys_part1.csv').to_dict('records'):
            stats['procesados']+=1
            try:
                oid=integer(val(r,'IdOpinion')); cid=integer(val(r,'IdCliente')); pid=integer(val(r,'IdProducto'))
                dt=parse_date(val(r,'Fecha')); comment=val(r,'Comentario'); clas=val(r,'Clasificación'); score=pd.to_numeric(val(r,'PuntajeSatisfacción'),errors='coerce')
                if not oid or not pid or not dt or not comment: raise ValueError('ID, producto, fecha y comentario son obligatorios/válidos')
                # Keep IDs unique across the three source files.
                cid=ensure_client(cid); pid=ensure_product(pid)
                fid=source_by_type.get('encuestainterna')
                if not fid: raise ValueError('No existe fuente EncuestaInterna')
                if clas not in ('Positiva','Negativa','Neutra'): clas=classify(comment)
                score=float(score) if pd.notna(score) and 0<=float(score)<=5 else None
                opinions.append((oid,cid,pid,fid,dt,comment,clas,score))
            except Exception as e: stats['rechazados']+=1; errors.append(f"surveys_part1.csv {val(r,'IdOpinion')}: {e}")
        for fname, prefix, sourcefn in [('web_reviews.csv',100000,'Web'),('social_comments.csv',200000,None)]:
            for r in read_csv(fname).to_dict('records'):
                stats['procesados']+=1
                try:
                    rawid=val(r,'IdReview') if fname.startswith('web') else val(r,'IdComment')
                    oid=prefix+(integer(rawid) or 0)
                    cid=integer(val(r,'IdCliente')); pid=integer(val(r,'IdProducto'))
                    dt=parse_date(val(r,'Fecha')); comment=val(r,'Comentario')
                    if not pid or not dt or not comment: raise ValueError('producto, fecha y comentario son obligatorios/válidos')
                    cid=ensure_client(cid) if cid is not None else None
                    pid=ensure_product(pid)
                    typ=sourcefn or val(r,'Fuente') or 'RedSocial'
                    fid=source_by_type.get(typ.lower(), source_by_type.get('redsocial'))
                    if fname.startswith('web'):
                        rating=pd.to_numeric(val(r,'Rating'),errors='coerce')
                        score=float(rating) if pd.notna(rating) and 0<=float(rating)<=5 else None
                        clas=classify(comment)
                    else: score=None; clas=classify(comment)
                    opinions.append((oid,cid,pid,fid,dt,comment,clas,score))
                except Exception as e: stats['rechazados']+=1; errors.append(f"{fname} {rawid}: {e}")
        # Insert opinions idempotently; PK prevents duplicate IDs on repeated execution.
        for row in opinions:
            try:
                cur.execute('SELECT 1 FROM dbo.Opiniones WHERE IdOpinion=?',row[0])
                if cur.fetchone(): stats['duplicados']+=1; continue
                cur.execute('INSERT dbo.Opiniones(IdOpinion,IdCliente,IdProducto,IdFuente,Fecha,Comentario,Clasificacion,PuntajeSatisfaccion) VALUES(?,?,?,?,?,?,?,?)',row)
                stats['insertados']+=1
            except Exception as e: stats['rechazados']+=1; errors.append(f'Opinión {row[0]}: {e}')
        cn.commit()
        print('\n=== RESUMEN DEL PROCESO ETL ===')
        for k,v in stats.items(): print(f'{k.capitalize()}: {v}')
        print('Opiniones actualmente en BD:', cur.execute('SELECT COUNT(*) FROM dbo.Opiniones').fetchone()[0])
        print('Estado: finalizado con incidencias' if errors else 'Estado: finalizado correctamente')
        if errors:
            with open(ROOT/'logs'/'rechazados.log','a',encoding='utf-8') as f:
                f.write('\n'.join(errors)+'\n')
            print(f'Detalle de errores: {ROOT / "logs" / "rechazados.log"}')
        logging.info('Resumen ETL: %s; errores=%s',stats,len(errors))
    except Exception:
        cn.rollback(); logging.exception('Fallo fatal del ETL'); raise
    finally:
        cur.close(); cn.close()

if __name__=='__main__':
    try: run()
    except Exception as exc:
        print(f'ERROR FATAL: {exc}')
        print('Verifique SQL Server, el script SQL, el driver ODBC y la configuración DB_SERVER.')
        raise
