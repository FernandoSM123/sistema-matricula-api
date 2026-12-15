# Matriz de cobertura: pruebas-integracion

Módulo `pruebas-integracion` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-14-pruebas-integracion.md`](../../specs/SPEC-14-pruebas-integracion.md) · Plan: [`plan.md`](plan.md) · Tareas: [`todo.md`](todo.md)

Inventario de los **79 endpoints** (14 controllers) y de los casos que debe probar cada uno, armado a partir de los controllers, sus comentarios XML, los validadores y los `code` que lanzan los servicios y el dominio (2026-12-09). Las rutas van sin el prefijo `/api/v1`.

**Cómo se usa:**
- Cada prueba lleva los traits `Endpoint`, `Case` y `Rule`: con `dotnet test tests/Matricula.IntegrationTests --filter "Endpoint=POST /api/v1/matriculas"` se listan las pruebas de una fila, y con `--filter "Rule=RN-03"` las de una regla.
- Al implementar una fila, se confirma contra el código. Si un caso previsto no existe (o aparece uno nuevo), se corrige la fila en el mismo commit y se anota abajo, en **Ajustes**.
- Cuando una prueba se agrega, se mueve o se elimina, se actualiza su fila en el mismo commit.

**Valores:** ⬜ pendiente · ✅ probado · ➖ no aplica (con el motivo en la fila o en las notas) · ✔ en la matriz de acceso: el rol tiene permiso (no responde `401` ni `403`).

---

## A. Matriz de acceso

La cubre una sola clase, `Permisos/AuthorizationMatrixTests`, con un `[Theory]` cuyas filas reproducen esta tabla (y §2.2 de los requerimientos): por cada endpoint y cada tipo de cuenta, el status esperado. Así los `401`, los `403` por rol y los `403` por cambio de contraseña pendiente (RN-24) quedan en un solo lugar, sin repetirlos en cada clase. Los `403` que dependen del recurso (RN-18: lo propio frente a lo ajeno) **no** van aquí: los prueba la clase de su endpoint.

- **Anónimo:** sin token. **Temporal:** token de un login con contraseña temporal (`must_change_password`).
- En los endpoints anónimos, las columnas de rol y Temporal son ➖: el token no se mira.

| # | Endpoint | Anónimo | Admin | Profesor | Estudiante | Temporal | Estado |
|---|---|:---:|:---:|:---:|:---:|:---:|:---:|
| 1 | `POST /auth/login` | ✔ | ➖ | ➖ | ➖ | ➖ | ✅ |
| 2 | `POST /auth/refresh` | ✔ | ➖ | ➖ | ➖ | ➖ | ✅ |
| 3 | `POST /auth/olvido-contrasena` | ✔ | ➖ | ➖ | ➖ | ➖ | ✅ |
| 4 | `POST /auth/cambio-obligatorio` | 401 | 403¹ | 403¹ | 403¹ | ✔ | ✅ |
| 5 | `POST /auth/cambiar-contrasena` | 401 | ✔ | ✔ | ✔ | 403 | ✅ |
| 6 | `POST /auth/logout` | 401 | ✔ | ✔ | ✔ | ✔ | ✅ |
| 7 | `POST /usuarios/{id}/reenviar-temporal` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 8 | `POST /usuarios/{id}/desactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 9 | `POST /usuarios/{id}/reactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 10 | `POST /administradores` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 11 | `GET /administradores` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 12 | `PUT /administradores/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 13 | `GET /administradores/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 14 | `GET /me` | 401 | ✔ | ✔ | ✔ | 403 | ✅ |
| 15 | `PUT /me/datos-contacto` | 401 | 403 | 403 | ✔ | 403 | ✅ |
| 16 | `GET /me/matriculas` | 401 | 403 | 403 | ✔ | 403 | ✅ |
| 17 | `POST /me/matriculas` | 401 | 403 | 403 | ✔ | 403 | ✅ |
| 18 | `GET /me/grupos` | 401 | 403 | ✔ | 403 | 403 | ✅ |
| 19 | `GET /me/horario` | 401 | 403 | ✔ | ✔ | 403 | ✅ |
| 20 | `GET /estudiantes/{id}/horario` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 21 | `GET /estudiantes/{id}/matriculas` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 22 | `POST /estudiantes` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 23 | `POST /estudiantes/registro` | ✔ | ➖ | ➖ | ➖ | ➖ | ✅ |
| 24 | `GET /estudiantes` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 25 | `PUT /estudiantes/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 26 | `POST /estudiantes/{id}/desactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 27 | `DELETE /estudiantes/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 28 | `POST /estudiantes/{id}/reactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 29 | `GET /estudiantes/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 30 | `POST /profesores` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 31 | `GET /profesores` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 32 | `PUT /profesores/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 33 | `POST /profesores/{id}/desactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 34 | `POST /profesores/{id}/reactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 35 | `GET /profesores/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 36 | `DELETE /profesores/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 37 | `GET /profesores/{id}/grupos` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 38 | `GET /profesores/{id}/horario` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 39 | `POST /cursos` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 40 | `GET /cursos` | 401 | ✔ | ✔ | ✔ | 403 | ✅ |
| 41 | `PUT /cursos/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 42 | `POST /cursos/{id}/desactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 43 | `POST /cursos/{id}/reactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 44 | `DELETE /cursos/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 45 | `GET /cursos/{id}` | 401 | ✔ | ✔ | ✔ | 403 | ✅ |
| 46 | `GET /cursos/{id}/grupos` | 401 | ✔ | ✔ | ✔ | 403 | ✅ |
| 47 | `POST /aulas` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 48 | `GET /aulas` | 401 | ✔ | ✔ | 403 | 403 | ✅ |
| 49 | `PUT /aulas/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 50 | `POST /aulas/{id}/desactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 51 | `POST /aulas/{id}/reactivar` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 52 | `DELETE /aulas/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 53 | `GET /aulas/{id}` | 401 | ✔ | ✔ | 403 | 403 | ✅ |
| 54 | `GET /aulas/{id}/ocupacion` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 55 | `POST /periodos` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 56 | `GET /periodos` | 401 | ✔ | ✔ | ✔ | 403 | ✅ |
| 57 | `GET /periodos/vigente` | ✔ | ➖ | ➖ | ➖ | ➖ | ✅ |
| 58 | `GET /periodos/{id}` | 401 | ✔ | ✔ | ✔ | 403 | ✅ |
| 59 | `PUT /periodos/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 60 | `DELETE /periodos/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 61 | `GET /periodos/{id}/cambios-estado/{proceso}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 62 | `POST /periodos/{id}/cambios-estado/{proceso}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 63 | `POST /grupos` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 64 | `PUT /grupos/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 65 | `POST /grupos/{id}/estado` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 66 | `POST /grupos/{id}/horarios` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 67 | `DELETE /grupos/{id}/horarios/{horarioId}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 68 | `GET /grupos` | 401 | ✔ | ✔ | ✔ | 403 | ✅ |
| 69 | `GET /grupos/{id}` | 401 | ✔ | ✔² | ✔² | 403 | ✅ |
| 70 | `DELETE /grupos/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 71 | `GET /grupos/{id}/estudiantes` | 401 | ✔ | ✔² | 403 | 403 | ✅ |
| 72 | `GET /oferta-academica` | ✔ | ➖ | ➖ | ➖ | ➖ | ✅ |
| 73 | `POST /matriculas` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 74 | `GET /matriculas/{id}` | 401 | ✔ | 403 | ✔² | 403 | ✅ |
| 75 | `POST /matriculas/{id}/retiro` | 401 | ✔ | 403 | ✔² | 403 | ✅ |
| 76 | `POST /matriculas/{id}/cambio-grupo` | 401 | ✔ | 403 | ✔² | 403 | ✅ |
| 77 | `GET /auditoria` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 78 | `GET /errores` | 401 | ✔ | 403 | 403 | 403 | ✅ |
| 79 | `GET /errores/{id}` | 401 | ✔ | 403 | 403 | 403 | ✅ |

1. La política `PasswordChangePending` admite cualquier token; el `403` lo da `AuthService.RequiredPasswordChangeAsync` cuando no hay cambio pendiente. Confirmado en T4: la fila lleva un cuerpo válido, porque con uno inválido la validación respondería `400` antes de llegar al servicio.
2. Permitido solo sobre lo propio (RN-18): lo ajeno responde `403` y se prueba en la clase del endpoint (sección B).

---

## B. Matriz funcional

Por cada endpoint, los casos de la spec (Alcance, punto 3), salvo los de acceso, que están en la sección A:
- **Feliz:** status, forma del cuerpo y, en las escrituras, el cambio en la BD (`201` con `Location` donde se crea).
- **400:** cada regla del validador indicado (`[Theory]` por campo). ➖ si el endpoint no recibe datos validables.
- **404:** id inexistente (y los otros `404` que se indican).
- **Reglas:** cada `code` que el endpoint puede devolver, con el caso que lo provoca y, si la regla tiene excepción, el caso que la cumple.
- **Listado:** paginación, `search`, cada filtro y `estado` (COR-07).
- **Efectos:** correos, auditoría, sesiones, contadores y demás cambios fuera de la respuesta.

### Auth y sesiones — clases en `Auth/` y `Sesiones/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 1 | `POST /auth/login` | Definitiva: token y refresh token. Temporal: token con cambio pendiente y sin refresh (RN-24, RN-52) | `LoginRequest` | ➖ | `401` con credenciales incorrectas, correo inexistente y temporal vencida (RN-23); cuenta inactiva (RN-29) | ➖ | Ingresar con la definitiva anula la temporal (RF-11, RN-27); limpia las sesiones vencidas de la cuenta; `429` al pasar el límite | `LoginTests` | ✅ |
| 2 | `POST /auth/refresh` | Token nuevo y refresh token rotado, con el mismo fin de sesión (RN-50, RN-51) | `RefreshTokenRequest` | ➖ | `401 RF-60`: token inexistente, ya rotado (anula la familia), después del logout, del cambio de contraseña o de la desactivación (RN-52), y con el reloj +8 h (RN-50) | ➖ | Reuso anula la familia; `429` | `RefreshTokenTests` | ✅ |
| 3 | `POST /auth/olvido-contrasena` | `200` con el mensaje fijo | `ForgotPasswordRequest` | ➖ | Misma respuesta con correo inexistente y con cuenta inactiva (RN-28, RN-29) | ➖ | Correo con una temporal de 1 h (RN-23); la contraseña actual sigue funcionando (RN-32); una segunda solicitud reemplaza la temporal (RN-27); `429` | `ForgotPasswordTests` | ✅ |
| 4 | `POST /auth/cambio-obligatorio` | Token y refresh token nuevos, sin cambio pendiente | `RequiredPasswordChangeRequest` (RN-26, confirmación) | ➖ | `409 RN-23` temporal vencida; `409 RN-25` igual a la temporal o a la actual | ➖ | Aviso por correo (RN-33); el token anterior da `401`; la temporal queda anulada | `RequiredPasswordChangeTests` | ✅ |
| 5 | `POST /auth/cambiar-contrasena` | Token y refresh token nuevos | `ChangePasswordRequest` | ➖ | `409 RF-09` contraseña actual incorrecta; `409 RN-25` | ➖ | Aviso por correo (RN-33); tokens y refresh tokens anteriores dejan de servir | `ChangePasswordTests` | ✅ |
| 6 | `POST /auth/logout` | `204` | ➖ | ➖ | ➖ | ➖ | El token da `401` y ningún refresh token de la cuenta renueva (RN-52); ningún registro de auditoría (RN-46) | `LogoutTests` | ✅ |

