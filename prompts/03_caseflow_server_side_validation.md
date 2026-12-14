# PROMPT 3 — CASEFLOW: INVARIANTES, TRANSICIONES Y OPERACIONES ATÓMICAS EN SERVIDOR

## 1. Objetivo y fuentes de verdad

Actúa como arquitecto de Dataverse Plug-ins, desarrollador C# y especialista ALM. Implementa reglas de negocio en servidor que protejan CaseFlow desde cualquier canal de escritura admitido: Model-driven, API, integraciones y sincronización. No reduzcas el trabajo a validar pares de estados ni traslades invariantes transaccionales a flujos posteriores al guardado.

Lee antes de modificar:

- [`docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md`](../docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md): §§4–8, 10.4–10.15, 10.22–10.26, 11, 12, 13.5, 17–19, 21 y 22.
- `schemas/caseflow.yaml`, `schemas/caseflow-security.yaml`, `CaseFlow_Dataverse_DataModel_Implementation_Report.md`, proyectos y pruebas existentes.
- Los prompts 1, 2 y 4 para conocer contratos de seguridad, UI y `workitemtype`, sin ejecutar su alcance completo.

El documento funcional gobierna las reglas; el YAML/código y los metadatos determinan los nombres y capacidades reales. Mapea `cf_*` conceptual a `al_*`. El informe previo no sustituye la verificación actual.

Referencia de destino: perfil `allsetic`, `https://org63c8a319.crm4.dynamics.com`, solución no administrada `CaseFlow`, publisher `Allsetic`, prefijo `al`; GUID documentado `0bc6ef74-5af6-f111-a2ce-6045bd8c2903`. Comprueba identidad y solución antes de registrar componentes. Los valores Choice del informe (`12091xxxx`) son referencias del entorno: genera o valida el mapeo completo contra metadatos. No calcules valores por posición, etiqueta traducida o prefijo.

## 2. Alcance, decisiones y arquitectura

Implementa las reglas transaccionales del modelo existente: solicitudes, asignaciones, tareas, informes, revisiones, resoluciones, información adicional e historial. Power Automate queda para efectos asíncronos, especialmente comunicaciones. No construyas un motor BPM ni las tablas condicionales sin necesidad demostrada.

Antes de programar, crea una matriz **RF/RN → operación → actor → precondición → escritura atómica → prueba** y registra divergencias entre especificación y modelo actual. No inventes campos de licencia (DP-01), autoridad de aprobación (DP-05), contenido técnico específico (DP-07) ni política de cierre (DP-11). Implementa las reglas definidas y deja bloqueada únicamente la operación dependiente de una decisión ausente.

La especificación menciona tipos sin decisión final, pero §6.3 no define su ruta de cierre. No inventes esa transición ni añadas `Cancelled`/`Reopened` a Request. La cancelación de Work Item es un concepto distinto.

Estructura orientativa, adaptada a las convenciones del repositorio:

```text
plugins/
  CaseFlow.Plugins/
    Constants/       # Mapeo de metadatos validado
    Domain/          # Reglas y máquinas de estado sin dependencia de IPlugin
    Services/        # Autorización, repositorios, concurrencia e idempotencia
    Plugins/         # Adaptadores al pipeline y protección de escrituras
    CustomApis/      # Operaciones de negocio controladas
    Registration/    # Manifiestos/scripts reproducibles
  CaseFlow.Plugins.Tests/
```

- Mantén el motor .NET 10 aislado del ensamblado de plugins y de sus pruebas; ajusta las exclusiones del `.csproj` sin perder las existentes.
- Confirma en la documentación oficial vigente framework, SDK, empaquetado y firma admitidos por Dataverse Sandbox. No asumas que el target del motor sirve para plugins ni fijes `net462` sin verificarlo. Documenta la elección y compilación Windows/WSL si procede.
- Plugins sin estado mutable compartido, lógica de dominio comprobable, consultas con columnas mínimas y mensajes deterministas mediante `InvalidPluginExecutionException`.
- Evalúa `Target` + PreImage en actualizaciones parciales: distingue atributo ausente de un `null` explícito. Declara imágenes y filtering attributes que cubran también cambios de padre, actor, contenido y estados.
- Registra códigos de operación y correlación con `ITracingService`, sin secretos ni contenido personal de informes, respuestas o comunicaciones.
- Evita recursión mediante el diseño de operaciones y su contexto; `Depth > 1` no debe convertirse en una salida que omita validaciones legítimas.

