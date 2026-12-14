# PROMPT 2 — CASEFLOW: FORMULARIOS Y BANDEJAS OPERATIVAS PARA MODEL-DRIVEN

## 1. Objetivo y fuentes de verdad

Actúa como arquitecto de experiencia Model-driven y desarrollador C# del repositorio `allsetic-dataverse-engine`. Implementa formularios y vistas declarativos en `schemas/caseflow-ui.yaml`, ampliando el motor solo cuando sea necesario para cumplir el proceso funcional.

Lee antes de modificar:

- [`docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md`](../docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md): §§4, 6–8, 10.3–10.15, 10.24, 11, 14.2, 14.4, 15.2, 15.6, 17–19, 21 y 22.
- `schemas/caseflow.yaml`, `schemas/caseflow-security.yaml` y `CaseFlow_Dataverse_DataModel_Implementation_Report.md`.
- `Models/SchemaDefinition.cs`, `Services/SchemaService.cs`, `Services/SchemaValidator.cs`, `Services/ComponentXml.cs`, `Services/UserInterface.cs`, `Services/ProvisioningService.cs`, ejemplos YAML y pruebas existentes.
- Los prompts 1, 3 y 4 para identificar dependencias, sin ejecutar automáticamente su alcance.

La especificación define el comportamiento objetivo, no demuestra que esté desplegado. Sus nombres `cf_*` son conceptuales: utiliza los nombres `al_*` del esquema y valida los metadatos cuando haya conexión. El informe previo es evidencia histórica, no una inspección actual.

Referencia de destino: `https://org63c8a319.crm4.dynamics.com`, perfil `--env allsetic`, solución no administrada `CaseFlow`, publisher `Allsetic`, prefijo `al`. El GUID documentado de la solución es `0bc6ef74-5af6-f111-a2ce-6045bd8c2903`; comprueba su correspondencia antes de escribir y no lo reutilices en otro entorno.

## 2. Alcance y reglas de ejecución

1. Crea un formulario `Main` y una vista pública general para cada una de las 12 tablas del esquema base, más las bandejas de §5. Si el esquema ha evolucionado, registra las diferencias y conserva el alcance acordado.
2. No crees la Model-driven App, Sitemap, Power Pages, Canvas, flujos ni comandos de transición en este incremento. Los formularios y vistas deben quedar preparados para integrarse después en la aplicación.
3. Las tablas `workitemhistory`, `documentrecord`, `licensedetails` y `automationoperation` quedan fuera de este incremento. No inventes los campos de licencia pendientes en DP-01.
4. `workitemtype` es una **columna Choice**, no una tabla. Inclúyela en Work Item si el incremento del prompt 4 ya la ha incorporado; su ausencia no bloquea el resto de la UI.
5. Usa nombres explícitos `CaseFlow ... Main` y `CaseFlow - ...`. No sobrescribas componentes administrados, formularios/vistas del sistema ni personalizaciones ajenas al YAML.
6. Conserva los cambios locales existentes. Trabaja con el runtime disponible; usa WSL solo si el repositorio o el entorno lo requieren.
7. Completa archivos, pruebas y plan antes del despliegue. Respeta las autorizaciones vigentes de la sesión y §§17.5/18.9 del documento; no vuelvas a solicitar una ya concedida. Si falta acceso o autorización para un paso remoto, entrega el trabajo local verificable y registra ese paso como pendiente.

## 3. Ajustes del motor necesarios

Haz primero un inventario de capacidades presentes y ausentes. No reimplementes funcionalidades que ya existan:

- `SchemaDefinition.Imports` y `SchemaService.Load` ya admiten importación. Usa `imports: [caseflow.yaml]` relativo al archivo UI, sin duplicar tablas, columnas, relaciones, Choices ni roles de seguridad. Prueba que se conserva la solución y que imports inválidos se rechazan con un error claro.
- Completa los controles que falten para Autonumber y Email. Valida también Memo, Boolean, Choice, fechas y lookups a tablas propias y estándar. Contrasta los identificadores de control con el FormXML soportado antes de incorporarlos.
- Resuelve atributos estándar (`ownerid`, identificador primario, fechas de auditoría cuando se usen) sin anteponerles `al_`. Conserva los nombres de tablas estándar al resolver destinos de lookups.
- Añade una declaración compatible de campos de solo lectura y subgrids relacionados si el modelo actual no la admite. Define su sintaxis, validación y XML con ejemplos; no emitas propiedades YAML que el cargador ignore o no soporte.
- Amplía filtros solo en lo necesario: grupos AND/OR, conjuntos de estados, operadores por usuario/equipo actual y joins con semántica explícita. No fijes GUID de usuarios/equipos. Prueba que un filtro en un `outer join` no se confunde con filtrar la tabla raíz y evita duplicados por relaciones 1:N.
- Los filtros Choice deben usar los valores reales de metadatos, nunca índices de lista ni números inferidos del prefijo del publisher. Define cómo se resuelven etiquetas/referencias simbólicas durante `plan` y `apply`; la validación offline comprueba estructura y catálogo sin inventar valores remotos.
- La comparación de formularios existente basada solo en la secuencia de campos no basta para detectar cambios de pestañas, etiquetas, solo lectura o subgrids. Compara semánticamente los elementos gestionados por el YAML, con identificadores estables o normalización documentada. No declares `EXISTS` si difiere una propiedad funcional.
- Gestiona actualizaciones de formularios propios de manera explícita y compatible con el control de actualizaciones del motor. Un `CONFLICT` o `UNSUPPORTED UPDATE` debe impedir `apply`, nunca resolverse borrando y recreando el formulario.
- Verifica la publicación de los componentes afectados en el flujo real de aprovisionamiento y su pertenencia a `CaseFlow`.

## 4. Formularios orientados al proceso

Los campos siguientes son nombres cortos del YAML; resuélvelos contra el esquema, incluyendo lookups declarados mediante relaciones. Usa etiquetas legibles en el idioma configurado (`languageCode`, actualmente 1033), no nombres lógicos como etiquetas finales.

### 4.1 Solicitud: `CaseFlow Request Main`

Sigue §14.2 del documento:

| Pestaña/sección | Contenido |
|---|---|
| Resumen | `requestnumber`, `name`, `requesttypeid`, `requeststatus`, `priority`, `ownerid`. Referencia, estado y propietario visibles sin recorrer todo el formulario. |
| Solicitante | `applicantcontactid`, `applicantaccountid`. Diferenciar identidad externa y responsable interno. |
| Datos de solicitud | `description`, `sourcechannel`, `routingkey`, `externalreference`. Sin datos de licencia inventados. |
| Fechas | `receivedon`, `submittedon`, `laststatuschangedon`, `resolvedon`, `closedon`, con semántica coherente con el esquema. |
| Asignaciones | Subgrid de asignaciones activas e histórico, con rol, usuario/equipo, fechas y motivo. |
| Trabajo técnico | Subgrid de Work Items del expediente; navegación desde cada tarea a sus informes y desde cada informe a sus revisiones. |
| Información adicional | Peticiones del expediente y navegación a sus respuestas. |
| Resolución | Resolución vigente e histórico; distinguir `publicmessage` de `internalnotes`. |
| Historial y comunicaciones | Transiciones ordenadas por secuencia/fecha y comunicaciones resumidas según permisos. |

Los subgrids deben filtrar por la relación con el registro actual y referenciar vistas existentes o creadas en este incremento. No uses una vista global como sustituto de una relación. Documenta el comportamiento de estas secciones en registros aún no guardados.

### 4.2 Resto de formularios `Main`

