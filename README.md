# HeyUni

[![CI](https://github.com/mostfinestwoom/HeyUni/actions/workflows/ci.yml/badge.svg)](https://github.com/mostfinestwoom/HeyUni/actions/workflows/ci.yml)

Comunidades académicas entre universidades. Un estudiante plantea una duda, otros la resuelven, y cada aporte llena la
cuota de energía del día. Quien tiene matrícula ve además su avance por materia y canjea sus logros por artículos.

![Pantalla de acceso con el árbol dibujado por código](docs/img/acceso.jpg)

| Comunidad | Credencial |
| --- | --- |
| ![Publicaciones e informe de la jornada](docs/img/comunidad.jpg) | ![Editor de avatares](docs/img/credencial.jpg) |

**C# 14 y .NET 10, PostgreSQL 18, HTML, CSS y JavaScript sin framework.**

**Pruébalo en https://heyuni.onrender.com** con «Entrar como invitado». El servidor gratuito se duerme sin visitas y la
primera carga puede tardar. Así se publicó: [guía de despliegue](docs/despliegue.md).

## Ejecutar

Con Docker:

```powershell
docker compose up --build
```

Abre http://localhost:8080 y pulsa «Entrar como invitado».

En Windows sin Docker, con el SDK de .NET 10 y PostgreSQL instalados, este comando crea una base propia en `.local` y no
toca ninguna otra. Abre http://localhost:5080:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\dev.ps1
```

La API se explora en `/docs`.

## Cómo está hecho

```text
Navegador (wwwroot) ── HTTP/JSON ──> HeyUni.Api            endpoints, sesión, límites, cabeceras
                                        │
                                        ├─ HeyUni.Application   puertos y el servicio de cuentas
                                        │     └─ HeyUni.Domain  reglas de valores, sin dependencias
                                        └─ HeyUni.Infrastructure
                                              └─ Npgsql ──> funciones SQL ──> tablas
```

- **Las reglas que dependen de la concurrencia viven en SQL.** Dos personas canjean la última unidad a la vez, o dos
  administradores se degradan mutuamente: solo un bloqueo dentro de la transacción lo resuelve bien.
- **El servidor web no puede leer ni escribir tablas.** Su usuario de base de datos solo ejecuta funciones. Al arrancar lo
  comprueba y se niega a funcionar con un usuario más poderoso.
- **Sesiones que se pueden revocar.** El navegador guarda un token opaco en una cookie `HttpOnly`; la base, solo su hash.
  Cambiar la contraseña cierra las demás sesiones en la misma transacción.
- **El carnet sirve para entrar, no para mostrarse.** Los demás ven un alias. Ninguna respuesta de la API incluye el carnet,
  tampoco para moderadores, y a una comunidad cerrada se entra con un enlace, no buscando a la persona.
- **Repetir una petición no duplica el efecto.** Publicar y canjear llevan una clave de idempotencia.
- **Avatares, portadas y árbol son código.** Se calculan a partir de seis números o de una semilla; no hay imágenes.

Las decisiones y lo que se descartó en cada una están en [docs/adr](docs/adr).

## Pruebas

```powershell
powershell -ExecutionPolicy Bypass -File scripts\test.ps1
node --test "tests/web/*.mjs"
```

Levantan la API completa contra un PostgreSQL real que se borra al terminar. Cubren permisos entre comunidades, dos
canjes simultáneos de la última unidad, sesiones, CSRF, límites de intentos y privilegios del usuario web. Las de `tests/web` comprueban que
los avatares salen idénticos a los del prototipo en Java.

## Límites conocidos

- Sin correo: quien pierda la contraseña **y** su código de recuperación pierde la cuenta.
- El carnet no se verifica con la universidad: es una pista para revisar un caso, no una prueba de identidad.
- La lista de universidades viene de un directorio no oficial.
- Los límites de intentos se cuentan en memoria, así que suponen una sola instancia.
- La lista de comunidades abiertas muestra 50 como máximo.
- Los datos académicos son ficticios. No hay pantalla para cargar materias ni para borrar una cuenta.

## Origen

HeyUni evoluciona [SteamBeta](https://github.com/mostfinestwoom/SteamBeta), un prototipo de escritorio en Java. Conserva
su modelo de datos (por eso el esquema se llama `replica`) y reemplaza el resto.

La estética se inspira en *Lobotomy Corporation*, de Project Moon. Es un proyecto personal sin relación con el estudio y
no usa ninguno de sus recursos. Desarrollado con ayuda de Claude.