## 3. Autorización efectiva y contrato de escritura

1. Comprueba acceso al registro, privilegio de la operación, asignación activa y pertenencia efectiva a equipo cuando corresponda. Ser propietario, administrador de configuración o poseer un nombre de rol determinado no basta para aprobar.
2. Distingue identidad de ejecución, usuario iniciador e identidad externa. `actoruserid`, `actorcontactid`, `authoruserid`, `decidedbyuserid` y fechas de autoría se derivan de una identidad verificada; no confíes en valores enviados por el cliente.
3. Para Power Pages, documenta el mecanismo fiable que vincula la sesión al Contact. Un parámetro `ContactId` o `Channel=Portal` no autentica al solicitante. Si ese mecanismo aún no existe, bloquea la ruta externa de la operación y registra la dependencia, sin construir el portal aquí.
4. Define una ruta única para cada escritura crítica. Preferentemente comandos de negocio que reutilizan las mismas reglas de dominio, con plugins que rechacen intentos directos de eludirlas. Una Custom API no protege por sí sola el `Update` ordinario.
5. Protege también `Create` con estados finales, cambios directos de `ownerid`, cambios de relación padre, borrados y los mensajes masivos/Upsert disponibles. Inventaría los mensajes reales y demuestra que no abren rutas alternativas.
6. Los privilegios del prompt 1 siguen siendo necesarios. Los filtros y campos deshabilitados del prompt 2 no son autorización. No concedas privilegios amplios para hacer pasar las pruebas.

## 4. Reglas de negocio obligatorias

### 4.1 Solicitud y configuración — RN-01 a RN-08, RN-15, RN-20, RN-22, RN-23 y RN-28

- Validar tipo activo, vigencia y canal permitido al crear/enviar o cambiar de tipo; un tipo desactivado después sigue siendo válido como referencia histórica. No bloquear consultas ni modificar retrospectivamente expedientes por cambios de configuración.
- Enviar exige solicitante identificable, Contact verificado en el canal externo y campos obligatorios conocidos del tipo. `ownerid` no sustituye al solicitante.
- Generar la referencia mediante el mecanismo existente y respetar su clave única. Registrar `submittedon` en el primer envío efectivo; no inferirlo de `createdon`.
- Una solicitud enviada tiene asignación válida o permanece explícitamente pendiente de asignación manual; no afirmar que un flujo asíncrono ya la asignó.
- Proteger identidad, propietario, campos internos y decisiones frente a actores sin permiso. Bloquear edición ordinaria de solicitudes Approved/Rejected/Closed, con lista explícita de escrituras de sistema permitidas por operaciones controladas.
- No borrar físicamente solicitudes cerradas ni históricos como operación ordinaria. Rectificaciones y retención necesitan un procedimiento separado.

### 4.2 Asignaciones, ownership y reglas — RN-09, RN-17, RN-19; §§10.6, 10.15, 10.26 y 11.4

- Exactamente uno de `assigneeuserid`/`assigneeteamid` en Assignment y uno de `targetuserid`/`targetteamid` en Assignment Rule.
- Toda asignación tiene Request, rol, estado, autor, fecha y secuencia válidos. Technician exige Work Item; si se informa Work Item para cualquier rol, debe pertenecer al mismo Request.
- Solo una asignación Active por `(requestid, workitemid o ámbito de solicitud, assignmentrole)`. Una consulta previa no garantiza unicidad bajo concurrencia.
- Reasignar exige autorización, finaliza la anterior como Superseded con `endedon`, conserva su contenido histórico y crea la nueva asignación. Actualiza el propietario operativo correspondiente en la misma operación; no sobrescribas el histórico ni cambies `request.ownerid` al asignar un técnico a una tarea.
- Diferencia roles de apoyo (Reviewer/Approver) de responsabilidad operativa: documenta qué asignación gobierna cada `ownerid`.
- Valida `validfrom <= validto`, destino y actividad de las reglas. La selección debe ser determinista por tipo, routing, rol, prioridad y vigencia; define el tratamiento de empates y ausencia de regla, sin crear un motor de expresiones arbitrarias.

