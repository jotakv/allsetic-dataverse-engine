# CaseFlow — UI Forms & Operational Views Implementation Report

**Fecha de ejecución:** 2026-12-14  
**Herramienta ejecutada:** `allsetic-dataverse-engine` (.NET 10, `ComponentXml` + `UserInterface` + YAML modular `imports:`)  
**Definición declarativa:** [`schemas/caseflow-ui.yaml`](schemas/caseflow-ui.yaml) (importa [`schemas/caseflow.yaml`](schemas/caseflow.yaml))

---

## 1. Estado honesto por dimensión (Diseñado vs. Implementado vs. Desplegado vs. Probado)

| Dimensión | Estado | Alcance real verificado |
| --- | --- | --- |
| **Diseñado** | Completado | 12 formularios `Main`, 10 subgrids relacionales, 12 vistas generales, 14 bandejas operativas (§14.2 y Prompt 2 §5) y 10 vistas auxiliares de subgrid. |
| **Implementado localmente** | Completado | Ampliaciones retrocompatibles del motor (`ComponentXml`, `UserInterface`, `SchemaValidator`, `SchemaDefinition`, `SolutionService`, `Program`), `schemas/caseflow-ui.yaml` y suite `CaseFlowUiTests.cs`. |
| **Desplegado en Dataverse** | Completado (`DEV`) | 12/12 `systemform` (`Main`) y 36/36 `savedquery` (`Public`) creados y publicados en `https://org63c8a319.crm4.dynamics.com` dentro de la solución no administrada `CaseFlow` (`0bc6ef74-5af6-f111-a2ce-6045bd8c2903`). |
| **Probado automatizadamente** | Completado (unitario + FetchXML + idempotencia) | 47/47 pruebas unitarias pasadas, `validate` offline OK, 36/36 FetchXML ejecutados en Dataverse con `FetchOK(rows=0)`, idempotencia 48/48 `[NO CHANGE]` en el segundo `plan`. |
| **Probado visualmente en Model-driven App** | **Pendiente** | Verificado en vivo que existen **`0` Model-driven Apps (`componenttype=80`)** en la solución `CaseFlow`. No se ha creado ninguna App fuera de alcance. |
| **Probado con múltiples identidades y datos reales** | **Pendiente** | Las pruebas con dos identidades (§11.5 / CA-07 / CA-12 / CA-23 / CA-24) y datos ficticios requieren un host Model-driven App + asignación de los roles del Prompt 1 + validaciones server-side del Prompt 3. |

> **Alcance explícito:** Este incremento **no** completa la aplicación de extremo a extremo. Faltan la Model-driven App y Sitemap, las operaciones/plugins server-side del Prompt 3, la columna `al_workitemtype` (Prompt 4), Power Pages, flujos y pruebas visuales con identidades diferenciadas. Una verificación correcta de metadatos y FetchXML **no demuestra por sí sola seguridad efectiva ni usabilidad final**.

---

## 2. Entorno, solución y pertenencia verificados

| Propiedad | Valor verificado en Dataverse |
| --- | --- |
| **Environment URL** | `https://org63c8a319.crm4.dynamics.com` (`--env allsetic`) |
| **Solution Display Name / Unique Name** | `CaseFlow` |
| **Solution ID** | `0bc6ef74-5af6-f111-a2ce-6045bd8c2903` (correspondencia confirmada antes de escribir) |
| **Solution Type / Publisher / Prefix** | Unmanaged / `Allsetic` / `al` (Option Value Prefix: `12091`) |
| **Pertenencia a `CaseFlow` (`systemform` tipo 60 y `savedquery` tipo 26)** | **Incluido vía entidad padre (`IncludeAllSubcomponents = True`, `rootcomponentbehavior = 0`)** en las 12 tablas de `CaseFlow`. En Dataverse, cuando una tabla personalizada forma parte de una solución con `Include All Objects`, todos sus formularios y vistas quedan incluidos automáticamente en el paquete de la solución sin generar filas duplicadas en `solutioncomponent` (comprobado en vivo: `direct=False, viaTableAll=True` en las 12 tablas, 12 formularios y 36 vistas). |
| **Model-driven Apps en `CaseFlow` (`componenttype = 80`)** | `0` |

---

## 3. Cambios incorporados en el motor (`allsetic-dataverse-engine`)