| Tabla | Secciones y campos mínimos |
|---|---|
| `requesttype` | General: `name`, `code`, `description`, `isactive`, `sortorder`, `defaultpriority`. Capacidades: `portalenabled`, `requirestechnicalwork`, `requiresfinaldecision`, `allowsadditionalinfo`, `offlineeligible`. Enrutamiento/vigencia: `defaultofficerteamid`, `defaultapproverteamid`, `validfrom`, `validto`. |
| `assignment` | `name`, `requestid`, `workitemid`, `assignmentrole`, `assignmentstatus`, `assigneeuserid`, `assigneeteamid`, `assignedbyuserid`, `assignedon`, `endedon`, `reason`, `sequence`, `assignmentkey`. Histórico para consulta; reasignación mediante operación controlada. |
| `workitem` | `name`, `requestid`, `workitemtype` si existe, `description`, `workitemstatus`, `priority`, `ownerid`, `requiresreview`, `offlineeligible`, `sequence`; fechas `assignedon`, `startedon`, `dueon`, `submittedon`, `completedon`; subgrids de asignaciones e informes versionados. |
| `workreport` | `name`, `workitemid`, `versionnumber`, `reportstatus`, `result`, `summary`, `findings`, `recommendation`, `authoruserid`, `submittedon`, `supersedesreportid`, `clientoperationid`; subgrid de revisiones. |
| `review` | `name`, `workreportid`, `reviewdecision`, `revieweruserid`, `reviewedon`, `comments`, `returnreason`; visibilidad clara del motivo de devolución. |
| `resolution` | `name`, `requestid`, `decision`, `iscurrent`, `versionnumber`, `decidedbyuserid`, `decidedon`, `reason`; separar `publicmessage` e `internalnotes`; `effectivefrom`, `effectiveto`, `supersedesresolutionid`. |
| `statushistory` | `name`, `requestid`, `fromstatus`, `tostatus`, `action`, `reason`, `actoruserid`, `actorcontactid`, `actorchannel`, `changedon`, `sequence`, `correlationid`, `operationkey`. Consulta de solo lectura. |
| `informationrequest` | `name`, `requestid`, `informationstatus`, `requestedbyuserid`, `requestedon`, `dueon`, `closedon`, `question`, `publicinstruction`, `reason`; subgrid de respuestas. |
| `informationresponse` | `name`, `informationrequestid`, `respondercontactid`, `submissionchannel`, `submittedon`, `response`. Lectura en back-office de respuestas recibidas. |
| `communicationlog` | Resumen: `name`, `requestid`, `eventtype`, `channel`, `deliverystatus`, `attemptcount`, `lastattempton`, `senton`. Detalle restringido: `recipientcontactid`, `recipientemail`, `templatecode`, `idempotencykey`, `externalmessageid`, `errorcategory`, `correlationid`, `errordetail`. |
| `assignmentrule` | `name`, `requesttypeid`, `assignmentrole`, `routingkey`, `targetuserid`, `targetteamid`, `sortorder`, `isactive`, `validfrom`, `validto`, `description`. |

### 4.3 Edición y seguridad

- `requeststatus`, referencias generadas, autores, fechas automáticas, secuencias, claves técnicas y estados controlados se muestran de solo lectura. No ofrezcas edición libre del estado de negocio ni lo equipares a `statecode/statuscode`.
- No presentes Assignment, Resolution, Review o los históricos como una vía libre para eludir operaciones de servidor. Documenta qué acciones dependen del prompt 3 y mantén la consulta útil aunque no estén desplegadas.
- Los informes enviados y resoluciones anteriores no se sobrescriben. Si la edición condicional de borradores necesita JavaScript/Business Rules fuera de alcance, utiliza una presentación conservadora de consulta y documenta la edición controlada pendiente; una propiedad estática no implementa una regla dinámica.
- Crea `QuickCreate` solo si la tabla lo permite y todos los datos/validaciones de la operación están disponibles. No lo habilites para históricos ni para decisiones o transiciones que requieran operaciones controladas. Justifica inclusiones y omisiones.
- Ocultar/deshabilitar controles y filtrar vistas no constituye seguridad. Mantén la dependencia de los roles del prompt 1 y las validaciones del prompt 3. Revisa especialmente las tablas Organization-owned y los datos técnicos/personales del Communication Log.

## 5. Vistas y bandejas funcionales

Además de una vista `CaseFlow - All <Plural>` por tabla, implementa:

| Bandeja | Criterio funcional |
|---|---|
| Requests Pending Assignment | `Submitted` sin asignación administrativa activa; evita duplicar solicitudes por joins. |
| My Requests | Asignación operativa al usuario actual; define y comprueba su coherencia con `ownerid`. |
| My Team Requests | Solicitudes de los equipos del usuario actual; no confundir propiedad directa con pertenencia a equipo. |
| Requests In Review | `In Review`. |
| Requests Awaiting Information | `More Information Required`. |
| Requests Pending Final Decision | `Pending Final Decision`. |
| Closed Requests | `Closed`, aunque el registro siga técnicamente activo. |
| Open Requests | Estados funcionales de tramitación definidos explícitamente; documenta el tratamiento de Draft, Approved y Rejected. No uses únicamente `closedon is null`. |
| My Active Work Items | Asignación técnica activa al usuario/equipo actual y estado no terminal. Excluye Accepted y Cancelled; no uses únicamente `completedon is null`. |
| Work Items Awaiting Review | `Submitted`, con informe disponible para revisión. |
| Returned Work Items | `Returned`, para localizar correcciones pendientes. |
| Current Resolutions | `iscurrent = true`, con decisión, fecha y versión. |
| Active Request Types / Active Assignment Rules | `isactive = true`; documenta si muestra todos los activos o solo los vigentes y aplica fechas en este último caso. |

Añade vistas auxiliares para subgrids cuando las anteriores no cubran sus columnas/filtros. Las vistas generales son de consulta, no sustituyen las bandejas por actor.

Las columnas deben permitir decidir la siguiente acción: referencia/título, estado, prioridad, responsable, tipo y fechas relevantes. Usa ordenación útil y determinista; conserva la clave primaria requerida por el grid. Evita textos extensos, notas internas y errores técnicos en las listas operativas.

## 6. Pruebas y ejecución

Prueba comportamientos, no solo conteos:

1. Carga/validación del YAML con imports, referencias inválidas y compatibilidad con ejemplos existentes.
2. FormXML válido: controles Autonumber/Email, atributos estándar, solo lectura, relaciones y referencias de vistas de subgrids.
3. FetchXML/LayoutXML: valores Choice resueltos, filtros por actor/equipo, estados terminales, joins, ausencia de duplicados y columnas enlazadas.
4. Reejecución idempotente y detección de cambios reales de formulario/vista; protección de componentes ajenos o administrados.
5. Cobertura funcional RF-10, RF-11, RF-16, RF-17, RF-22, RF-23, RF-26 y RF-33; consulta del historial de CA-30. Distingue presentación y reglas dependientes de otros incrementos.

Ejecuta los tests del motor con la ruta real de su proyecto y:

```powershell
dotnet run -- validate schemas/caseflow-ui.yaml
dotnet run -- plan schemas/caseflow-ui.yaml --env allsetic
```

Revisa el plan completo: el import incorpora el modelo base y podría proponer cambios fuera de UI. Resuelve desviaciones antes de aplicar. Con el alcance remoto autorizado:

```powershell
dotnet run -- apply schemas/caseflow-ui.yaml --env allsetic
dotnet run -- plan schemas/caseflow-ui.yaml --env allsetic
```

Si hay actualizaciones previstas, utiliza `--approve-updates` únicamente para el plan revisado y autorizado. Una acción `PUBLISH` informativa no demuestra falta de idempotencia; sí la demuestran cambios de contenido repetidos sin causa.

Consulta `systemform`, `savedquery` y `solutioncomponent` para comprobar IDs, XML y pertenencia a solución (tipos de componente 60 y 26, respectivamente). No asumas que `verify` cubre UI sin revisar su implementación. Prueba apertura/navegación en un host Model-driven disponible; si no existe, registra la prueba visual como pendiente sin crear una aplicación fuera de alcance.

## 7. Entrega y aceptación

Genera `CaseFlow_UI_Forms_Views_Implementation_Report.md` con inventario de formularios/vistas y sus IDs reales cuando estén desplegados, pestañas, subgrids, filtros, controles de edición, pertenencia a solución, cambios del motor y matriz requisito → componente → prueba.

Incluye resultados reales de tests, `validate`, `plan` y, si se ejecutaron, `apply` y pruebas visuales/con identidades distintas. Separa **diseñado**, **implementado localmente**, **desplegado** y **probado**. Una consulta correcta de metadatos no demuestra seguridad efectiva ni usabilidad.

El incremento estará completo cuando las 12 tablas tengan su UI base, las bandejas de §14.2 estén representadas, las relaciones permitan reconstruir el expediente, no exista edición libre del estado, el aprovisionamiento sea idempotente y las dependencias de seguridad/transiciones queden explícitas. No declares completada la aplicación de extremo a extremo con este incremento.