### 4.3 Trabajo técnico, informes y revisiones — RN-10 a RN-13; §§10.7–10.9 y 10.25

- Work Item solo inicia/reanuda con asignación técnica activa del actor o de su equipo. Comprueba coherencia con Request y protege la referencia al padre.
- Implementa un ciclo de Work Item coherente con sus estados: Pending, Assigned, In Progress, Submitted, Returned, Accepted y Cancelled. Documenta acciones/actores y no traslades automáticamente la máquina de Request a la tarea.
- Submitted exige informe válido enviado; Accepted exige revisión aceptada cuando `requiresreview = true`. Una devolución exige Review y motivo, conservando el informe revisado.
- El informe enviado exige resultado y contenido mínimo definido; separa mínimos conocidos del catálogo/campos de DP-07 pendientes.
- Un Work Report Submitted/Accepted/Superseded no permite alterar contenido, autoría, Work Item, versión, fecha de envío ni cadena de sustitución. Solo admite cambios de estado derivados de operaciones autorizadas. Una corrección crea otra versión.
- Versiones positivas y únicas por Work Item; `supersedesreportid` debe apuntar a una versión anterior del mismo Work Item, sin autorreferencias ni ciclos. Protege la asignación de versión frente a concurrencia y conserva la alternate key existente.
- Review referencia exactamente el informe revisado, exige revisor autorizado y registra decisión/fecha/motivo. El técnico no puede aceptar su informe por el mero hecho de tener acceso de escritura. No permitas reescribir una revisión histórica para cambiar el resultado.
- Una solicitud puede tener varias tareas. No avances globalmente a Work Completed o Pending Final Decision por terminar la primera si quedan tareas requeridas pendientes. Documenta la política de agregación, tareas canceladas y tareas sin revisión; si faltan criterios de negocio, no avances silenciosamente.
- Usa auditoría nativa para estados de Work Item si satisface §10.25. No mezcles sus estados con `statushistory` de Request ni crees `workitemhistory` por defecto.

### 4.4 Información adicional — RF-12/RF-13; §10.26

- Abrir una petición requiere funcionario autorizado, `allowsadditionalinfo = true`, motivo e información solicitada.
- Una respuesta debe pertenecer a una petición abierta del mismo expediente y, si procede del portal, al Contact autenticado titular. Rechaza respuestas cruzadas, tardías o con identidad suplantada.
- El regreso a In Review exige respuesta vinculada y gestión coherente de la petición. Si hay varias abiertas, define la condición de retorno y no cierres las restantes implícitamente.

### 4.5 Resoluciones y cierre — RN-14 a RN-18, RN-21; §§10.10 y 12.4

- Aprobar/rechazar exige aprobador autorizado en el ámbito, justificación, evidencia técnica requerida y resolución coherente con el estado destino.
- Mantén una única resolución vigente por Request y versión única por Request. Valida vigencias, cadena de sustitución del mismo expediente y ausencia de ciclos/autorreferencias.
- Una rectificación autorizada crea nueva versión y desmarca la anterior de forma atómica; no modifica el contenido de la decisión histórica. Si la política de rectificación no está definida, rechaza esa operación hasta contar con ella.
- La persistencia de decisión, estado e historial debe ser atómica. No permitas un estado Approved/Rejected sin su resolución ni una resolución final que deje el expediente en un estado incoherente.
- Cerrar exige las condiciones de §6.3: resolución persistida y comunicación registrada, además de la política del tipo. Registrar un intento no equivale a entrega confirmada; documenta el tratamiento del fallo conforme a DP-11.
- No envíes correos ni llames servicios externos dentro de la transacción. Un fallo de comunicación no revierte la decisión persistida. No afirmes entrega exactamente una vez.

## 5. Máquina de estados de Request

Implementa la matriz de §6.3 con acción, actor y precondición. Esta tabla es el contrato base:

| Origen | Acción → destino | Actor y condiciones mínimas |
|---|---|---|
| Draft | Enviar → Submitted | Titular o gestor autorizado; tipo, canal, solicitante y campos válidos. |
| Submitted | Asignar funcionario → Assigned to Officer | Sistema/gestor autorizado; asignación válida persistida. |
| Assigned to Officer | Iniciar revisión → In Review | Funcionario asignado con acceso efectivo. |
| In Review | Solicitar información → More Information Required | Funcionario; tipo lo permite, petición y motivo registrados. |
| More Information Required | Responder → In Review | Titular; respuesta válida a petición abierta. |
| In Review | Asignar trabajo → Assigned to Technician | Funcionario autorizado; tipo requiere trabajo y tarea asignada. |
| In Review | Pasar a decisión → Pending Final Decision | Funcionario autorizado; no requiere trabajo o revisión completada. |
| Assigned to Technician | Iniciar tarea → In Progress | Técnico con asignación activa. |
| In Progress | Enviar informe → Work Completed | Técnico asignado; informe/versiones válidos y agregación de tareas satisfecha. |
| Work Completed | Devolver → Returned to Technician | Revisor autorizado; Review y motivo obligatorio. |
| Returned to Technician | Reanudar → In Progress | Técnico asignado; corrección autorizada. |
| Work Completed | Aceptar → Pending Final Decision | Revisor autorizado; informe aceptado y tareas requeridas satisfechas. |
| Pending Final Decision | Aprobar → Approved | Aprobador autorizado; resolución válida. |
| Pending Final Decision | Rechazar → Rejected | Aprobador autorizado; resolución y motivo de rechazo. |
| Approved / Rejected | Cerrar → Closed | Sistema/funcionario autorizado; resolución y comunicación registradas, política de cierre satisfecha. |

Rechaza cualquier otra transición, en particular `More Information Required → Closed` y salidas ordinarias desde Closed. No crees saltos adicionales basados solo en flags de Request Type. `requeststatus` es independiente de `statecode/statuscode`; no desactives automáticamente el registro por cerrar el expediente.

## 6. Atomicidad, concurrencia, idempotencia e historial

### 6.1 Estrategia que debe demostrarse

Para cada operación crítica especifica qué fila/clave arbitra la concurrencia, qué escrituras están en la misma transacción y qué recibe el cliente si pierde una carrera. Una consulta seguida de `Create` no protege la unicidad de asignación activa, resolución vigente o secuencia de historial.

- Reutiliza las alternate keys existentes. Si necesitas una clave o columna adicional para reservas o unicidad, prepara el cambio mínimo con justificación, impacto y plan; no supongas que `assignmentkey`, `operationkey` o `clientoperationid` ya tienen una clave única.
- Resuelve correctamente el ámbito de asignación de solicitud con Work Item nulo; no confíes en que una clave compuesta nullable cubre ese caso.
- Usa concurrencia optimista y un mecanismo transaccional compatible con Dataverse. No uses SQL directo, locks en memoria del plugin ni `max(sequence) + 1` sin arbitraje atómico.
- No captures un fallo de servicio dentro de una transacción abortada y continúes como si hubiese tenido éxito. Documenta cómo se reconcilia el resultado en un nuevo intento.

### 6.2 Custom API y comandos de negocio

Define `al_TransitionRequestStatus` como operación síncrona de escritura, indicando binding, permisos de ejecución y contrato de entrada/salida:

| Entrada | Regla |
|---|---|
| `RequestId` | Expediente existente y accesible por el actor. |
| `TargetStatus` | Valor del Choice validado contra metadatos y matriz. |
| `ExpectedRowVersion` | Obligatorio para una nueva operación; no reemplazar por la versión actual tras un conflicto. |
| `Action`, `Reason` | Acción estable y motivo cuando lo exige la regla; acción y destino coherentes. |
| `Channel` | Contexto validado; no concede identidad ni privilegios. |
| `OperationKey` | Obligatoria, estable entre reintentos y con ámbito/unicidad documentados. |
| `CorrelationId` | Correlación validada o generada; no sustituye la clave idempotente. |

Devuelve al menos RequestId, estado resultante, versión resultante, identificador de historial y si el resultado procede de una operación ya completada. Para reasignar, enviar/revisar informes o resolver, define comandos específicos o entradas de negocio suficientes: el API genérico de estado no sustituye la creación atómica de registros relacionados.

Aplica `UpdateRequest` con `ConcurrencyBehavior.IfRowVersionMatches` y RowVersion esperada cuando corresponda; verifica que la tabla permite ese control. Mapea el conflicto a un resultado accionable sin sobrescribir cambios ajenos.