Se amplió el motor únicamente en lo imprescindible, preservando el 100 % de compatibilidad con `schemas/schema.yaml`, `schemas/caseflow.yaml`, `schemas/caseflow-security.yaml` y todos los ejemplos de `schemas/examples/`:

1. **Controles y atributos estándar (`Services/ComponentXml.cs`, `Services/SchemaValidator.cs`):**
   - Controles añadidos: `autonumber` (`{4273EDBD-AC1D-40D3-9FB2-095C621B552D}`), `email` (`{ADA2203E-B4CD-49be-9DDF-234642B43B52}`) y `owner` (`{270BD3DB-D9AF-4782-9025-509E298DEC0A}`).
   - Atributos estándar sin prefijo `al_`: `ownerid` (validado offline para rechazarse en tablas `OrganizationOwned`), `createdon`, `modifiedon`, `statecode`, `statuscode`.
   - Corrección de atributo FormXML `columns` de secciones al formato XSD oficial de Dataverse (`"1"`, `"11"`, `"111"`, `"1111"`).
   - Etiquetas legibles automáticas resueltas desde los `displayName` del esquema (más override en `labels:`), evitando mostrar nombres lógicos crudos.
2. **Solo lectura y subgrids (`Models/SchemaDefinition.cs`, `Services/ComponentXml.cs`, `Services/UserInterface.cs`):**
   - `readOnly: [...]` en `SectionDefinition` → emite `disabled="true"` en el control FormXML.
   - `subgrids: [...]` (`SubgridDefinition`: `name`, `displayName`, `targetTable`, `relationship`, `view`, `rows`) → valida offline que la relación 1:N (`parent -> targetTable`) y la vista declarada existan, crea las **vistas antes que los formularios** y vincula `<ViewId>` al GUID real creado/existente en Dataverse con `<RelationshipName>` y `<TargetEntityType>`.
3. **Filtros FetchXML avanzados y resolución real de Choices (`Services/ComponentXml.cs`, `Services/UserInterface.cs`):**
   - Soporte para `distinct: true`, `filterType: and|or`, `filterGroups`, `linkType: outer|inner`, `entityName` en condiciones raíz (patrón oficial Dataverse de anti-join con `outer join` sin duplicados), operadores unarios de actor/fecha (`eq-userid`, `eq-userteams`, `eq-useroruserteams`, `null`, `not-null`, `today`, etc.) y conjuntos (`in`, `not-in`).
   - **Resolución simbólica de Choices (`choiceOption` / `choiceOptions`):** offline valida contra el catálogo declarado en YAML sin inventar valores; en `plan`/`apply` consulta los metadatos reales de Dataverse (`RetrieveAllOptionSetsRequest`) y resuelve cada etiqueta al entero real asignado por Dataverse (`12091xxxx`).
4. **Comparación semántica de formularios, idempotencia de vistas y protección de componentes ajenos (`Services/ComponentXml.cs`, `Services/UserInterface.cs`):**
   - `ComponentXml.NormalizeFormSemantics` compara pestañas, secciones, etiquetas, campos, `classid`, `disabled`, `isrequired`, `visible` y parámetros de subgrid ignorando GUIDs volátiles de layout y celdas de relleno automáticas de Dataverse.
   - `Equivalent` de vistas ignora atributos volátiles inyectados por Dataverse al guardar (`savedqueryid`, `version`, `output-format`).
   - Componentes `ismanaged == true` o `isdefault == true` generan `CONFLICT` y bloquean `apply`; cambios sobre formularios/vistas propios de CaseFlow generan `UPDATE` in-place regido por `--approve-updates` (nunca borrado y recreación).
5. **Verificación real ampliada (`Services/SolutionService.cs`, `Program.cs`):**
   - `verify` inspecciona `systemform` (`type=60`), `savedquery` (`type=26`), `rootcomponentbehavior` de entidades (`type=1`), `appmodule` (`type=80`) y ejecuta un smoke test de cada FetchXML con `top="1"`.

---

## 4. Inventario de formularios `Main` desplegados (12/12)

