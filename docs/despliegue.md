# Publicar HeyUni con Neon y Render

Así está publicado https://heyuni.onrender.com. La imagen y las migraciones se prueban en cada commit, y el dueño de la base en las pruebas no es superusuario, igual que en Neon.

## 1. Base de datos en Neon

1. Crea un proyecto con PostgreSQL 18.
2. Copia la conexión **directa**, no la que incluye `-pooler`: HeyUni fija la zona horaria al conectar y ya mantiene su
   propio grupo de conexiones.
3. Escribe las tres cadenas en formato .NET. La primera usa el usuario que creó Neon; las otras dos, una contraseña larga
   que inventes para cada una (el primer comando crea esos usuarios).

```text
Host=ep-ejemplo.neon.tech;Database=neondb;Username=USUARIO;Password=CLAVE;SSL Mode=VerifyFull
```

Si la contraseña de Neon da el error `28P01`, comprueba que la cadena se copió de la rama correcta y con su botón. Evita `;` y
comillas en las que inventes: un `;` corta la cadena.

## 2. Preparar el esquema desde tu PC

```powershell
$env:ConnectionStrings__Admin    = 'Host=...;Database=neondb;Username=neondb_owner;Password=...;SSL Mode=VerifyFull'
$env:ConnectionStrings__Migrator = 'Host=...;Database=neondb;Username=heyuni_migrator;Password=...;SSL Mode=VerifyFull'
$env:ConnectionStrings__Runtime  = 'Host=...;Database=neondb;Username=heyuni_app;Password=...;SSL Mode=VerifyFull'
dotnet run --project src/HeyUni.Api -- provision migrate seed
```

`provision` solo hace falta la primera vez. Para publicar cambios de esquema basta con `migrate`, **antes** de desplegar.
`seed` es opcional: carga personas ficticias. Cierra esa ventana al terminar para no conservar las credenciales.

## 3. Servidor en Render

1. New, Blueprint, y elige este repositorio. Render lee `render.yaml`.
2. Cuando pida `ConnectionStrings__Runtime`, pega **solo** esa. Las otras dos no deben llegar nunca al servidor web.
3. Comprueba `Proxies`: cuántas direcciones añaden los servidores que hay delante de la aplicación. De él depende la IP que
   usan los límites de intentos. En Render se usa 3, según su comunidad; no está en su documentación, así que hay que probarlo:
   - Falla la entrada 11 veces en un minuto con **identificadores distintos**. La última debe decir «Demasiados intentos».
   - En ese mismo minuto, entra como invitado desde otra red, por ejemplo los datos del celular. Debe funcionar.

   Si la primera parte no bloquea o la segunda queda bloqueada, el número no es correcto. Repetir un mismo identificador no
   sirve para comprobarlo: ese límite es por cuenta y se mantiene, a propósito, aunque cambies de red.

## Antes de enseñarlo

- El plan gratuito suspende el servicio sin tráfico; la primera visita puede tardar. Ábrelo unos minutos antes.
- La cuenta de demostración es compartida: cualquiera puede publicar con ella. Revisa su contenido o deja `DemoLogin`
  vacío para quitar el botón.
- Los contadores de intentos viven en memoria. Con más de una instancia habría que moverlos a Redis o a la base.
