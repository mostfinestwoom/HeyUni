# ADR 0006: carnet para entrar, alias para participar

Estado: aceptada · 29 de diciembre de 2026

## Contexto

El identificador era texto libre. Al revisar un caso no había forma de relacionar una cuenta con un estudiante, y muchas
personas escribían su nombre. Universidad y carrera también eran libres, así que una misma universidad aparecía de varias formas.

## Decisión

- Se entra con **universidad y número de carnet**. Se guardan juntos (`20001234@uam`) porque dos universidades pueden repetir
  un número. Los guiones y espacios no cuentan. Debe empezar por un número, así que un nombre no sirve.
- Los demás ven solo el **alias**. La pantalla pide no usar el nombre real y puede sugerir uno.
- **Ninguna respuesta de la API incluye el carnet**, tampoco para moderadores: son estudiantes. Una prueba lo comprueba.
- El registro dice para qué se pide y quién puede consultarlo.
- Universidades y carreras salen de una lista en `AcademicCatalog.cs`, con «Otra» como salida.
- Las cuentas anteriores entran con su identificador de siempre.

## Lo que obligó a cambiar

Un administrador podía agregar a alguien por su identificador y ver su alias. Con carnets, que son casi consecutivos,
cualquiera podría crear una comunidad, probar números y averiguar quién es cada quien. La migración V15 lo sustituye por un
**enlace de invitación**: entra quien lo abre y acepta. Cambiar el enlace anula el anterior.

## Consecuencias

- **El carnet no está verificado.** Alguien puede registrar el de otra persona, así que sirve como pista, nunca como prueba.
  Verificarlo exige un correo institucional o un acuerdo con cada universidad.
- El registro revela si un carnet ya tiene cuenta, aunque no cuál es su alias. El límite de intentos solo lo hace lento.
- La lista de universidades viene de un directorio no oficial y hay que mantenerla. Los códigos existentes no se cambian.
- No hay pantalla para consultar un carnet: hoy exige acceso directo a la base y no deja registro.