| # | Tabla | Nombre del formulario | Form ID (`systemformid`) | Pestañas | Campos | Solo lectura | Subgrids | En `CaseFlow` | `plan` post-apply |
| --- | --- | --- | --- | ---: | ---: | ---: | ---: | :---: | --- |
| 1 | `al_request` | `CaseFlow Request Main` | `045a4daa-e7f7-f111-a2ce-6045bd8c2903` | 6 | 17 | 9 | 6 | Sí (vía tabla) | `[NO CHANGE]` |
| 2 | `al_requesttype` | `CaseFlow Request Type Main` | `445a4daa-e7f7-f111-a2ce-6045bd8c2903` | 1 | 15 | 0 | 0 | Sí (vía tabla) | `[NO CHANGE]` |
| 3 | `al_assignment` | `CaseFlow Assignment Main` | `685a4daa-e7f7-f111-a2ce-6045bd8c2903` | 1 | 13 | 13 | 0 | Sí (vía tabla) | `[NO CHANGE]` |
| 4 | `al_workitem` | `CaseFlow Work Item Main` | `865a4daa-e7f7-f111-a2ce-6045bd8c2903` | 2 | 14 | 8 | 2 | Sí (vía tabla) | `[NO CHANGE]` |
| 5 | `al_workreport` | `CaseFlow Work Report Main` | `ae5a4daa-e7f7-f111-a2ce-6045bd8c2903` | 2 | 12 | 12 | 1 | Sí (vía tabla) | `[NO CHANGE]` |
| 6 | `al_review` | `CaseFlow Review Main` | `2afd9db0-e7f7-f111-a2ce-6045bd8c2903` | 1 | 7 | 7 | 0 | Sí (vía tabla) | `[NO CHANGE]` |
| 7 | `al_resolution` | `CaseFlow Resolution Main` | `86fe9db0-e7f7-f111-a2ce-6045bd8c2903` | 1 | 13 | 13 | 0 | Sí (vía tabla) | `[NO CHANGE]` |
| 8 | `al_statushistory` | `CaseFlow Status History Main` | `a2ff9db0-e7f7-f111-a2ce-6045bd8c2903` | 1 | 13 | 13 | 0 | Sí (vía tabla) | `[NO CHANGE]` |
| 9 | `al_informationrequest` | `CaseFlow Information Request Main` | `c1ff9db0-e7f7-f111-a2ce-6045bd8c2903` | 2 | 10 | 5 | 1 | Sí (vía tabla) | `[NO CHANGE]` |
| 10 | `al_informationresponse` | `CaseFlow Information Response Main` | `deff9db0-e7f7-f111-a2ce-6045bd8c2903` | 1 | 6 | 6 | 0 | Sí (vía tabla) | `[NO CHANGE]` |
| 11 | `al_communicationlog` | `CaseFlow Communication Log Main` | `eeff9db0-e7f7-f111-a2ce-6045bd8c2903` | 2 | 16 | 16 | 0 | Sí (vía tabla) | `[NO CHANGE]` |
| 12 | `al_assignmentrule` | `CaseFlow Assignment Rule Main` | `15009eb0-e7f7-f111-a2ce-6045bd8c2903` | 1 | 11 | 0 | 0 | Sí (vía tabla) | `[NO CHANGE]` |

### Detalle de subgrids configurados (10 subgrids relacionales)

| Formulario padre | Pestaña | Subgrid ID | Relación 1:N (`RelationshipName`) | Tabla destino | Vista referenciada (`ViewId`) |
| --- | --- | --- | --- | --- | --- |
| `CaseFlow Request Main` | Assignments | `sg_request_assignments` | `al_request_assignment` | `al_assignment` | `72594daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Request Main` | Technical Work | `sg_request_workitems` | `al_request_workitem` | `al_workitem` | `ec594daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Request Main` | Additional Information | `sg_request_inforequests` | `al_request_informationrequest` | `al_informationrequest` | `f5594daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Request Main` | Resolution | `sg_request_resolutions` | `al_request_resolution` | `al_resolution` | `fb594daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Request Main` | History & Communications | `sg_request_statushistory` | `al_request_statushistory` | `al_statushistory` | `fe594daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Request Main` | History & Communications | `sg_request_communications` | `al_request_communicationlog` | `al_communicationlog` | `015a4daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Work Item Main` | Assignments & Reports | `sg_workitem_assignments` | `al_workitem_assignment` | `al_assignment` | `e9594daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Work Item Main` | Assignments & Reports | `sg_workitem_reports` | `al_workitem_workreport` | `al_workreport` | `ef594daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Work Report Main` | Reviews | `sg_workreport_reviews` | `al_workreport_review` | `al_review` | `f2594daa-e7f7-f111-a2ce-6045bd8c2903` |
| `CaseFlow Information Request Main` | Responses | `sg_inforequest_responses` | `al_informationrequest_informationresponse` | `al_informationresponse` | `f8594daa-e7f7-f111-a2ce-6045bd8c2903` |