### Usuarios y administradores — `Usuarios/`, `Administradores/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 7 | `POST /usuarios/{id}/reenviar-temporal` | `200` con `correoEnviado` | ➖ | Cuenta inexistente | `409 RN-29` cuenta inactiva | ➖ | Correo con temporal de 72 h; la anterior deja de funcionar (RN-27); con el correo fallando, `correoEnviado = false` y un `registro_error` | `ResendTemporaryPasswordTests` | ✅ |
| 8 | `POST /usuarios/{id}/desactivar` | `204`; repetir responde igual | ➖ | Cuenta inexistente | `409 RN-30` último administrador; `409 RN-37` profesor con grupos activos; `409 RN-36` estudiante con matrículas en el periodo vigente | ➖ | La persona queda inactiva (RN-38); sus tokens dan `401` y no renueva | `DeactivateUsuarioTests` | ✅ |
| 9 | `POST /usuarios/{id}/reactivar` | `204`; repetir responde igual | ➖ | Cuenta inexistente | ➖ | ➖ | La persona queda activa y puede ingresar | `ReactivateUsuarioTests` | ✅ |
| 10 | `POST /administradores` | `201` con `Location`; sin la temporal en la respuesta | `CreateAdministradorRequest` | ➖ | `409 RN-13` cédula o correo repetidos; `409 RN-39` cédula de un administrador inactivo | ➖ | Correo con la temporal (RN-22, RN-23); con el correo fallando, cuenta creada, `correoEnviado = false` y `registro_error` (RN-48); auditoría de la creación | `CreateAdministradorTests` | ✅ |
| 11 | `GET /administradores` | Página con sus datos | `ListAdministradoresRequest` | ➖ | ➖ | Paginación, `search` (nombre, apellidos, cédula, correo), `estado` | ➖ | `ListAdministradoresTests` | ✅ |
| 12 | `PUT /administradores/{id}` | `200`, incluido el propio | `UpdateAdministradorRequest` | Inexistente | `409 RN-13` cédula o correo de otro | ➖ | El correo nuevo sirve para ingresar (RN-31) | `UpdateAdministradorTests` | ✅ |
| 13 | `GET /administradores/{id}` | Detalle | ➖ | Inexistente | ➖ | ➖ | ➖ | `GetAdministradorTests` | ✅ |

