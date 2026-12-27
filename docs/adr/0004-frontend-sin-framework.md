# ADR 0004: frontend con módulos nativos, sin framework ni compilación

Estado: aceptada · 26 de diciembre de 2026

## Decisión

HTML, CSS y módulos ES servidos desde `wwwroot`, con rutas por fragmento (`#/comunidades`). Sin npm, sin empaquetador y
sin CDN. Un solo despliegue y un solo origen, por lo que tampoco hace falta CORS.

- El contenido de usuarios se inserta siempre como texto. No se usa `innerHTML`, y la política CSP prohíbe scripts en línea.
- La intro, los avatares y las portadas de las materias son SVG generados en el navegador.
- `random.js` reproduce `java.util.Random`, de modo que el árbol y los avatares por defecto son idénticos a los del prototipo.
- La animación respeta `prefers-reduced-motion`.

## Consecuencias

Con más pantallas o estado compartido entre vistas, un framework con tipos empezaría a compensar.
