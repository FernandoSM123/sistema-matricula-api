# Correcciones

Constancia de los ajustes que se hacen a la API **después** de cerrar sus módulos: brechas que se descubren al integrar un cliente, detalles de redacción, inconsistencias entre documentos y código, etc. No son specs: cada documento registra qué se encontró, qué se decidió y por qué, qué se cambió y cómo se verificó.

Si un ajuste cambia el alcance de un módulo, también se anota en el historial de su spec y, si corresponde, en las decisiones de `specs/mapa-modulos.md`. Este documento queda como el registro detallado.

## Formato

- Un archivo por lote de correcciones: `COR-<nn>-<tema>.md` (por ejemplo, `COR-01-brechas-frontend.md`). Los números no se reutilizan.
- Cabecera con el estado, la fecha, el origen y los módulos afectados.
- Una sección por punto, con: problema, verificación en el código, decisión, cambio propuesto, documentos afectados y estado.
- Un historial de cambios al final.

**Estados de un punto:**
- **Pendiente:** aprobado, sin implementar.
- **En progreso:** en implementación.
- **Implementado:** código listo; falta verificar.
- **Completado:** implementado, verificado y con commit.
- **Descartado:** no se hará; se deja la razón.

**Estados del documento:** **Abierto** (algún punto sin cerrar) o **Cerrado** (todos completados o descartados).

## Índice

| Id | Tema | Fecha | Estado | Puntos |
|---|---|---|---|---|
| [COR-01](COR-01-brechas-frontend.md) | Brechas detectadas al planear el frontend | 2026-11-17 | Cerrado | 3 completados, 1 descartado |
| [COR-02](COR-02-encabezados-cors.md) | Encabezados de respuesta que el frontend no puede leer por CORS | 2026-11-23 | Cerrado | 2 completados |
| [COR-03](COR-03-contrato-openapi.md) | El OpenAPI declara mal los números y los enums | 2026-11-24 | Cerrado | 3 completados |
| [COR-04](COR-04-nombres-pruebas.md) | Nombres de las pruebas unitarias en inglés, con descripción en español | 2026-11-26 | Cerrado | 2 completados |
| [COR-05](COR-05-horarios-listados-grupos.md) | Los listados de grupos no traen los horarios | 2026-11-30 | Cerrado | 2 completados |
| [COR-06](COR-06-busqueda-grupos-curso.md) | La búsqueda de los listados de grupos no encuentra por curso | 2026-12-07 | Cerrado | 1 completado |
| [COR-07](COR-07-filtro-estado-y-datos-prueba.md) | Filtro por estado en los listados y ajustes a los datos de prueba | 2026-12-09 | Cerrado | 3 completados |
| [COR-08](COR-08-alineacion-documentacion.md) | Alineación de la documentación viva con el código (dentro de SPEC-14-pruebas-integracion) | 2026-12-09 | Cerrado | 5 completados |
| [COR-09](COR-09-content-type-validacion.md) | Los 400 de validación salen como `application/json` (detectado en SPEC-14-pruebas-integracion T3) | 2026-12-09 | Cerrado | 1 completado |
| [COR-10](COR-10-documentacion-desfasada.md) | Frases desfasadas en la documentación viva (dentro de SPEC-16-despliegue) | 2026-12-15 | Cerrado | 3 completados |
| [COR-11](COR-11-paquetes-vulnerables.md) | Paquetes NuGet con vulnerabilidades conocidas y una regla nueva del analizador (detectado por la CI en SPEC-16-despliegue T3) | 2026-12-15 | Cerrado | 4 completados |
| [COR-12](COR-12-fallos-de-correo.md) | Fallos de correo que no se registran y un tope que parece un fallo (detectado en SPEC-16-despliegue T5) | 2026-12-15 | Abierto | 2 propuestos, sin aprobar |