### Perfil propio — `Perfil/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 14 | `GET /me` | Perfil de cada rol, con `personaId` (COR-01) | ➖ | ➖ | ➖ | ➖ | ➖ | `GetProfileTests` | ✅ |
| 15 | `PUT /me/datos-contacto` | Teléfono y dirección actualizados | `UpdateContactoRequest` | ➖ | ➖ | ➖ | No cambia el correo ni los demás datos | `UpdateContactoTests` | ✅ |
| 16 | `GET /me/matriculas` | Sus matrículas, nunca las de otro | ➖ | ➖ | ➖ | Paginación, `estado=Activa` frente al historial, `periodoId`, `search` | ➖ | `ListMyMatriculasTests` | ✅ |
| 17 | `POST /me/matriculas` | `201` con `Location` a `/matriculas/{id}` | `EnrollMeRequest` | Grupo inexistente | `409` RN-02, RN-03, RN-04 (con el reloj), RN-05, RN-06, RN-11 | ➖ | `CuposOcupados` +1; auditoría | `EnrollMeTests` | ✅ |
| 18 | `GET /me/grupos` | Sus grupos en todos los estados | ➖ | ➖ | ➖ | Paginación, `periodoId`, `search` (NRC, curso) | ➖ | `ListMyGruposTests` | ✅ |
| 19 | `GET /me/horario` | Profesor: sus bloques; estudiante: los de sus matrículas activas; sin cancelados | ➖ | Sin periodo vigente ni `periodoId` | ➖ | Orden por día y hora | ➖ | `GetMyHorarioTests` | ✅ |

### Estudiantes — `Estudiantes/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 20 | `GET /estudiantes/{id}/horario` | Bloques de sus matrículas activas, sin cancelados | ➖ | Inexistente; sin periodo vigente ni `periodoId` | ➖ | Orden por día y hora | ➖ | `GetEstudianteHorarioTests` | ✅ |
| 21 | `GET /estudiantes/{id}/matriculas` | Historial con activas y retiradas | ➖ | Inexistente | ➖ | Paginación, `estado`, `periodoId`, `search` | ➖ | `ListEstudianteMatriculasTests` | ✅ |
| 22 | `POST /estudiantes` | `201` con `Location`, sin la temporal | `CreateEstudianteRequest` | ➖ | `409 RN-13` cédula o correo; `409 RN-39` cédula de un estudiante inactivo | ➖ | Correo con la temporal; con el correo fallando, `correoEnviado = false` | `CreateEstudianteTests` | ✅ |
| 23 | `POST /estudiantes/registro` | `200`; después puede ingresar con su contraseña | `SignUpRequest` (RN-26) | ➖ | `409 RN-21` cédula o correo existentes | ➖ | Siempre rol Estudiante aunque el body traiga otro (RN-19); auditoría con autor Sistema (RN-45); `429` | `SignUpTests` | ✅ |
| 24 | `GET /estudiantes` | Página con sus datos | `ListEstudiantesRequest` | ➖ | ➖ | Paginación, `search` (nombre, apellidos, cédula, correo), `estado` | ➖ | `ListEstudiantesTests` | ✅ |
| 25 | `PUT /estudiantes/{id}` | `200`; la fecha de registro no cambia | `UpdateEstudianteRequest` | Inexistente | `409 RN-13` | ➖ | El correo nuevo sirve para ingresar | `UpdateEstudianteTests` | ✅ |
| 26 | `POST /estudiantes/{id}/desactivar` | `204` | ➖ | Inexistente | `409 RN-36` con matrículas activas en el periodo vigente | ➖ | La cuenta queda inactiva y sus sesiones terminan (RN-38) | `DeactivateEstudianteTests` | ✅ |
| 27 | `DELETE /estudiantes/{id}` | `204` | ➖ | Inexistente | `409 RN-34` si tuvo matrículas, aun retiradas | ➖ | Borra su cuenta y sus refresh tokens (RN-35); el correo se puede volver a registrar | `DeleteEstudianteTests` | ✅ |
| 28 | `POST /estudiantes/{id}/reactivar` | `204` | ➖ | Inexistente | ➖ | ➖ | Cuenta activa | `ReactivateEstudianteTests` | ✅ |
| 29 | `GET /estudiantes/{id}` | Detalle con estado derivado de la cuenta | ➖ | Inexistente | ➖ | ➖ | ➖ | `GetEstudianteTests` | ✅ |

### Profesores — `Profesores/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 30 | `POST /profesores` | `201` con `Location`, sin la temporal | `CreateProfesorRequest` | ➖ | `409 RN-13`; `409 RN-39` | ➖ | Correo con la temporal | `CreateProfesorTests` | ✅ |
| 31 | `GET /profesores` | Página | `ListProfesoresRequest` | ➖ | ➖ | Paginación, `search` (incluida especialidad), `estado` | ➖ | `ListProfesoresTests` | ✅ |
| 32 | `PUT /profesores/{id}` | `200` | `UpdateProfesorRequest` | Inexistente | `409 RN-13` | ➖ | ➖ | `UpdateProfesorTests` | ✅ |
| 33 | `POST /profesores/{id}/desactivar` | `204` | ➖ | Inexistente | `409 RN-37` con grupos Planificados, Abiertos, Cerrados o En curso | ➖ | Cuenta inactiva, sesiones terminadas | `DeactivateProfesorTests` | ✅ |
| 34 | `POST /profesores/{id}/reactivar` | `204` | ➖ | Inexistente | ➖ | ➖ | Cuenta activa | `ReactivateProfesorTests` | ✅ |
| 35 | `GET /profesores/{id}` | Detalle | ➖ | Inexistente | ➖ | ➖ | ➖ | `GetProfesorTests` | ✅ |
| 36 | `DELETE /profesores/{id}` | `204` | ➖ | Inexistente | `409 RN-34` si tuvo grupos, aun cancelados | ➖ | Borra su cuenta y sus refresh tokens | `DeleteProfesorTests` | ✅ |
| 37 | `GET /profesores/{id}/grupos` | Sus grupos en todos los estados | ➖ | Inexistente | ➖ | Paginación, `periodoId`, `search` | ➖ | `ListProfesorGruposTests` | ✅ |
| 38 | `GET /profesores/{id}/horario` | Sus bloques, sin cancelados | ➖ | Inexistente; sin periodo vigente ni `periodoId` | ➖ | Orden por día y hora | ➖ | `GetProfesorHorarioTests` | ✅ |