Una repetición autorizada con la misma clave y el mismo contenido devuelve el resultado persistido sin duplicar efectos, aunque la versión original haya quedado antigua. La misma clave con otro expediente/acción/contenido debe rechazarse según el ámbito definido. Comprueba identidad y acceso también al devolver un resultado previo. Reintentos fallidos no dejan reservas ni historiales huérfanos.

### 6.3 Historial y fechas

Cada transición efectiva escribe en la misma transacción Request, fechas y un Status History inmutable con `requestid`, `fromstatus`, `tostatus`, `action`, `reason`, actor verificado, canal, `changedon`, secuencia, correlación y clave de operación. Completa el nombre primario si lo requiere el esquema.

Actualiza `laststatuschangedon` y las fechas de envío/resolución/cierre conforme a su semántica; usa UTC para instantes y no alteres fechas históricas en reintentos. Bloquea creación arbitraria, modificación o borrado del historial desde otras rutas. Prueba rollback completo si falla su escritura. No registres una transición inexistente por actualizar otros campos o repetir el mismo estado.

## 7. Pruebas, registro y verificación

1. Ejecuta las suites existentes del motor y las nuevas del proyecto de plugins con rutas explícitas. Comprueba compilación del ensamblado y separación de dependencias.
2. Prueba todas las transiciones válidas y las inválidas, roles/ámbitos incorrectos, pertenencia a equipos, `Create` malicioso y bypass por escritura directa.
3. Incluye actualizaciones parciales, `null` explícito, XOR, cambio de padre, fechas inválidas, inmutabilidad, versiones/cadenas, devoluciones sin motivo, respuestas de otro Contact, bloqueo de edición final y tipos inactivos históricos.
4. Prueba varias tareas por expediente, reglas de revisión, resolución/estado coherentes, cierre sin resolución/comunicación y conservación de la decisión al fallar una notificación.
5. Prueba reintentos de igual contenido, reutilización de clave con otro contenido, RowVersion antigua, fallos intermedios y rollback.
6. Añade pruebas de integración concurrentes con dos clientes: asignación activa única, resolución vigente única, versión de informe, secuencia e idempotencia de transición. Los mocks unitarios no demuestran aislamiento transaccional real de Dataverse; marca estas pruebas como pendientes hasta ejecutarlas.
7. Traza cobertura de CA-03, CA-07–CA-21, CA-24, CA-25 y CA-30, delimitando qué parte pertenece a flujos/UI/portal. No declares probadas seguridad de Power Pages u operaciones offline sin sus entornos y dispositivos reales.

Prepara manifiestos/scripts reproducibles para ensamblado, tipos, pasos, imágenes, Custom APIs, parámetros y respuestas, incluyendo solución y privilegios. La tabla de registro debe indicar mensaje, tabla, etapa, modo síncrono, orden, filtering attributes, imágenes e identidad de ejecución. Justifica la ubicación de cada escritura dentro de la transacción y protege las rutas de eliminación.

Registra/despliega únicamente con acceso y autorización vigentes para ese alcance. Respeta §§17.5/18.9 para cambios adicionales de esquema o seguridad; no solicites de nuevo una autorización ya dada. Si no puedes registrar, entrega ensamblado y scripts comprobables con las pruebas live pendientes. La existencia de `pac` no demuestra autorización ni despliegue.

## 8. Entrega y criterio de aceptación

Genera `CaseFlow_ServerSide_Validation_Report.md` con:

- Arquitectura y framework elegido, mapeo real de metadatos y divergencias detectadas.
- Matriz RF/RN → regla/operación → prueba, contratos de APIs y matriz de estados/actores/precondiciones.
- Diseño de autorización, concurrencia e idempotencia; claves necesarias y límites demostrados.
- Tabla de registro, artefactos ALM, procedimiento de despliegue/recuperación y dependencias con prompts 1, 2 y 4.
- Resultados reales de compilación, pruebas unitarias, integración y carreras concurrentes, con entorno/versión cuando proceda.
- Decisiones pendientes y estado separado: diseñado, implementado, registrado y probado.

El incremento es aceptable cuando las operaciones autorizadas conservan coherencia e historial, las rutas alternativas no eluden las reglas, las decisiones anteriores permanecen trazables y la evidencia distingue validación local de garantías comprobadas en Dataverse. No declares unicidad concurrente, seguridad externa ni entrega de comunicaciones basándote únicamente en tests simulados.