### Decisiones de diseño y controles de edición (§4.3)
- **Comportamiento de subgrids en registros aún no guardados:** en Dataverse Model-driven, los subgrids vinculados por `RelationshipName` muestran el mensaje estándar de la plataforma indicando que el registro debe guardarse antes de consultar o asociar filas relacionadas; no exponen registros globales ajenos.
- **Sin edición libre de estados ni datos automáticos:** `al_requeststatus`, `al_requestnumber`, `ownerid`, `al_sourcechannel`, fechas automáticas (`receivedon`, `submittedon`, `laststatuschangedon`, `resolvedon`, `closedon`) y `al_workitemstatus` están bloqueados (`disabled="true"`).
- **Presentación conservadora de solo lectura:** `al_assignment`, `al_workreport`, `al_review`, `al_resolution`, `al_statushistory`, `al_informationresponse` y `al_communicationlog` se presentan íntegros en solo lectura. Para borradores de `al_workreport` (`Draft`), la edición condicional requiere reglas dinámicas (JS/Business Rules/Canvas + validación de inmutabilidad en servidor del Prompt 3), por lo que no se simula con una propiedad estática.
- **Separación de datos públicos/internos y técnicos:** `CaseFlow Resolution Main` separa `Public Applicant Communication` (`al_publicmessage`) de `Internal Notes (Restricted)` (`al_internalnotes`); `CaseFlow Communication Log Main` separa `Summary` de `Restricted Technical Details` (`al_recipientemail`, `al_idempotencykey`, `al_errordetail`).
- **Omisión justificada de `QuickCreate`:** ninguna de las 12 tablas tiene `IsQuickCreateEnabled = true` en Dataverse (`schemas/caseflow.yaml`), y activar QuickCreate en entidades históricas, decisiones, asignaciones o solicitudes sin las operaciones controladas del Prompt 3 abriría vías para eludir invariantes de negocio.
- **Ausencia de `al_workitemtype`:** todavía no incorporada en `schemas/caseflow.yaml` (pendiente del Prompt 4); su ausencia no bloquea el formulario de `Work Item`.

---

## 5. Inventario de vistas y bandejas operativas desplegadas (36/36)

Todas las vistas obtuvieron **`FetchOK(rows=0)`** en ejecución real contra Dataverse y **`[NO CHANGE]`** en el `plan` de idempotencia. Ninguna vista expone `al_internalnotes`, `al_errordetail` ni `al_recipientemail`.

### 5.1 Vistas generales de consulta (12)
| Tabla | Nombre | View ID (`savedqueryid`) | Ordenación | FetchXML |
| --- | --- | --- | --- | --- |
| `al_requesttype` | `CaseFlow - All Request Types` | `7e0f12a4-e7f7-f111-a2ce-6045bd8c2903` | `sortorder ASC, name ASC` | `FetchOK` |
| `al_request` | `CaseFlow - All Requests` | `241112a4-e7f7-f111-a2ce-6045bd8c2903` | `laststatuschangedon DESC, requestnumber DESC` | `FetchOK` |
| `al_assignment` | `CaseFlow - All Assignments` | `c41112a4-e7f7-f111-a2ce-6045bd8c2903` | `assignedon DESC, sequence DESC` | `FetchOK` |
| `al_workitem` | `CaseFlow - All Work Items` | `c91112a4-e7f7-f111-a2ce-6045bd8c2903` | `dueon ASC, sequence ASC` | `FetchOK` |
| `al_workreport` | `CaseFlow - All Work Reports` | `cc1112a4-e7f7-f111-a2ce-6045bd8c2903` | `submittedon DESC, versionnumber DESC` | `FetchOK` |
| `al_review` | `CaseFlow - All Reviews` | `cf1112a4-e7f7-f111-a2ce-6045bd8c2903` | `reviewedon DESC` | `FetchOK` |
| `al_resolution` | `CaseFlow - All Resolutions` | `d21112a4-e7f7-f111-a2ce-6045bd8c2903` | `decidedon DESC, versionnumber DESC` | `FetchOK` |
| `al_statushistory` | `CaseFlow - All Status Histories` | `d51112a4-e7f7-f111-a2ce-6045bd8c2903` | `changedon DESC, sequence DESC` | `FetchOK` |
| `al_informationrequest` | `CaseFlow - All Information Requests` | `d81112a4-e7f7-f111-a2ce-6045bd8c2903` | `requestedon DESC` | `FetchOK` |
| `al_informationresponse` | `CaseFlow - All Information Responses` | `db1112a4-e7f7-f111-a2ce-6045bd8c2903` | `submittedon DESC` | `FetchOK` |
| `al_communicationlog` | `CaseFlow - All Communication Logs` | `de1112a4-e7f7-f111-a2ce-6045bd8c2903` | `lastattempton DESC` | `FetchOK` |
| `al_assignmentrule` | `CaseFlow - All Assignment Rules` | `e11112a4-e7f7-f111-a2ce-6045bd8c2903` | `sortorder ASC, name ASC` | `FetchOK` |

