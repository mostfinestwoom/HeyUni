# ADR 0003: sesiones opacas y revocables en lugar de JWT

Estado: aceptada · 26 de diciembre de 2026

## Contexto

El prototipo guardaba las sesiones en memoria: reiniciar el servidor las perdía y cambiar la contraseña no cerraba las
demás. La web necesita cookies y una futura app móvil, un token.

## Decisión

Un token aleatorio de 256 bits. La base guarda solo su SHA-256, así que una copia de la tabla no sirve para entrar.

- **Web**: cookie `__Host-`, `HttpOnly`, `Secure` y `SameSite=Strict`. JavaScript nunca ve el token.
- **Móvil**: el mismo token, pedido en `/api/auth/token` y enviado como `Authorization: Bearer`.
- Caduca tras 24 horas sin uso o 14 días en total.
- Cambiar o recuperar la contraseña borra las demás sesiones **en la misma transacción**.

## Por qué no JWT con refresh token

Revocar un JWT exige consultar la base, que es justo lo que JWT evita. Habría dos tokens, rotación y una lista de
revocación para terminar haciendo la misma consulta. JWT compensa cuando varios servicios validan sin compartir base; aquí
hay uno.

## CSRF sin token

Toda petición que modifica datos se rechaza si el navegador la declara de otro origen (`Sec-Fetch-Site`, con `Origin` como
respaldo). No hace falta un token antifalsificación, cuyas claves además se perderían en cada reinicio del contenedor.

## Otras defensas

- Límite por IP en acceso, registro y recuperación, y límite por cuenta aunque cambie la IP.
- Una cuenta inexistente tarda lo mismo que una contraseña errónea.
- Recuperación con un código de un solo uso que se muestra al registrarse. No depende de un servicio de correo.

## Consecuencias

- Una consulta por petición para validar la sesión, por clave primaria.
- Los contadores de límite viven en memoria: con varias instancias habría que compartirlos.
- El registro revela si un identificador está ocupado; evitarlo exigiría verificar correos.
- Quien pierde la contraseña y el código no puede recuperar la cuenta.
