# ADR 0002: capas limpias, con las invariantes en la base de datos

Estado: aceptada · 26 de diciembre de 2026

## Decisión

```
Api  ──►  Application  ──►  Domain
 │             ▲
 └──►  Infrastructure
```

- **Domain**: reglas puras, sin dependencias (identificador, contraseña, textos, avatar, niveles).
- **Application**: contratos, puertos y `AccountService`, el único caso de uso que coordina varias piezas.
- **Infrastructure**: PostgreSQL, migraciones y hash de contraseñas.
- **Api**: HTTP, sesiones, límites de peticiones y archivos estáticos.

Los endpoints llaman al puerto directamente cuando no hay nada que coordinar. No hay servicios que solo reenvíen la
llamada, ni MediatR, ni repositorios genéricos.

## Dónde vive cada regla

Una regla va en SQL si **dos peticiones simultáneas podrían romperla**: «siempre queda un administrador», «un cupón no se
cobra dos veces», «solo un miembro activo publica». Comprobarla en C# dejaría una ventana entre la lectura y la escritura.
Lo que depende solo de un valor (longitudes, niveles, formato) va en Domain.

## Permisos

El proceso web se conecta como `heyuni_runtime`, que solo puede ejecutar funciones y leer, bajo RLS, los datos académicos
propios. No puede escribir en ninguna tabla. Se defiende en tres puntos:

1. Las migraciones conceden `EXECUTE` función por función.
2. `RuntimeIdentityGuard` impide arrancar con un usuario privilegiado.
3. Una prueba recorre el catálogo y falla si aparece un permiso de escritura en cualquier tabla.

## Consecuencias

Las reglas críticas no se prueban con dobles en memoria: hace falta un PostgreSQL real, y por eso las pruebas de
integración pesan más que las unitarias.