### Cursos — `Cursos/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 39 | `POST /cursos` | `201` con `Location` | `CreateCursoRequest` | ➖ | `409 RN-13` código activo; `409 RN-39` código inactivo, con `cursoId` | ➖ | Auditoría | `CreateCursoTests` | ✅ |
| 40 | `GET /cursos` | Página | `ListCursosRequest` (`estado`, `nivel`) | ➖ | ➖ | Paginación, `search` (nombre, código), `nivel`, `estado` | ➖ | `ListCursosTests` | ✅ |
| 41 | `PUT /cursos/{id}` | `200`, también inactivo | `UpdateCursoRequest` | Inexistente | `409 RN-13` | ➖ | ➖ | `UpdateCursoTests` | ✅ |
| 42 | `POST /cursos/{id}/desactivar` | `204`; repetir igual | ➖ | Inexistente | `409 RN-37` | ➖ | No se puede usar en grupos nuevos (RN-17, en `CreateGrupoTests`) | `DeactivateCursoTests` | ✅ |
| 43 | `POST /cursos/{id}/reactivar` | `204`; repetir igual | ➖ | Inexistente | ➖ | ➖ | ➖ | `ReactivateCursoTests` | ✅ |
| 44 | `DELETE /cursos/{id}` | `204` | ➖ | Inexistente | `409 RN-34` si tuvo grupos, aun cancelados | ➖ | ➖ | `DeleteCursoTests` | ✅ |
| 45 | `GET /cursos/{id}` | Detalle | ➖ | Inexistente | ➖ | ➖ | ➖ | `GetCursoTests` | ✅ |
| 46 | `GET /cursos/{id}/grupos` | Admin: todos los estados; profesor y estudiante: solo Abierto | ➖ | Curso inexistente | ➖ | Paginación, `periodoId`, `estado`, `search` (COR-06) | ➖ | `ListCursoGruposTests` | ✅ |

### Aulas — `Aulas/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 47 | `POST /aulas` | `201` con `Location` | `CreateAulaRequest` | ➖ | `409 RN-13`; `409 RN-39` con `aulaId` | ➖ | ➖ | `CreateAulaTests` | ✅ |
| 48 | `GET /aulas` | Página | `ListAulasRequest` | ➖ | ➖ | Paginación, `search` (código, ubicación), `estado` | ➖ | `ListAulasTests` | ✅ |
| 49 | `PUT /aulas/{id}` | `200`, también inactiva | `UpdateAulaRequest` | Inexistente | `409 RN-13`; `409 RN-09` capacidad menor que el cupo de sus grupos | ➖ | ➖ | `UpdateAulaTests` | ✅ |
| 50 | `POST /aulas/{id}/desactivar` | `204`; repetir igual | ➖ | Inexistente | `409 RN-37` | ➖ | ➖ | `DeactivateAulaTests` | ✅ |
| 51 | `POST /aulas/{id}/reactivar` | `204`; repetir igual | ➖ | Inexistente | ➖ | ➖ | ➖ | `ReactivateAulaTests` | ✅ |
| 52 | `DELETE /aulas/{id}` | `204` | ➖ | Inexistente | `409 RN-34` | ➖ | ➖ | `DeleteAulaTests` | ✅ |
| 53 | `GET /aulas/{id}` | Detalle | ➖ | Inexistente | ➖ | ➖ | ➖ | `GetAulaTests` | ✅ |
| 54 | `GET /aulas/{id}/ocupacion` | Bloques del periodo, sin cancelados | ➖ | Inexistente; sin periodo vigente ni `periodoId` | ➖ | Orden por día y hora | ➖ | `GetAulaOcupacionTests` | ✅ |

### Periodos y cambios de estado — `Periodos/`, `CambiosEstado/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 55 | `POST /periodos` | `201` con `Location` | `CreatePeriodoRequest` (RN-16 en el campo) | ➖ | `409 RN-13` nombre | ➖ | ➖ | `CreatePeriodoTests` | ✅ |
| 56 | `GET /periodos` | Los más recientes primero | ➖ | ➖ | ➖ | Paginación, `search` | ➖ | `ListPeriodosTests` | ✅ |
| 57 | `GET /periodos/vigente` | El que contiene hoy (fecha local, decisión 9), desde el inicio de la matrícula hasta el fin de clases | ➖ | Sin vigente | ➖ | ➖ | ➖ | `GetPeriodoVigenteTests` | ✅ |
| 58 | `GET /periodos/{id}` | Detalle | ➖ | Inexistente | ➖ | ➖ | ➖ | `GetPeriodoTests` | ✅ |
| 59 | `PUT /periodos/{id}` | `200`, también pasado | `UpdatePeriodoRequest` | Inexistente | `409 RN-13`; `RN-16` | ➖ | ➖ | `UpdatePeriodoTests` | ✅ |
| 60 | `DELETE /periodos/{id}` | `204` | ➖ | Inexistente | `409 RN-34` con grupos, aun cancelados | ➖ | ➖ | `DeletePeriodoTests` | ✅ |
| 61 | `GET /periodos/{id}/cambios-estado/{proceso}` | Los cuatro procesos con `aCambiar`, `aCancelar`, `excluidos` y `aviso` | `{proceso}` desconocido | Periodo inexistente; `{proceso}` numérico | ➖ | ➖ | No cambia nada ni audita | `PreviewCambioEstadoTests` | ✅ |
| 62 | `POST /periodos/{id}/cambios-estado/{proceso}` | Cambia los confirmados; `inicio` cancela los sin matrículas | `ExecuteCambioEstadoRequest` | Periodo inexistente | Omitidos: otro estado, otro periodo, inexistente, sin horarios; `409 CONCURRENCIA` ➖³ | ➖ | Un registro de auditoría por grupo con el mismo `operacionId` | `ExecuteCambioEstadoTests` | ✅ |

