# Publicar HeyUni con Neon y Render

Guía preparada pero **no ejecutada**: hacen falta cuentas propias en ambos servicios. La imagen y las migraciones sí se
prueban en cada commit, y el dueño de la base en las pruebas no es superusuario, igual que en Neon.

## 1. Base de datos en Neon

1. Crea un proyecto con PostgreSQL 18.
2. Copia la conexión **directa**, no la que incluye `-pooler`: HeyUni fija la zona horaria al conectar y ya mantiene su
   propio grupo de conexiones.
3. Escribe las tres cadenas en formato .NET. La primera usa el usuario que creó Neon; las otras dos, una contraseña larga
   que inventes para cada una (el primer comando crea esos usuarios).

```text
Host=ep-ejemplo.neon.tech;Database=neondb;Username=USUARIO;Password=CLAVE;SSL Mode=VerifyFull
```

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
3. Comprueba `Proxies`. Indica cuántos proxies hay delante de la aplicación y de él depende la IP que usan los límites de
   intentos. Si el valor es menor que el real, muchas personas compartirán un mismo límite; si es mayor, se podría
   falsificar la IP. Verifícalo entrando desde dos redes distintas.

## Antes de enseñarlo

- El plan gratuito suspende el servicio sin tráfico; la primera visita puede tardar. Ábrelo unos minutos antes.
- La cuenta de demostración es compartida: cualquiera puede publicar con ella. Revisa su contenido o deja `DemoLogin`
  vacío para quitar el botón.
- Los contadores de intentos viven en memoria. Con más de una instancia habría que moverlos a Redis o a la base.