### 5.2 Bandejas operativas funcionales (§14.2 y Prompt 2 §5) (14)
| Tabla | Bandeja | View ID (`savedqueryid`) | Criterio FetchXML real (valores Choice resueltos desde Dataverse) | FetchXML |
| --- | --- | --- | --- | --- |
| `al_request` | `CaseFlow - Requests Pending Assignment` | `e41112a4-e7f7-f111-a2ce-6045bd8c2903` | `distinct="true"`, `requeststatus = Submitted (120910001)` + `outer join` a `al_assignment` (`Officer` & `Active`) + condición raíz `entityname="active_officer_asgn" attribute="al_assignmentid" operator="null"`. Sin duplicados. | `FetchOK` |
| `al_request` | `CaseFlow - My Requests` | `e71112a4-e7f7-f111-a2ce-6045bd8c2903` | `ownerid eq-userid` AND `requeststatus not-in [Closed (120910012)]`. Coherente con §11.4 (`ownerid` sincronizado con asignación activa). | `FetchOK` |
| `al_request` | `CaseFlow - My Team Requests` | `ea1112a4-e7f7-f111-a2ce-6045bd8c2903` | `ownerid eq-userteams` AND `requeststatus not-in [Closed (120910012)]`. Distingue estrictamente propiedad de equipo de propiedad directa del usuario. | `FetchOK` |
| `al_request` | `CaseFlow - Requests In Review` | `ed1112a4-e7f7-f111-a2ce-6045bd8c2903` | `requeststatus = In Review (120910003)`. | `FetchOK` |
| `al_request` | `CaseFlow - Requests Awaiting Information` | `f01112a4-e7f7-f111-a2ce-6045bd8c2903` | `requeststatus = More Information Required (120910004)`. | `FetchOK` |
| `al_request` | `CaseFlow - Requests Pending Final Decision` | `f31112a4-e7f7-f111-a2ce-6045bd8c2903` | `requeststatus = Pending Final Decision (120910009)`. | `FetchOK` |
| `al_request` | `CaseFlow - Closed Requests` | `f61112a4-e7f7-f111-a2ce-6045bd8c2903` | `requeststatus = Closed (120910012)` (independiente de `statecode`). | `FetchOK` |
| `al_request` | `CaseFlow - Open Requests` | `f91112a4-e7f7-f111-a2ce-6045bd8c2903` | `requeststatus in` los **11 estados operativos** (`Submitted`..`Rejected`). **Excluye `Draft`** (no enviado aún) y **`Closed`** (finalizado); **conserva `Approved` y `Rejected`** hasta su cierre formal (§6.3). | `FetchOK` |
| `al_workitem` | `CaseFlow - My Active Work Items` | `fc1112a4-e7f7-f111-a2ce-6045bd8c2903` | `ownerid eq-useroruserteams` AND `workitemstatus in [Pending, Assigned, In Progress, Submitted, Returned]` (excluye terminales `Accepted` y `Cancelled`). | `FetchOK` |
| `al_workitem` | `CaseFlow - Work Items Awaiting Review` | `ff1112a4-e7f7-f111-a2ce-6045bd8c2903` | `distinct="true"`, `workitemstatus = Submitted (120910003)` + `inner join` a `al_workreport` (`reportstatus = Submitted (120910001)`). Sin duplicados. | `FetchOK` |
| `al_workitem` | `CaseFlow - Returned Work Items` | `021212a4-e7f7-f111-a2ce-6045bd8c2903` | `workitemstatus = Returned (120910004)`. | `FetchOK` |
| `al_resolution` | `CaseFlow - Current Resolutions` | `051212a4-e7f7-f111-a2ce-6045bd8c2903` | `iscurrent = 1` (sin `internalnotes`). | `FetchOK` |
| `al_requesttype` | `CaseFlow - Active Request Types` | `e9574daa-e7f7-f111-a2ce-6045bd8c2903` | `isactive = 1`. Muestra todos los tipos activos con columnas `validfrom`/`validto` visibles para planificación de configuración. | `FetchOK` |
| `al_assignmentrule` | `CaseFlow - Active Assignment Rules` | `5c584daa-e7f7-f111-a2ce-6045bd8c2903` | `isactive = 1`. Muestra todas las reglas activas con `validfrom`/`validto` visibles para administración. | `FetchOK` |