### Grupos y oferta — `Grupos/`, `OfertaAcademica/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 63 | `POST /grupos` | `201` Planificado sin horarios | `CreateGrupoRequest` (`GrupoData`) | Curso, profesor, periodo o aula inexistentes | `409 RN-17` curso, profesor o aula inactivos; `409 RN-09` cupo mayor que la capacidad (no en Virtual); `409 RN-13` NRC | ➖ | ➖ | `CreateGrupoTests` | ✅ |
| 64 | `PUT /grupos/{id}` | Planificado: todo; Abierto a En curso: solo profesor, aula, modalidad y cupo | `UpdateGrupoRequest` | Inexistente | `409 RF-45` campo no editable en su estado, Finalizado o Cancelado, cupo menor que `CuposOcupados`; RN-17; RN-09; RN-13; RN-07; RN-08 | ➖ | ➖ | `UpdateGrupoTests` | ✅ |
| 65 | `POST /grupos/{id}/estado` | Cada transición del flujo; repetir el estado responde igual | `ChangeEstadoRequest` | Inexistente | `409 RF-47` transición inválida y abrir sin horarios | ➖ | Cancelar retira las matrículas activas con motivo `CancelacionGrupo` y libera cupos (RN-12), aun después de la fecha límite | `ChangeGrupoEstadoTests` | ✅ |
| 66 | `POST /grupos/{id}/horarios` | `200` con el grupo | `AddHorarioRequest` (RN-15) | Inexistente | `409 RN-14` traslape en el grupo; `RN-07` profesor; `RN-08` aula; `RN-06` estudiantes matriculados; `RF-48` Finalizado o Cancelado | ➖ | ➖ | `AddHorarioTests` | ✅ |
| 67 | `DELETE /grupos/{id}/horarios/{horarioId}` | `204` en Planificado | ➖ | Grupo u horario inexistentes | `409 RF-48` fuera de Planificado | ➖ | ➖ | `RemoveHorarioTests` | ✅ |
| 68 | `GET /grupos` | Admin: todos; profesor: solo los suyos; estudiante: solo Abierto, aunque filtren otra cosa (RN-18) | ➖ | ➖ | ➖ | Paginación, `cursoId`, `profesorId`, `periodoId`, `estado`, `modalidad`, `search` (COR-06); horarios ordenados (COR-05) | ➖ | `ListGruposTests` | ✅ |
| 69 | `GET /grupos/{id}` | Detalle con horarios y cupos | ➖ | Inexistente | `403 RN-18` profesor ajeno; estudiante en grupo no Abierto | ➖ | ➖ | `GetGrupoTests` | ✅ |
| 70 | `DELETE /grupos/{id}` | `204` en cualquier estado, con sus horarios | ➖ | Inexistente | `409 RN-34` si tuvo matrículas, aun retiradas | ➖ | ➖ | `DeleteGrupoTests` | ✅ |
| 71 | `GET /grupos/{id}/estudiantes` | Activos por defecto, sin teléfono ni dirección | ➖ | Inexistente | `403 RN-18` profesor ajeno | Paginación, `estado=Retirada`, `search` | ➖ | `ListGrupoEstudiantesTests` | ✅ |
| 72 | `GET /oferta-academica` | Abiertos del periodo vigente, incluidos los llenos (`cuposDisponibles = 0`) | ➖ | ➖ | ➖ | Paginación, `cursoId`, `modalidad`, `search`; sin vigente, lista vacía | ➖ | `ListOfertaAcademicaTests` | ✅ |

### Matrículas — `Matriculas/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 73 | `POST /matriculas` | `201` con `Location`; el administrador matricula en un grupo no Abierto (no Finalizado ni Cancelado) y fuera de fechas | `EnrollRequest` | Estudiante o grupo inexistentes | `409` RN-01, RN-03, RN-05, RN-06, RN-11; `409 CONCURRENCIA`: dos peticiones simultáneas por el último cupo | ➖ | `CuposOcupados` +1; auditoría | `EnrollTests`, `CupoConcurrencyTests` | ✅ |
| 74 | `GET /matriculas/{id}` | Detalle | ➖ | Inexistente | `403 RN-18` estudiante en matrícula ajena | ➖ | ➖ | `GetMatriculaTests` | ✅ |
| 75 | `POST /matriculas/{id}/retiro` | `204`, Retirada con la fecha de hoy; el administrador sin restricción de estado ni fecha | ➖ | Inexistente | `403 RN-18`; `409 RF-52` ya retirada; `409 RN-10` después de la fecha límite (con el reloj); `409 RN-11` grupo no Abierto | ➖ | `CuposOcupados` −1 | `WithdrawTests` | ✅ |
| 76 | `POST /matriculas/{id}/cambio-grupo` | `201` con `Location` a la nueva; la original Retirada con motivo `CambioGrupo` | `ChangeGrupoRequest` | Matrícula o grupo destino inexistentes | `403 RN-18`; `409 RF-53` otro curso, otro periodo o el mismo grupo; RN-10 y RN-11 del origen; RN-02, RN-03, RN-06 y RN-11 del destino | ➖ | Si falla, la original queda intacta (atomicidad); auditoría de las dos con el mismo `operacionId` | `ChangeGrupoTests` | ✅ |

### Auditoría y errores — `Auditoria/`, `Errores/`

| # | Endpoint | Feliz | 400 | 404 | Reglas | Listado | Efectos | Clase | Estado |
|---|---|---|---|---|---|---|---|---|:---:|
| 77 | `GET /auditoria` | Del más reciente al más antiguo; `cambios` como objeto | `ListAuditoriaRequest` (`entidadId` exige `entidad`) | ➖ | ➖ | Paginación, `entidad`, `entidadId`, `usuarioId`, `accion`, `desde`/`hasta` (fecha local), `operacionId`, `search` | ➖ | `ListAuditoriaTests` | ✅ |
| 78 | `GET /errores` | Del más reciente al más antiguo, sin detalle | `ListErroresRequest` | ➖ | ➖ | Paginación, `desde`/`hasta`, `origen`, `traceId` (completo o 32 caracteres), `search` | ➖ | `ListErroresTests` | ✅ |
| 79 | `GET /errores/{id}` | Detalle técnico | ➖ | Inexistente | ➖ | ➖ | ➖ | `GetErrorTests` | ✅ |

3. El `409 CONCURRENCIA` de la ejecución en lote no se puede provocar de forma estable: dos ejecuciones simultáneas se serializan (historial de `SPEC-13-cambios-estado`, T3). Se intenta en la tarea; si no se logra, queda ➖ con este motivo. La concurrencia sí se prueba en la matrícula (fila 73).

---

## C. Comportamientos transversales

No dependen de un solo endpoint.

