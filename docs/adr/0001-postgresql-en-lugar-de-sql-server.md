# ADR 0001: conservar PostgreSQL en lugar de migrar a SQL Server

Estado: aceptada · 26 de diciembre de 2026

## Contexto

HeyUni nace de un prototipo en Java cuya lógica vive en 12 migraciones SQL: permisos por comunidad, cuotas,
moderación con auditoría, canje de puntos y aislamiento entre universidades. SQL Server es el motor más habitual en
equipos .NET, así que la pregunta era si convenía portar todo a T-SQL.

## Decisión

PostgreSQL 18, con las migraciones V1 a V12 **idénticas byte a byte** a las del prototipo. Todo cambio nuevo es una
migración añadida (V13 en adelante). Una prueba compara el SHA-256 de cada archivo heredado.

Acceso con Npgsql y Dapper, y migraciones con DbUp. Se descartó Evolve, compatible con el formato de Flyway, porque su
última versión es de 2023. No se usa EF Core: sin tablas que escribir desde C#, su seguimiento de cambios no aporta.

## Por qué no portar

No es una traducción de sintaxis, sino de comportamiento bajo concurrencia:

| Lo que se usa | Equivalente en SQL Server | Coste real |
| --- | --- | --- |
| `SECURITY DEFINER` con `search_path` fijo | Encadenamiento de propiedad o `EXECUTE AS` | Rediseñar permisos |
| `FOR SHARE` / `FOR UPDATE` | `HOLDLOCK`, `UPDLOCK` | Volver a demostrar cada carrera |
| Row Level Security con `set_config` | `SECURITY POLICY` con `SESSION_CONTEXT` | Reescribir políticas |
| `uuid[]`, `jsonb` | Parámetros de tabla, `FOR JSON` | Cambiar firmas y resultados |
| Índices únicos parciales | Índices filtrados | Bajo |

El alojamiento gratuito **no** decide: ambos motores tienen opciones. Decide el riesgo de reescribir reglas ya probadas
sin ganar ninguna función.

## Consecuencias

- El esquema se llama `replica`, su nombre histórico. Renombrarlo obligaría a reescribir todas las funciones.
- HeyUni no demuestra experiencia con T-SQL. Si un caso exigiera SQL Server, el cambio quedaría en
  `HeyUni.Infrastructure` y en las migraciones; la API y el frontend no se tocarían.