### 5.3 Vistas auxiliares para subgrids (10)
| Tabla | Nombre | View ID (`savedqueryid`) | FetchXML |
| --- | --- | --- | --- |
| `al_assignment` | `CaseFlow - Subgrid Request Assignments` | `72594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_assignment` | `CaseFlow - Subgrid Work Item Assignments` | `e9594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_workitem` | `CaseFlow - Subgrid Request Work Items` | `ec594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_workreport` | `CaseFlow - Subgrid Work Item Reports` | `ef594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_review` | `CaseFlow - Subgrid Report Reviews` | `f2594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_informationrequest` | `CaseFlow - Subgrid Request Info Requests` | `f5594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_informationresponse` | `CaseFlow - Subgrid Info Responses` | `f8594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_resolution` | `CaseFlow - Subgrid Request Resolutions` | `fb594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_statushistory` | `CaseFlow - Subgrid Request Status History` | `fe594daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |
| `al_communicationlog` | `CaseFlow - Subgrid Request Communications` | `015a4daa-e7f7-f111-a2ce-6045bd8c2903` | `FetchOK` |

---

## 6. Matriz de trazabilidad: Requisito → Componente UI → Prueba y dependencias

| Requisito | Componentes UI implementados | Prueba verificada | Dependencias externas a este incremento |
| --- | --- | --- | --- |
| **RF-10** (Consultar bandeja) | `RequestsPendingAssignment`, `MyRequests`, `MyTeamRequests`, `RequestsInReview`, `RequestsAwaitingInformation`, `RequestsPendingFinalDecision`, `OpenRequests`, `ClosedRequests` | `CaseFlowUiTests.FetchXml_*` + `verify` `FetchOK` | Seguridad efectiva por rol/equipo (Prompt 1) y pruebas multi-identidad. |
| **RF-11** (Revisar solicitud) | `CaseFlow Request Main` (6 pestañas, resumen con referencia/estado/propietario, `requeststatus` solo lectura, subgrids) | `CaseFlowUiTests.FormXml_*` + `verify` | Acciones/comandos de transición controlados (Prompt 3 + Model-driven App). |
| **RF-16** (Consultar tareas) | `MyActiveWorkItems`, `ReturnedWorkItems`, `AllWorkItems` | `CaseFlowUiTests.FetchXml_*` + `verify` `FetchOK` | Roles `Technician` (Prompt 1) + Canvas App técnica futura. |
| **RF-17** (Consultar contexto) | `CaseFlow Work Item Main` (lookup `requestid` + fechas + subgrids de asignaciones e informes) | `CaseFlowUiTests.FormXml_*` + `verify` | Seguridad de lectura restringida sobre `al_request` (Prompt 1). |
| **RF-22** (Revisar trabajo) | `WorkItemsAwaitingReview`, `CaseFlow Work Report Main` (subgrid `Reviews`), `CaseFlow Review Main` (`returnreason` visible, solo lectura) | `CaseFlowUiTests.FetchXml_*` & `FormXml_*` + `verify` | Operación controlada de aceptación/devolución e inmutabilidad server-side (Prompt 3). |
| **RF-23** (Registrar resolución) | `CaseFlow Resolution Main` (separación `publicmessage` / `internalnotes`, solo lectura), `CurrentResolutions`, subgrid `Resolutions` en Request | `CaseFlowUiTests.FormXml_*` & `FetchXml_*` + `verify` | Autoridad `Approver` (Prompt 1) + operación server-side de resolución vigente única (Prompt 3). |
| **RF-26** (Registrar comunicación) | `CaseFlow Communication Log Main` (Summary vs Restricted Technical Details, Email control), `AllCommunicationLogs`, `SubgridRequestCommunications` (sin email ni `errordetail`) | `CaseFlowUiTests.FormXml_*` & `FetchXml_*` + `verify` | Power Automate + `al_idempotencykey` + permisos restringidos. |
| **RF-33** (Configurar tipos) | `CaseFlow Request Type Main`, `ActiveRequestTypes`, `AllRequestTypes`, `CaseFlow Assignment Rule Main`, `ActiveAssignmentRules` | `CaseFlowUiTests.FormXml_*` & `FetchXml_*` + `verify` | Rol `CaseFlow - Administrator` (Prompt 1) y validación XOR de reglas (Prompt 3). |
| **CA-30** (Consultar historial) | Subgrids enlazados en `Request` (`Assignments`, `Work Items`, `Information Requests`, `Resolutions`, `Status History`, `Communications`) → `Work Item` (`Assignments`, `Reports`) → `Work Report` (`Reviews`) y `Information Request` (`Responses`) | `CaseFlowUiTests.FormXml_*` (verificación de 10 subgrids con `RelationshipName` y `ViewId`) + `verify` | Escritura atómica en `al_statushistory` (Prompt 3) y prueba visual E2E en Model-driven App. |

---

## 7. Evidencias reales de ejecución

1. **Pruebas unitarias (`dotnet test tests/AllseticDataverseEngine.Tests/AllseticDataverseEngine.Tests.csproj`):**
   - `Passed! - Failed: 0, Passed: 47, Skipped: 0, Total: 47` (incluye `EngineTests`, `AuthenticationTests`, `CaseFlowEngineTests`, `CaseFlowSecurityTests` y los 7 nuevos tests comportamentales de `CaseFlowUiTests`).
2. **Validación offline (`dotnet run -- validate schemas/caseflow-ui.yaml`):**
   - `Valid schema (offline)` (exit code `0`).
3. **Plan previo (`dotnet run -- plan schemas/caseflow-ui.yaml --env allsetic`):**
   - Exit code `0`: 0 cambios en tablas/choices/columnas/relaciones/claves, 36 `[CREATE] view`, 12 `[CREATE] form`, 1 `[PUBLISH] CaseFlow`.
4. **Aprovisionamiento (`dotnet run -- apply schemas/caseflow-ui.yaml --env allsetic`):**
   - Exit code `0`: 36 vistas + 12 formularios creados y publicados en `CaseFlow`.
5. **Idempotencia (`dotnet run -- plan schemas/caseflow-ui.yaml --env allsetic` tras normalización de `savedqueryid`):**
   - Exit code `0`: **36/36 `[NO CHANGE] view`** y **12/12 `[NO CHANGE] form`** (0 conflictos, 0 actualizaciones espurias).
6. **Verificación en Dataverse (`dotnet run -- verify schemas/caseflow-ui.yaml --env allsetic`):**
   - Exit code `0`: 12/12 formularios confirmados (`InSolution=True viaTableAll=True`), 36/36 vistas confirmadas (`InSolution=True viaTableAll=True` y `FetchOK(rows=0)`), `MODEL-DRIVEN APPS IN SOLUTION: 0`.

---

## 8. Pendientes e incidencias detectadas

- **Incidencia resuelta durante verificación:** Dataverse añade el atributo `savedqueryid="..."` sobre `<fetch>` al guardar vistas, causando falsos `[UPDATE]` en el segundo `plan`; se corrigió en `UserInterface.cs` (con prueba de regresión en `CaseFlowUiTests.cs`) confirmando 48/48 `[NO CHANGE]`.
- **Pendiente de siguientes incrementos:**
  1. Crear la **Model-driven App + Sitemap** en `CaseFlow` para realizar pruebas visuales de apertura, navegación entre subgrids y usabilidad (§14.2 / §17.5).
  2. Ejecutar **Prompt 3** (`prompts/03_caseflow_server_side_validation.md`): Plugins y Custom API `al_TransitionRequestStatus` para las invariantes y transiciones de estado.
  3. Ejecutar **Prompt 4** (`prompts/04_caseflow_workitemtype_incremental.md`) cuando negocio apruebe las categorías de `al_workitemtype` y añadir la columna al formulario/vistas de `Work Item`.
  4. Ejecutar pruebas con identidades diferenciadas (`Officer`, `Technician`, `Reviewer`, `Approver`, `Administrator`) y datos sintéticos una vez disponible la Model-driven App.