| Comportamiento | Qué se verifica | Clase | Estado |
|---|---|---|:---:|
| Health check | `GET /health` responde `200` | `Fundacion/HealthCheckTests` | ✅ |
| Guarda de la BD | Una cadena de conexión cuya BD no termina en `_tests` hace fallar la corrida sin borrar nada | `Fundacion/TestDatabaseGuardTests` | ✅ |
| Infraestructura de pruebas | La API usa la BD de pruebas (supuesto 3); vaciar la BD borra los datos de la prueba anterior; el correo falso captura la temporal; un token emitido con el reloj adelantado da `401` (supuesto 2) | `Fundacion/InfrastructureTests`, `Fundacion/TestHelpersTests` | ✅ |
| Contrato de `ProblemDetails` | `400` con `errors` y `traceId`; `409` con `code`; `404` y `403` con `ProblemDetails`; un número enviado como texto da `400` (COR-03) | `Fundacion/ProblemDetailsTests` | ✅ |
| Unicidad en la BD | Un duplicado que llega a la BD responde `409 RN-13` sin el nombre de la restricción | `Fundacion/ProblemDetailsTests` | ✅ |
| Captura de la auditoría | Creación, modificación y eliminación con sus cambios; secretos como `"***"` (RN-44); sin registro si solo cambian datos técnicos (RN-46); autor Sistema sin sesión (RN-45); una operación rechazada no deja registro (RN-42) | `Auditoria/AuditoriaCaptureTests` | ✅ |
| Registro de errores | Un correo que falla deja un `registro_error` con origen `Correo`, sin el contenido (RN-47), y la respuesta no cambia (RN-48) | `Errores/ErrorRecordingTests` | ✅ |
| Plazo del SMTP (COR-12) | Con el `SmtpEmailSender` real contra un servidor que acepta la conexión y no responde (`TcpListener` local, `Smtp:TimeoutSeconds = 1`), crear un estudiante responde `201` con `correoEnviado: false` en segundos y deja un `registro_error` con origen `Correo`; con el plazo fuera de rango la API no arranca | `Correo/SmtpTimeoutTests` | ✅ |
| Rate limiting | Login, olvido, registro público y refresh responden `429` con `Retry-After` al pasar su límite | `Auth/RateLimitTests` | ✅ |
| Encabezados reenviados (despliegue) | Con `FORWARDEDHEADERS_ENABLED` (otra API con `WithWebHostBuilder`): el rate limiting del login separa a los clientes por `X-Forwarded-For`, solo cuenta la última IP del encabezado (la que agrega el proxy), y el `Location` de un `201` usa `https` con `X-Forwarded-Proto`. Con `ForwardedHeaders:ClientIpHeader = CF-Connecting-IP` (Render detrás de Cloudflare), el límite usa ese encabezado y no la última IP de `X-Forwarded-For`. Sin la variable, `X-Forwarded-For` se ignora y el límite es por la IP de la conexión | `Fundacion/ForwardedHeadersTests` | ✅ |
| `500` del manejador global | Un error no controlado responde `500` genérico, sin el mensaje de la excepción, y deja un `registro_error` con origen `Peticion`, método y ruta, sin el query string (RN-47, RN-48). Se provoca con un reloj local que falla, en una API aparte (T12) | `Errores/ErrorRecordingTests` | ✅ |
| Validación del token | Un token bien firmado sin el usuario o sin el stamp de la sesión responde `401`; con los dos, `200` (T12) | `Sesiones/AccessTokenTests` | ✅ |
| Protección de cuentas (RN-53, modo-demo) | Una cuenta `Demo` responde `409 RN-53` y queda igual al desactivarla, reactivarla o reenviarle la temporal por `usuarios`, al desactivarla o reactivarla por `estudiantes` y `profesores`, al modificarla por `administradores`, `estudiantes` y `profesores` y al eliminarla. El propietario responde `409 RN-53` a otro administrador al desactivarlo, reactivarlo, reenviarle la temporal o cambiarle el correo, y sí puede modificar sus datos y desactivarse él mismo. Una cuenta `Demo` responde `409 RN-53` al cambiar su contraseña y al editar sus datos de contacto, y el olvido de contraseña con su correo responde el mensaje de siempre sin temporal ni correo (RN-28); el propietario sí cambia su contraseña. `proteccion` sale como texto en el perfil, el detalle de administradores y profesores y el listado de estudiantes | `Cuentas/ProteccionCuentaTests` | ✅ |
| Logout por sesión (RN-52, modo-demo) | En una cuenta `Demo`, el logout de una sesión deja sin renovar solo esa sesión: otra sesión de la misma cuenta sigue funcionando y renovando; en una cuenta normal, el logout sigue cerrando todas. El token de acceso lleva `sid` con la familia de su refresh token, igual tras renovar, y el de un ingreso con temporal no lo lleva | `Auth/LogoutDemoTests` | ✅ |
| Siembra del propietario y de los datos de prueba (RN-53, modo-demo) | Sin administradores, se crea el propietario con la contraseña definitiva de `AdminSeed:Password`, sin cambio obligatorio; sin la clave, la siembra falla nombrándola. En una BD anterior se marca como propietario al primer administrador sin creador (y recibe la contraseña si solo tenía temporal); con un propietario ya marcado no cambia nada ni deja auditoría. Los datos de prueba se siembran en el entorno `Testing` y el propietario conserva su contraseña | `Seed/AdminSeedTests` | ✅ |
| Siembra de las cuentas de demostración (RF-62, RN-53, modo-demo) | Con `Demo:Enabled`, crea una cuenta por rol con su persona, protección `Demo`, el propietario como creador y contraseña definitiva; una segunda ejecución no crea ni audita nada; si `Demo:Password` cambia, la aplica; un correo de demo ya usado por una cuenta normal no se toca; apagada no hace nada; sin una contraseña válida (RN-26) o con la cédula en uso (RN-13), falla nombrando la clave | `Seed/DemoSeedTests` | ✅ |
| Topes diarios de correo (RN-54, modo-demo) | Con topes bajos (otra API con `WithWebHostBuilder`): al pasar el tope por destinatario, el reenvío de temporal responde `correoEnviado: false` con `topeCorreoAlcanzado: true` (y cada envío o fallo, `topeCorreoAlcanzado: false`), y al pasar el total una cuenta nueva se crea igual con `topeCorreoAlcanzado: true` (COR-12); al pasar el total, el olvido responde lo mismo y no envía; ninguno deja `RegistroError`; al día siguiente vuelve a haber cupo; con `DailyPerRecipient` mayor que `DailyTotal` la API no arranca. La factory usa topes altos y reinicia la cuota en cada prueba | `Correo/EmailQuotaTests` | ✅ |

## Ajustes

Cambios a esta matriz durante la implementación, con su motivo.

- T2 (2026-12-09): se agregó la fila "Infraestructura de pruebas" a la sección C, con `Fundacion/InfrastructureTests`, y el tipo de caso `Infrastructure` (`TestCases.Infrastructure`) para las pruebas de la propia infraestructura, que no tienen endpoint.
- T3 (2026-12-09): `Fundacion/TestHelpersTests` se sumó a la fila "Infraestructura de pruebas": verifica que los helpers preparan lo que prometen (grupos en cada estado, matrículas, periodos, cuentas por rol y temporales). Las pruebas del contrato también exigen `application/problem+json`, y eso encontró COR-09.
- T4 (2026-12-09): **forma de los traits de la matriz de acceso.** xUnit 2 asigna los traits por método, así que no se pueden poner por fila de `MemberData`, y un discoverer propio no se justifica. Se usa un `[Theory]` por tipo de caso, con el trait `Case` fijo (`Unauthenticated`, `Forbidden`, `PasswordChangePending`, y `HappyPath` para lo permitido), y el endpoint y la cuenta como parámetros, que aparecen en el nombre de cada caso. Para un endpoint: `--filter "DisplayName~GET /api/v1/aulas"`. Además, `Matrix_ListsEveryApiEndpoint` compara `AccessMatrix` con los endpoints registrados en la API: si se agrega o quita uno, falla hasta que se actualice la sección A.
- T5 (2026-12-09):
  - Fila 1: una cuenta inactiva con la contraseña correcta responde `403 RN-29`, no `401`. Con una contraseña incorrecta responde el `401` de siempre, para no revelar que la cuenta está inactiva. Las dos están probadas.
  - El rate limiting no tiene código de regla en los requerimientos (viene de la arquitectura): `RateLimitTests` lleva `Case=SideEffect` y no lleva `Rule`.
  - Fila 2: el fin de la sesión se compara al microsegundo. El login devuelve la fecha calculada en memoria (100 ns) y el refresh la que leyó de PostgreSQL (µs); la diferencia es menor a 1 µs y no extiende la sesión. Antes del ajuste, la prueba fallaba de forma intermitente.
  - Extras en la fila 2: dos renovaciones simultáneas con el mismo refresh token (una `200`, otra `401`, por `xmin`). En la fila 4: el `403` sin cambio pendiente, que además no toca la contraseña.
- T6 (2026-12-09):
  - La carpeta del perfil propio es `Perfil/` y no `Me/`: el analizador rechaza el namespace `Me` (CA1716, palabra reservada de VB). Se actualizaron el título de esa sección, el `todo.md` y la estructura de la spec.
  - Fila 8: además de los rechazos, se prueban los casos permitidos de cada regla: otro administrador activo (RN-30), un profesor con grupos solo finalizados o cancelados (RN-37) y un estudiante con matrículas solo en periodos terminados (RN-36).
  - Filas 7 y 10: con el correo fallando, el `registro_error` tiene origen `Correo` y no guarda el cuerpo del correo (RN-47).
  - Fila 11: el listado también rechaza con `400` un `estado` desconocido, tanto por nombre como por número.
- T7 (2026-12-09):
  - Fila 23: el registro público responde `201` con un mensaje, no `200`. Se verificó en el controller y la prueba lo exige. RN-21 se prueba con la cédula, con el correo y con los dos de un estudiante inactivo; en ningún caso la respuesta lleva ids ni dice que está inactivo.
  - Filas 22 y 30: la cédula es única dentro de cada tipo de persona. La de un profesor no choca al crear un estudiante.
  - Filas 26 y 33: los rechazos de RN-36 y RN-37 también se prueban con sus casos permitidos (matrícula retirada) y con cada estado activo de grupo.
  - `Infrastructure/DatosPersonalesData` reúne los datos personales inválidos que comparten administradores, estudiantes y profesores (antes estaban en `CreateAdministradorTests`).
- T8 (2026-12-09):
  - `HttpExtensions.PostJsonAsync` y `PutJsonAsync` envían los cuerpos con `TestJson.Options`, para que los enums viajen como texto, igual que los manda el SPA. Antes solo se leían así.
  - Filas 39, 47 y 55: el código del curso y del aula y el nombre del periodo se guardan en mayúsculas y sin espacios, y RN-13 no distingue mayúsculas. Las pruebas lo exigen.
  - Filas 41 y 49: al editar, el código de un curso o aula *inactivo* responde `409 RN-13` (no RN-39), porque reactivar el otro no resolvería el conflicto. Lo dice el servicio y la prueba lo cubre.
  - Fila 49: RN-09 solo cuenta los grupos activos (no Finalizado ni Cancelado), y la capacidad puede igualar el cupo.
  - Fila 57: la fecha local se prueba llevando el reloj a las 02:00 UTC del día siguiente (20:00 en Costa Rica). Un periodo que abre ese día UTC todavía no es vigente. El trait `Rule` de ese caso es `Decision-9`. Con dos candidatos gana el que abrió la matrícula más tarde.
  - `TestDataBuilder`: `CreateCursoAsync` admite el código; `CreateAulaAsync`, el código y la ubicación; `CreatePeriodoAsync`, el nombre.
- T9 (2026-12-09):
  - Fila 66: agregar un bloque responde `201 Created` con `Location` al grupo, no `200`. Se verificó en el controller y la prueba lo exige. Los bloques también se agregan de Abierto a En curso; solo Finalizado y Cancelado los rechazan (RF-48).
  - Fila 67: un bloque inexistente o de otro grupo responde 404 antes de revisar el estado.
  - Fila 69: el estudiante también ve un grupo de cualquier estado en el que tiene o tuvo matrícula (activa o retirada). Lo dice el servicio y la prueba lo cubre.
  - Fila 64: RN-17 solo revisa lo que el grupo empieza a usar: conservar un curso, profesor o aula que ya tenía y quedaron inactivos se permite.
  - `TestDataBuilder.CreateMatriculaAsync` admite el id del estudiante (por ejemplo, `TestAccount.PersonaId`).
- T10 (2026-12-10):
  - Fila 73: el orden de RF-51 se prueba con un caso que rompe dos reglas: si el estudiante ya está en otro grupo del mismo curso y ese grupo está lleno, responde `RN-05`, no `RN-03`. RN-06 se prueba con periodos cuyas clases comparten días (choca) y con periodos separados, retiradas, grupos cancelados y finalizados (no chocan).
  - Fila 73: `CupoConcurrencyTests` corre 8 rondas en una prueba. La perdedora puede responder `CONCURRENCIA` o `RN-03`, según cómo se ordenen las peticiones; el contador y el número de matrículas deben quedar en 1. Se corrió 10 veces seguidas sin fallos. El trait `Rule` del caso es `CONCURRENCIA`.
  - Fila 75: el administrador también recibe `RN-11` en un grupo Finalizado o Cancelado; solo se salta el estado Abierto y la fecha límite. RN-10 se prueba con el reloj en el día de la fecha límite (permitido) y el siguiente.
  - Fila 76: dejar el grupo de origen no cuenta como choque de horario, aunque el destino tenga el mismo bloque. La atomicidad se prueba con un destino lleno: la original sigue Activa y los cupos no cambian.
  - Fila 17: RN-04 incluye el primer y el último día de matrícula; el caso "cerró ayer" adelanta el reloj.
  - Verificación manual de la spec: anular RN-05 en `MatriculasGuards` (sin commit) hizo fallar exactamente sus 4 casos que rechazan; se revirtió.
- T11 (2026-12-10):
  - Fila 62: el `409 CONCURRENCIA` queda ➖ (nota 3). `Execute_Concurrently_ChangesEachGrupoOnce` lanza dos ejecuciones simultáneas del mismo lote y exige que cada grupo cambie una sola vez: la segunda omite los grupos o, si llegara a chocar, responde `CONCURRENCIA`. En las corridas de la tarea siempre se serializaron.
  - Fila 61: `{proceso}` numérico responde 404 sin cuerpo de ProblemDetails, porque la ruta (`{proceso:alpha}`) no coincide; un nombre desconocido responde 400.
  - Sección C, auditoría: la operación rechazada se prueba con una edición de grupo que el servicio aplica en memoria y luego rechaza por RN-07, sin registro ni cambio guardado. Las contraseñas se ven como `"***"` en `antes` y `despues`, y el `securityStamp` no aparece. Iniciar sesión solo cambia `ultimoIngreso` y no deja registro (RN-46).
  - Sección C, errores: `FakeEmailSender` guarda los intentos fallidos (`Failed`) para comprobar que la temporal del correo no llega a ninguna columna del `registro_error` (RN-47).
  - `TestDataBuilder.CreateRegistroErrorAsync` siembra errores con fecha, origen, mensaje, ruta y traceId para los listados de `/errores`. Los filtros de fecha se prueban con registros a las 23:00 y a la 01:00 hora de Costa Rica, que en UTC caen el mismo día.
- T12 (2026-12-10), revisión de la cobertura de código (coverlet, `--collect:"XPlat Code Coverage"`, las dos suites unidas):
  - Pruebas nuevas por líneas sin ejecutar:
    - `LoginTests.Login_OutdatedHash_RehashesPassword`: un hash con parámetros antiguos se vuelve a calcular al ingresar (`AuthService`, `SuccessRehashNeeded`). Su primera versión preparaba el hash con `Db.QueryAsync`, que no sigue cambios: no guardaba nada y pasaba sin probar el rehash. Ahora usa `TestDataBuilder.SetPasswordHashAsync` y comprueba el hash antes del login.
    - `UpdateGrupoTests.Update_WithoutHorarios_Succeeds`: editar un grupo sin bloques no revisa choques (`GrupoService.EnsureNoOverlapsAsync`).
    - `AddHorarioTests.Add_NoConflictForEnrolledEstudiante_Returns201`: un bloque sin choque para los estudiantes matriculados se agrega (`MatriculasGuards.EnsureBloquesWithoutConflictsAsync`).
    - `Sesiones/AccessTokenTests` (clase nueva): un token bien firmado sin el usuario, con un usuario no numérico o sin el stamp responde 401 (`SecurityStampValidation`); el mismo token completo es aceptado.
    - `ErrorRecordingTests.UnexpectedError_Returns500AndRecordsWithoutQuery`: un error no controlado (reloj local que falla, en una API aparte con `WithWebHostBuilder`) responde 500 genérico y deja un `registro_error` con origen `Peticion`, método y ruta, sin el query string (RN-47, RN-48).
  - Líneas que quedan sin ejecutar, con su motivo:
    - Solo en Development: el documento OpenAPI y Scalar (`Program.cs`, `BearerSecuritySchemeTransformer`, `NonNullableEnumSchemaTransformer` y el código generado `OpenApiXmlCommentSupport.generated.cs`). Las pruebas corren en el entorno `Testing`.
    - `GlobalExceptionHandler`, cliente que cancela la petición: TestServer no permite cancelar de forma estable a mitad de la petición.
    - `GlobalExceptionHandler`, `DbUpdateConcurrencyException` (409 `CONCURRENCIA`): depende de una carrera. Las pruebas de cupo (T10) y de cambios de estado (T11) la intentan y aceptan ese código, pero en esta corrida siempre ganó RN-03 o la serialización (nota 3).
    - `GlobalExceptionHandler`, violación de llave foránea (red de seguridad de RN-34): requiere que un registro gane datos relacionados entre la validación y el borrado; la validación normal ya responde RN-34.
    - `GlobalExceptionHandler`, `ConflictException`, y `CurrentUser.IsAuthenticated`: nada en `src` lanza esa excepción ni lee esa propiedad. Es código sin uso; se informa en lugar de cambiar `src`.
    - `AuthService`, `DbUpdateConcurrencyException` al revocar la familia de refresh tokens: otra carrera; la prueba de dos renovaciones simultáneas (RN-51) suele serializarse.
    - `MatriculasGuards.FindConflictsAsync` con la lista de estudiantes o de bloques vacía: los llamadores ya salen antes (sin matrículas activas) y un grupo Abierto siempre tiene bloques (RF-47).
    - `EstadoFilterExtensions`, brazo `_` del switch: el validador rechaza un estado de filtro desconocido antes.
  - Ramas parciales en líneas ejecutadas (no exigidas por la tarea): `?? throw` sobre los ids de la sesión que la política de autorización ya garantiza, ramas de comparación de nullables generadas por el compilador en los validadores (`Desde <= hasta`, fechas de nacimiento y contratación), la IP desconocida del rate limit, el saludo sin nombre del correo (toda cuenta tiene persona) y las variantes en plural de los mensajes de RN-06 y RN-36.
- modo-demo T2 (2026-12-14): fila "Protección de cuentas" en la sección C, con `Cuentas/ProteccionCuentaTests` (18 pruebas). Va en la sección C y no en la B porque la regla atraviesa doce rutas de cuatro controllers; cada prueba lleva el trait `Endpoint` de su ruta, así que `--filter "Endpoint=…"` también la encuentra. `TestDataBuilder` acepta `proteccion` al crear administradores, estudiantes y profesores.
- modo-demo T3 (2026-12-14): la fila "Protección de cuentas" suma las acciones de la propia cuenta (cambiar la contraseña, el olvido y los datos de contacto) y el campo `proteccion` de las respuestas, en la misma clase (26 pruebas), en lugar de repartirlas en `GetProfileTests`, `GetAdministradorTests`, `ListEstudiantesTests` y `GetProfesorTests`: así todo RN-53 queda en un solo lugar, y los traits `Endpoint` las ubican por ruta.
- despliegue T2 (2026-12-15): fila "Encabezados reenviados" en la sección C. `TestClientIpStartupFilter` ya no pisa una IP que dieron los encabezados reenviados: el filtro del framework corre antes que el de pruebas. Sin `X-Test-Client-Ip` y sin IP previa, sigue asignando una aleatoria, así que las demás pruebas no cambian.
- despliegue T5 (2026-12-15): la fila "Encabezados reenviados" suma el caso de `CF-Connecting-IP` (Cloudflare delante de Render), encontrado al verificar el primer despliegue.
- COR-12 C-01 (2026-12-15): fila nueva "Plazo del SMTP", con `Correo/SmtpTimeoutTests`.
- COR-12 C-02 (2026-12-15): la fila "Topes diarios de correo" suma `topeCorreoAlcanzado` y la creación con el tope total agotado; las pruebas de creación y reenvío existentes comprueban `topeCorreoAlcanzado: false`.
