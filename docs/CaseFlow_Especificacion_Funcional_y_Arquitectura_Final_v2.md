# CaseFlow — Especificación funcional y arquitectura de solución

## Plataforma modular de solicitudes, asignaciones, trabajo técnico y resolución

| Atributo | Valor |
|---|---|
| Versión | 2.0 — Documento consolidado |
| Fecha | 12 de diciembre de 2026 |
| Estado | Borrador consolidado para validación funcional y técnica |
| Plataforma objetivo | Microsoft Power Platform |
| Persistencia principal | Microsoft Dataverse |
| Canales | Power Pages, Model-driven App y Canvas App |
| Automatización | Power Automate; plugins y Custom APIs solo cuando estén justificados |
| Caso de uso inicial | Solicitud y aprobación de licencias |
| Alcance documental | Requisitos funcionales, reglas de negocio, arquitectura, modelo de datos, seguridad, automatización, ALM, MCP y pruebas |

> **Naturaleza del documento:** esta especificación describe el comportamiento objetivo y la arquitectura recomendada. No afirma que los componentes estén construidos, desplegados o probados. Cada capacidad se identificará como núcleo, extensión o decisión pendiente. Los nombres lógicos `cf_*` son propuestas y deberán validarse contra el publisher y los metadatos del entorno real.

---

## Índice

1. [Propósito y visión](#1-propósito-y-visión)
2. [Alcance funcional](#2-alcance-funcional)
3. [Principios y decisiones arquitectónicas](#3-principios-y-decisiones-arquitectónicas)
4. [Actores, responsabilidades y permisos](#4-actores-responsabilidades-y-permisos)
5. [Proceso funcional de extremo a extremo](#5-proceso-funcional-de-extremo-a-extremo)
6. [Estados y ciclo de vida](#6-estados-y-ciclo-de-vida)
7. [Requisitos funcionales](#7-requisitos-funcionales)
8. [Reglas de negocio](#8-reglas-de-negocio)
9. [Arquitectura de solución](#9-arquitectura-de-solución)
10. [Modelo de datos completo](#10-modelo-de-datos-completo)
11. [Seguridad e identidad](#11-seguridad-e-identidad)
12. [Automatizaciones, eventos y fiabilidad](#12-automatizaciones-eventos-y-fiabilidad)
13. [Trabajo móvil y modo offline](#13-trabajo-móvil-y-modo-offline)
14. [Experiencia de usuario por canal](#14-experiencia-de-usuario-por-canal)
15. [Requisitos no funcionales](#15-requisitos-no-funcionales)
16. [Modularidad y reutilización](#16-modularidad-y-reutilización)
17. [ALM, entornos y despliegues](#17-alm-entornos-y-despliegues)
18. [Desarrollo asistido con IA y MCP](#18-desarrollo-asistido-con-ia-y-mcp)
19. [Pruebas y criterios de aceptación](#19-pruebas-y-criterios-de-aceptación)
20. [Plan de implementación y backlog](#20-plan-de-implementación-y-backlog)
21. [Decisiones pendientes, riesgos y ADR](#21-decisiones-pendientes-riesgos-y-adr)
22. [Definición de terminado](#22-definición-de-terminado)
23. [Anexos](#23-anexos)

---

## 1. Propósito y visión

### 1.1 Resumen ejecutivo

CaseFlow es una solución modular para registrar, clasificar, asignar, tramitar, resolver y comunicar solicitudes dentro de una organización. Su primer escenario funcional será la solicitud y aprobación de una licencia, pero el núcleo se diseñará para poder adaptarse a otros procesos que compartan el patrón de entrada, revisión, ejecución, decisión y comunicación.

Una persona solicitante accede a un portal, registra una petición y consulta su evolución. Un funcionario recibe la solicitud, verifica la información y coordina su tramitación. Cuando se requiere una intervención técnica, se genera un elemento de trabajo y se asigna a un técnico. El técnico registra sus comprobaciones y resultados; el funcionario revisa el trabajo y, cuando procede, registra la decisión administrativa final. El resultado queda disponible para la persona solicitante y se comunica por el canal configurado.

La solución tendrá **un único modelo de información en Dataverse** y distintas interfaces según el tipo de actividad. Las interfaces no mantendrán copias maestras independientes de una misma solicitud.

### 1.2 Objetivos de negocio

- Centralizar la información, el estado, los responsables y la resolución de cada solicitud.
- Dar al solicitante visibilidad controlada sobre sus propias peticiones.
- Facilitar la gestión administrativa mediante bandejas de trabajo y asignaciones trazables.
- Separar la ejecución técnica de la decisión administrativa final.
- Permitir que el trabajo técnico se realice desde dispositivos móviles y, si el escenario lo exige, sin conectividad.
- Automatizar asignaciones y comunicaciones sin trasladar a los flujos las reglas transaccionales que deban protegerse en servidor.
- Mantener un historial reconstruible de los cambios relevantes.
- Reutilizar el núcleo en otros tipos de solicitud sin convertirlo en un motor BPM genérico.

### 1.3 Principio funcional

**Un expediente común, varios tipos de proceso y distintas experiencias de usuario según la responsabilidad.**

La solicitud es el agregado principal del dominio. Las asignaciones, tareas técnicas, informes, revisiones, solicitudes de información, resoluciones y comunicaciones se relacionan con ella, pero conservan su propio ciclo de vida cuando necesitan historial o trazabilidad independiente.

### 1.4 Principio arquitectónico

La arquitectura se diseña desde el dominio y sus reglas, no desde una pantalla concreta. Power Pages, Model-driven App y Canvas App son canales de acceso al mismo conjunto de datos y operaciones. Si en el futuro se sustituye una interfaz, no debería ser necesario rediseñar las entidades principales.

### 1.5 Convenciones de interpretación

- **Obligatorio:** requisito necesario para cumplir el proceso definido.
- **Recomendado:** decisión técnica preferida; puede cambiar si aparece una restricción demostrable.
- **Opcional / extensión:** capacidad que solo se implementará si el escenario la necesita.
- **Pendiente de validar:** decisión que requiere confirmación funcional, de seguridad o de plataforma.
- Los nombres de tablas, columnas, choices y relaciones son propuestas de diseño, no metadatos ya creados.

---

## 2. Alcance funcional

### 2.1 Alcance objetivo de CaseFlow

La solución completa contempla:

1. Registro de solicitudes desde Power Pages.
2. Validación de campos y reglas de presentación antes del envío.
3. Generación de una referencia única de solicitud.
4. Consulta de solicitudes propias y de su estado por el solicitante.
5. Asignación de solicitudes a funcionarios o equipos responsables.
6. Revisión administrativa y solicitud de información adicional.
7. Creación y asignación de tareas técnicas.
8. Registro de resultados técnicos y de sus posibles revisiones.
9. Devolución de tareas para corrección cuando sea necesario.
10. Registro de una resolución final por parte de un perfil autorizado.
11. Comunicación del resultado y registro de los intentos de notificación.
12. Consulta interna de solicitudes, tareas, responsables e historial.
13. Trabajo móvil y offline para las operaciones técnicas que se definan.
14. Seguridad por rol, propietario, equipo y relación con la persona solicitante.
15. Configuración de tipos de solicitud y reglas sencillas de asignación.
16. Extensión del núcleo mediante entidades específicas de cada proceso.
17. Despliegue controlado entre entornos y trazabilidad de versiones.

### 2.2 Alcance del primer caso de uso: licencias

El proceso de licencias será la primera especialización de CaseFlow. El formulario deberá recoger los datos necesarios para que el funcionario pueda revisar la petición y para que el técnico pueda realizar las comprobaciones correspondientes.

Los campos específicos de la licencia todavía deben validarse. No se fijan aquí categorías, requisitos documentales, criterios técnicos o condiciones normativas que no hayan sido proporcionados. Se incorporarán en una entidad de extensión (`cf_licensedetails`) cuando se conozca el formulario real.

### 2.3 Fuera del alcance inicial

No se considera parte del primer alcance, salvo decisión expresa:

- Diseñador visual de procesos o motor BPMN/BPM universal.
- Aprobaciones multinivel y delegaciones complejas.
- Reglas de asignación basadas en carga de trabajo en tiempo real o algoritmos de optimización.
- Gestión avanzada de SLA, calendarios y escalados.
- Pagos, tasas y pasarelas de pago.
- Firma electrónica avanzada.
- Integraciones con sistemas externos todavía no identificados.
- Repositorio documental externo complejo o migración masiva de archivos.
- Cuadros de mando analíticos avanzados.
- Aplicación móvil nativa independiente.
- Inteligencia artificial generativa embebida en el proceso de negocio.
- Configuración dinámica de cualquier formulario mediante metadatos arbitrarios.

Estas capacidades podrán añadirse como módulos si existe un requisito concreto y una justificación de coste, seguridad y mantenimiento.

### 2.4 Entregas por incrementos

| Incremento | Contenido | Resultado verificable |
|---|---|---|
| A — Núcleo | `Request`, `Request Type`, contactos, propietarios, estados y Model-driven App | Registrar, consultar y tramitar una solicitud internamente. |
| B — Automatización | Asignación inicial, evento de envío y notificación | Un evento real activa un flujo observable sin duplicar la operación. |
| C — Portal | Power Pages, identidad externa y permisos por contacto | Dos contactos distintos solo consultan sus propios expedientes. |
| D — Tramitación técnica | `Work Item`, asignaciones, informes y revisiones | El trabajo se asigna, ejecuta, revisa y puede devolverse. |
| E — Resolución | Entidad de resolución, comunicación y cierre | Se registra una decisión y se consulta desde el portal. |
| F — Móvil/offline | Canvas App, perfil offline y sincronización | Un técnico completa una tarea sin conexión y sincroniza los cambios. |
| G — Extensibilidad | Tipos adicionales, datos específicos y nuevas reglas | Un segundo proceso reutiliza el núcleo sin duplicar todo el sistema. |

El alcance de cada incremento deberá quedar acordado antes de implementarlo. El hecho de que una capacidad figure en la arquitectura objetivo no significa que deba construirse en la primera iteración.

---

## 3. Principios y decisiones arquitectónicas

### 3.1 Principios de diseño

1. **Dominio antes que interfaz.** Las entidades y reglas no dependen de un canal concreto.
2. **Una única fuente de verdad.** Dataverse conserva los datos maestros y el estado del proceso.
3. **Seguridad en los datos y operaciones.** Ocultar controles en la interfaz no constituye autorización.
4. **Invariantes críticas en servidor.** Las transiciones, permisos y restricciones que deban cumplirse desde cualquier canal se validan en una capa server-side adecuada.
5. **Efectos secundarios asíncronos.** Las notificaciones no deben revertir una decisión ya persistida.
6. **Idempotencia deliberada.** Los reintentos y triggers duplicados no deben crear asignaciones o comunicaciones repetidas sin control.
7. **Historial no destructivo.** Los cambios de responsable, estado, revisión y resolución deben poder reconstruirse.
8. **Reutilización controlada.** No se generaliza un campo o flujo solo para anticipar escenarios hipotéticos.
9. **Offline como requisito de datos.** El modo offline implica perfil de datos, sincronización, seguridad y pruebas propias.
10. **Evidencia sobre afirmaciones.** Un componente generado o importado no se considera funcional hasta ejecutar pruebas reales.

### 3.2 Resolución de la diferencia entre interfaces

Los documentos de origen proponían dos distribuciones distintas: una Canvas App para toda la gestión interna y una Model-driven App como back-office inicial. La arquitectura consolidada recomienda:

| Perfil | Canal principal | Motivo |
|---|---|---|
| Solicitante externo | Power Pages | Acceso autenticado, formularios externos y consulta de expedientes propios. |
| Funcionario / gestor | Model-driven App | Gestión centrada en registros relacionados, vistas, formularios, subgrids e historial. |
| Técnico | Canvas App | Experiencia de tarea móvil, controles específicos y posible funcionamiento offline. |
| Administrador de configuración | Model-driven App | Mantenimiento del catálogo y de las reglas de asignación. |

La Canvas App puede ampliarse a funcionarios si se necesita una experiencia unificada o guiada. Esta decisión afecta a la presentación, no al modelo de datos. No se recomienda construir dos interfaces internas completas que dupliquen las mismas operaciones sin una razón funcional.

### 3.3 Decisiones arquitectónicas iniciales

| ID | Decisión | Justificación | Condición de revisión |
|---|---|---|---|
| ADR-001 | Dataverse será la fuente central de datos. | Seguridad, relaciones, auditoría y ALM de Power Platform. | Solo cambiaría ante una restricción de integración o plataforma demostrada. |
| ADR-002 | Model-driven App será el back-office administrativo base. | El trabajo del funcionario está centrado en registros y relaciones. | Si la UX requiere una experiencia altamente guiada o móvil, valorar Canvas. |
| ADR-003 | Power Pages será el canal externo. | Separación entre usuarios externos y personal interno. | Revalidar identidad, licencias y permisos del portal. |
| ADR-004 | Canvas App se reserva inicialmente para trabajo técnico especializado. | Interacción móvil y extensión offline. | Si no se requiere movilidad/offline, usar Model-driven App. |
| ADR-005 | Estado de negocio separado de `statecode/statuscode`. | Evita mezclar ciclo de vida funcional con estado técnico del registro. | Revisar al definir archivo y retención. |
| ADR-006 | Historial de asignación, trabajo y resolución en entidades propias. | Preserva iteraciones y evita sobrescribir resultados anteriores. | Reducir entidades solo si el proceso real es más simple. |
| ADR-007 | Power Automate coordina tareas asíncronas. | Notificaciones y asignaciones son efectos posteriores a la persistencia. | Usar plugin/Custom API para reglas transaccionales. |
| ADR-008 | No se implementa un motor de workflow genérico. | El caso inicial tiene un flujo conocido y acotado. | Reconsiderar si aparecen procesos con variaciones sustanciales. |
| ADR-009 | Offline será una extensión explícita. | Introduce complejidad de datos, sincronización y seguridad del dispositivo. | Se implementa cuando el escenario y los dispositivos estén definidos. |
| ADR-010 | Agentes IA/MCP son herramientas de desarrollo, no componentes runtime. | Separación entre ingeniería de la solución y operación del negocio. | Solo cambiaría si se aprueba un caso de IA dentro del producto. |

### 3.4 Límites del núcleo

| Área | Pertenece a CaseFlow Core | Pertenece a una especialización |
|---|---|---|
| Solicitud | Identidad, tipo, solicitante, propietario, estado, prioridad y fechas | Campos propios de licencia, compra, RR. HH. o inspección. |
| Asignación | Responsable, rol, fecha, motivo e historial | Reglas específicas de zona, especialidad o disponibilidad. |
| Trabajo | Tarea, responsable, resultado, revisión | Cuestionarios, visitas, mediciones y protocolos especializados. |
| Resolución | Decisión, motivo, responsable y fecha | Textos legales, condiciones y plantillas particulares. |
| Comunicación | Evento, canal, destinatario, estado e idempotencia | Plantillas, proveedor y contenido por tipo de solicitud. |
| Presentación | Contratos de datos y permisos | Diseño visual específico de cada canal. |

---

## 4. Actores, responsabilidades y permisos

### 4.1 Solicitante externo

Es la persona que presenta una solicitud y consulta su evolución.

**Puede:**
- Autenticarse en Power Pages.
- Crear una solicitud de los tipos habilitados para el portal.
- Guardar un borrador cuando el tipo de solicitud lo permita.
- Enviar la solicitud y obtener una referencia.
- Consultar sus propias solicitudes y los estados visibles.
- Consultar la resolución pública cuando esté disponible.
- Responder a solicitudes de información adicional.
- Adjuntar documentación si el tipo de solicitud y los permisos lo permiten.

**No puede:**
- Consultar expedientes de otras personas.
- Modificar responsables, asignaciones internas o estados de tramitación.
- Crear o modificar informes técnicos.
- Aprobar o rechazar solicitudes.
- Consultar notas internas, historial interno o errores de automatización.

### 4.2 Funcionario / gestor

Es responsable de la revisión administrativa y coordinación del expediente.

**Puede, según su ámbito:**
- Consultar las solicitudes asignadas a su usuario o equipo.
- Asumir o reasignar una solicitud cuando tenga permiso.
- Revisar los datos del solicitante y la información aportada.
- Solicitar información adicional y controlar su respuesta.
- Crear y asignar tareas técnicas.
- Consultar informes y resultados técnicos.
- Aceptar el trabajo o devolverlo para corrección.
- Preparar o registrar la resolución si dispone de autoridad para ello.
- Consultar el historial de estados, asignaciones y comunicaciones.

No todos los funcionarios tendrán permiso para aprobar o rechazar. La revisión administrativa y la decisión final son responsabilidades separables.

### 4.3 Técnico

Es responsable de ejecutar el trabajo técnico asignado y registrar su resultado.

**Puede:**
- Consultar los elementos de trabajo asignados a su usuario o equipo.
- Acceder a los datos estrictamente necesarios de la solicitud.
- Iniciar una tarea, registrar observaciones y resultados.
- Crear una nueva versión de informe técnico.
- Enviar el trabajo a revisión.
- Corregir un trabajo devuelto y presentar una nueva versión.
- Trabajar offline en las operaciones incluidas en el perfil aprobado.
- Consultar el estado de sincronización y los errores que requieran intervención.

**No puede por defecto:**
- Cambiar la identidad del solicitante.
- Cambiar el propietario administrativo de la solicitud.
- Aprobar o rechazar la solicitud.
- Modificar informes ya enviados; deberá generar una nueva versión cuando proceda.
- Acceder a tareas de otros técnicos sin permiso.

### 4.4 Aprobador / responsable de decisión

Puede revisar el expediente y la evidencia técnica, registrar la resolución y autorizar el cierre. Puede coincidir con el funcionario, pero la autorización debe asignarse explícitamente.

### 4.5 Administrador de configuración

Mantiene los tipos de solicitud, reglas de asignación, parámetros y elementos técnicos de la solución. La administración técnica no otorga automáticamente capacidad para aprobar o rechazar solicitudes.

### 4.6 Identidades de sistema e integración

Las conexiones de Power Automate y las integraciones usarán identidades controladas y privilegios mínimos. No se utilizará una cuenta administrativa global como identidad operativa por comodidad.

### 4.7 Matriz resumida de responsabilidades

| Operación | Solicitante | Funcionario | Técnico | Aprobador | Admin. configuración |
|---|---:|---:|---:|---:|---:|
| Crear solicitud propia | Sí | Según proceso | No por defecto | Según proceso | No por defecto |
| Consultar solicitud propia | Sí | Según ámbito | Solo si está asignado | Según ámbito | Según permisos técnicos |
| Consultar solicitudes ajenas | No | Según ámbito | Solo si está asignado | Según ámbito | No por defecto |
| Solicitar información | No | Sí | No | Según proceso | No |
| Responder solicitud de información | Sí, propia | No por defecto | No | No | No |
| Asignar funcionario | No | Según permisos | No | No | Configuración de reglas |
| Asignar técnico | No | Sí, si está autorizado | No | Según proceso | No |
| Registrar trabajo técnico | No | No por defecto | Sí, asignado | No | No |
| Revisar trabajo técnico | No | Sí | No | Sí, si procede | No |
| Aprobar / rechazar | No | Solo si está autorizado | No por defecto | Sí | No por defecto |
| Administrar tipos | No | No por defecto | No | No | Sí |

---

## 5. Proceso funcional de extremo a extremo

### 5.1 Escenario de referencia

Una persona necesita obtener una licencia. Accede al portal, selecciona el tipo de solicitud, completa el formulario y lo envía. El sistema genera una referencia y asigna la solicitud a un equipo o funcionario. El funcionario revisa la información y, si necesita aclaraciones, abre una petición de información adicional. Cuando los datos son suficientes, crea o asigna el trabajo técnico correspondiente.

El técnico recibe la tarea, consulta los datos necesarios y realiza las comprobaciones. Registra el resultado y lo envía a revisión. El funcionario revisa el informe; si está incompleto, lo devuelve para corrección. Si es correcto, la solicitud pasa a la fase de decisión. Un aprobador autorizado registra la resolución. La decisión se guarda en Dataverse y se inicia la comunicación. La persona solicitante puede consultar el resultado desde el portal, incluso si el envío del correo requiere un reintento.

### 5.2 Flujo principal

1. **Registro:** el solicitante accede a Power Pages y crea una solicitud.
2. **Validación:** el portal valida los campos obligatorios y el servidor vuelve a validar las reglas críticas.
3. **Envío:** la solicitud pasa de `Draft` a `Submitted`; se genera la referencia y la fecha efectiva de envío.
4. **Asignación administrativa:** el sistema aplica la regla configurada o deriva a una bandeja de asignación manual.
5. **Revisión:** el funcionario abre la solicitud y la pasa a `In Review`.
6. **Información adicional:** si falta información, registra una petición; el solicitante responde y la solicitud vuelve a revisión.
7. **Asignación técnica:** si el tipo de solicitud lo requiere, se crea un `Work Item` y se asigna a un técnico o equipo.
8. **Ejecución:** el técnico inicia el trabajo, registra observaciones y genera un informe.
9. **Revisión técnica:** el funcionario acepta el informe o lo devuelve con un motivo concreto.
10. **Decisión:** la solicitud pasa a `Pending Final Decision`; un aprobador autorizado registra `Approved` o `Rejected`.
11. **Comunicación:** se crea una operación de comunicación y se envía la notificación configurada.
12. **Cierre:** se cierra el expediente según las reglas del tipo de solicitud. Un error de correo no elimina ni revierte la decisión.

### 5.3 Diagrama de proceso funcional

```mermaid
flowchart TD
    A[Solicitante accede a Power Pages] --> B[Completa formulario de licencia]
    B --> C{¿Datos válidos?}
    C -->|No| B
    C -->|Sí| D[Envía solicitud]
    D --> E[(Dataverse: Request Submitted)]
    E --> F[Regla de asignación]
    F --> G[Funcionario revisa en Model-driven App]
    G --> H{¿Información suficiente?}
    H -->|No| I[Crear solicitud de información]
    I --> J[Solicitante responde en portal]
    J --> G
    H -->|Sí| K{¿Requiere trabajo técnico?}
    K -->|No| P[Pending Final Decision]
    K -->|Sí| L[Crear Work Item y asignar técnico]
    L --> M[Técnico trabaja en Canvas App]
    M --> N[Enviar Work Report]
    N --> O{¿Informe aceptado?}
    O -->|No| Q[Devolver para corrección]
    Q --> M
    O -->|Sí| P
    P --> R[Aprobador registra resolución]
    R --> S[Crear comunicación y notificar]
    S --> T[Solicitante consulta resultado]
    T --> U[Cerrar expediente]
```

### 5.4 Flujo por perfil

| Momento | Solicitante | Funcionario | Técnico | Sistema |
|---|---|---|---|---|
| Registro | Crea y envía | — | — | Persiste y genera referencia |
| Asignación | Recibe confirmación | Recibe solicitud | — | Aplica regla de asignación |
| Revisión | Consulta estado | Revisa y solicita información | — | Registra cambios e historial |
| Información adicional | Responde | Evalúa respuesta | — | Reabre revisión |
| Trabajo técnico | Consulta progreso | Asigna y supervisa | Ejecuta y documenta | Actualiza tarea y notifica |
| Revisión técnica | — | Acepta o devuelve | Corrige si procede | Conserva versiones e historial |
| Resolución | Consulta resultado | Prepara expediente | — | Registra decisión autorizada |
| Comunicación | Recibe aviso | Supervisa incidencias | — | Registra intentos y resultado |
| Cierre | Consulta resultado | Verifica cierre | — | Finaliza el expediente |

### 5.5 Excepciones funcionales

- **No existe regla de asignación:** la solicitud queda en una bandeja de asignación manual y genera una incidencia operativa; no se asigna silenciosamente a una persona aleatoria.
- **El solicitante no responde:** la petición de información permanece abierta hasta su vencimiento o cancelación según política; el vencimiento no implica rechazo automático salvo regla aprobada.
- **El técnico no completa la tarea:** el funcionario puede reasignar o cancelar la tarea según sus permisos; el historial conserva el responsable anterior.
- **El informe es devuelto:** se conserva el informe anterior y se crea una nueva versión para la corrección.
- **Falla una notificación:** la decisión se mantiene; el registro de comunicación queda en estado recuperable.
- **Conflicto offline:** el cambio no se sobrescribe silenciosamente; se presenta el conflicto o se aplica la regla de resolución acordada.
- **Resolución incorrecta:** no se edita de forma destructiva una decisión cerrada; se aplica un procedimiento de revocación o nueva resolución si el negocio lo autoriza.

---

## 6. Estados y ciclo de vida

### 6.1 Estados funcionales de la solicitud

El estado funcional representa la fase del negocio. No debe confundirse con los campos técnicos `statecode` y `statuscode` de Dataverse.

| Estado | Significado | Responsable principal |
|---|---|---|
| `Draft` | Solicitud en preparación, todavía no enviada. | Solicitante |
| `Submitted` | Solicitud enviada y pendiente de asignación o revisión. | Sistema |
| `Assigned to Officer` | Solicitud asignada a un funcionario o equipo. | Funcionario |
| `In Review` | Revisión administrativa en curso. | Funcionario |
| `More Information Required` | Se ha solicitado información adicional. | Solicitante |
| `Assigned to Technician` | Existe trabajo técnico asignado. | Técnico |
| `In Progress` | El trabajo técnico está en ejecución. | Técnico |
| `Work Completed` | El técnico ha enviado el resultado. | Funcionario |
| `Returned to Technician` | El trabajo requiere correcciones. | Técnico |
| `Pending Final Decision` | La revisión está aceptada y falta la decisión final. | Aprobador |
| `Approved` | Solicitud aprobada. | Aprobador autorizado |
| `Rejected` | Solicitud rechazada. | Aprobador autorizado |
| `Closed` | Expediente finalizado según la política de cierre. | Sistema / funcionario |

`Cancelled` y `Reopened` se consideran estados de extensión. No se incorporarán al primer flujo sin definir sus permisos, condiciones y consecuencias.

### 6.2 Diagrama de estados

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Submitted: Submit
    Submitted --> AssignedToOfficer: Assign officer
    AssignedToOfficer --> InReview: Start review
    InReview --> MoreInformationRequired: Request information
    MoreInformationRequired --> InReview: Applicant responds
    InReview --> AssignedToTechnician: Create and assign work
    InReview --> PendingFinalDecision: No technical work required
    AssignedToTechnician --> InProgress: Technician starts
    InProgress --> WorkCompleted: Submit report
    WorkCompleted --> ReturnedToTechnician: Return for correction
    ReturnedToTechnician --> InProgress: Resume work
    WorkCompleted --> PendingFinalDecision: Accept technical work
    PendingFinalDecision --> Approved: Approve
    PendingFinalDecision --> Rejected: Reject
    Approved --> Closed: Complete closure
    Rejected --> Closed: Complete closure
    Closed --> [*]
```

### 6.3 Matriz de transiciones

| Estado origen | Acción | Estado destino | Rol autorizado | Validaciones mínimas |
|---|---|---|---|---|
| Draft | Enviar | Submitted | Solicitante titular o gestor autorizado | Tipo activo, campos obligatorios, solicitante válido. |
| Submitted | Asignar funcionario | Assigned to Officer | Sistema / gestor de asignación | Regla válida o asignación manual autorizada. |
| Assigned to Officer | Iniciar revisión | In Review | Funcionario asignado | Usuario o equipo con acceso efectivo. |
| In Review | Solicitar información | More Information Required | Funcionario | Motivo y petición registrada. |
| More Information Required | Responder | In Review | Solicitante titular | Respuesta vinculada a la petición abierta. |
| In Review | Asignar trabajo | Assigned to Technician | Funcionario autorizado | Tipo requiere trabajo y Work Item asignado. |
| In Review | Pasar a decisión | Pending Final Decision | Funcionario autorizado | Tipo no requiere trabajo o revisión completada. |
| Assigned to Technician | Iniciar tarea | In Progress | Técnico asignado | Asignación activa. |
| In Progress | Enviar informe | Work Completed | Técnico asignado | Informe mínimo y versión válidos. |
| Work Completed | Devolver | Returned to Technician | Funcionario revisor | Motivo de devolución obligatorio. |
| Returned to Technician | Reanudar | In Progress | Técnico asignado | Nueva ejecución o corrección autorizada. |
| Work Completed | Aceptar trabajo | Pending Final Decision | Funcionario revisor | Informe revisado y aceptado. |
| Pending Final Decision | Aprobar | Approved | Aprobador autorizado | Motivo y datos de resolución válidos. |
| Pending Final Decision | Rechazar | Rejected | Aprobador autorizado | Motivo de rechazo obligatorio. |
| Approved / Rejected | Cerrar | Closed | Sistema / funcionario | Resolución persistida y comunicación registrada. |

### 6.4 Invariantes del ciclo de vida

1. Una solicitud no puede enviarse sin tipo y solicitante identificables.
2. Una solicitud enviada debe entrar en una ruta de asignación válida.
3. Un técnico solo puede iniciar una tarea con asignación activa.
4. Un trabajo no puede completarse sin un informe mínimo.
5. Una revisión devuelta debe conservar el informe anterior y su motivo.
6. La decisión final solo puede registrarla un aprobador autorizado.
7. Una solicitud aprobada o rechazada no se modifica mediante edición ordinaria de campos.
8. La comunicación no modifica la decisión ya persistida.
9. Los cambios de estado relevantes generan historial.
10. El cierre no elimina el historial ni los documentos vinculados.

### 6.5 Estado funcional frente al estado de Dataverse

`cf_requeststatus` será un Choice de negocio independiente de `statecode/statuscode`. Se recomienda mantener el registro activo durante las fases de tramitación, aprobación y rechazo. El estado técnico de Dataverse se utilizará para la gestión de registros inactivos cuando exista una política de archivo definida. No se debe automatizar la equivalencia entre ambos campos sin comprobar el efecto en formularios, vistas, permisos, integraciones y operación.

---

## 7. Requisitos funcionales

### 7.1 Registro y consulta

| ID | Requisito | Descripción | Prioridad |
|---|---|---|---|
| RF-01 | Crear solicitud | El solicitante podrá iniciar una solicitud de un tipo habilitado. | Must |
| RF-02 | Guardar borrador | El portal podrá conservar un borrador antes del envío si el tipo lo permite. | Should |
| RF-03 | Validar campos | El sistema comprobará campos obligatorios, formatos y reglas del tipo antes de aceptar el envío. | Must |
| RF-04 | Enviar solicitud | El envío registrará `Submitted`, `Submitted On` y el solicitante asociado. | Must |
| RF-05 | Generar referencia | El sistema asignará un número de solicitud único y legible. | Must |
| RF-06 | Confirmar envío | El solicitante recibirá una confirmación visual y, si está habilitado, una comunicación. | Must |
| RF-07 | Consultar solicitudes propias | El solicitante solo podrá consultar las solicitudes vinculadas a su identidad. | Must |
| RF-08 | Consultar estado y resolución | El portal mostrará los estados y datos expresamente autorizados para el solicitante. | Must |

### 7.2 Gestión administrativa y asignación

| ID | Requisito | Descripción | Prioridad |
|---|---|---|---|
| RF-09 | Asignar funcionario | El sistema aplicará una regla de asignación o enviará la solicitud a una bandeja manual. | Must |
| RF-10 | Consultar bandeja | El funcionario verá solicitudes de su ámbito y las asignadas a su usuario o equipo. | Must |
| RF-11 | Revisar solicitud | El funcionario podrá revisar datos, registrar observaciones y cambiar el estado mediante acciones válidas. | Must |
| RF-12 | Solicitar información | El funcionario podrá abrir una petición de información adicional cuando el tipo lo permita. | Should |
| RF-13 | Responder información | El solicitante podrá responder a una petición abierta y aportar datos o documentos autorizados. | Should |
| RF-14 | Asignar técnico | El funcionario podrá crear un trabajo y asignarlo a un técnico o equipo autorizado. | Must para tipos con trabajo técnico |
| RF-15 | Reasignar | El usuario autorizado podrá reasignar una solicitud o tarea conservando el historial. | Should |

### 7.3 Ejecución y revisión técnica

| ID | Requisito | Descripción | Prioridad |
|---|---|---|---|
| RF-16 | Consultar tareas | El técnico podrá consultar las tareas activas que tenga asignadas. | Must para tipos con trabajo técnico |
| RF-17 | Consultar contexto | El técnico verá los datos de la solicitud necesarios para ejecutar su tarea. | Must |
| RF-18 | Iniciar trabajo | El técnico podrá marcar una tarea como iniciada cuando tenga una asignación activa. | Must |
| RF-19 | Registrar resultado | El técnico podrá registrar observaciones, hallazgos, resultado y recomendación. | Must |
| RF-20 | Versionar informe | Cada envío o corrección conservará la versión anterior del informe. | Must |
| RF-21 | Completar trabajo | El técnico podrá enviar el trabajo a revisión cuando se cumplan los campos mínimos. | Must |
| RF-22 | Revisar trabajo | El funcionario podrá aceptar el informe o devolverlo con un motivo. | Must |

### 7.4 Resolución y comunicación

| ID | Requisito | Descripción | Prioridad |
|---|---|---|---|
| RF-23 | Registrar resolución | Un aprobador autorizado podrá registrar una decisión final y su justificación. | Must |
| RF-24 | Mantener histórico de resoluciones | Las rectificaciones autorizadas crearán una nueva resolución o revisión, sin borrar la anterior. | Should |
| RF-25 | Notificar resultado | El sistema iniciará la comunicación configurada después de persistir la decisión. | Must |
| RF-26 | Registrar comunicación | Se conservarán destinatario, canal, plantilla, estado, intentos y error saneado. | Must |
| RF-27 | Consultar resolución | El solicitante podrá consultar la parte pública de la resolución desde el portal. | Must |
| RF-28 | Cerrar expediente | El expediente se cerrará cuando se cumplan las condiciones de cierre del tipo de solicitud. | Must |

### 7.5 Trabajo offline y reutilización

| ID | Requisito | Descripción | Prioridad |
|---|---|---|---|
| RF-29 | Consultar datos offline | El técnico podrá consultar asignaciones y datos descargados previamente en el perfil offline. | Condicional |
| RF-30 | Registrar trabajo offline | El técnico podrá guardar localmente las operaciones admitidas por la configuración offline. | Condicional |
| RF-31 | Sincronizar cambios | Al recuperar conectividad, los cambios se sincronizarán o se mostrarán como conflicto/error. | Condicional |
| RF-32 | Mostrar sincronización | La interfaz distinguirá datos locales pendientes de datos confirmados por Dataverse. | Condicional |
| RF-33 | Configurar tipos | Un administrador autorizado podrá habilitar/deshabilitar tipos y mantener parámetros simples. | Should |
| RF-34 | Reutilizar núcleo | Un nuevo proceso podrá utilizar entidades comunes y añadir datos específicos cuando proceda. | Must |
| RF-35 | Adjuntar documentos | El usuario autorizado podrá adjuntar documentación dentro de los límites definidos. | Condicional |

---

## 8. Reglas de negocio

| ID | Regla | Aplicación |
|---|---|---|
| RN-01 | Toda solicitud tendrá un identificador GUID de Dataverse y una referencia funcional única. | Dataverse |
| RN-02 | Toda solicitud enviada estará vinculada a un solicitante identificable. | Portal / servidor |
| RN-03 | Toda solicitud tendrá un tipo activo y permitido para el canal de entrada. | Servidor |
| RN-04 | El envío solo se aceptará si se cumplen los campos obligatorios del tipo. | Portal y servidor |
| RN-05 | `Submitted On` se registrará en la transición efectiva, no se inferirá de `Created On`. | Servidor |
| RN-06 | Toda solicitud enviada tendrá una asignación válida o quedará explícitamente pendiente de asignación manual. | Servidor / flujo |
| RN-07 | La persona solicitante solo podrá leer sus solicitudes y los datos públicos relacionados. | Power Pages / Dataverse |
| RN-08 | El funcionario solo gestionará solicitudes dentro de su ámbito de seguridad. | Dataverse |
| RN-09 | Solo un usuario autorizado podrá asignar técnicos. | Servidor |
| RN-10 | Un técnico solo iniciará una tarea con asignación activa. | Servidor |
| RN-11 | Un técnico registrará un resultado antes de enviar el trabajo a revisión. | Servidor |
| RN-12 | Un informe enviado no se sobrescribirá; una corrección generará una nueva versión. | Dataverse |
| RN-13 | La devolución de un trabajo exigirá un motivo y conservará el informe revisado. | Servidor |
| RN-14 | La resolución final requerirá un aprobador autorizado y una justificación conforme al tipo. | Servidor |
| RN-15 | Una solicitud aprobada o rechazada no podrá modificarse mediante edición ordinaria. | Servidor |
| RN-16 | Una rectificación de resolución conservará la decisión anterior y registrará quién la sustituyó. | Dataverse |
| RN-17 | Los cambios relevantes de estado y responsable quedarán trazados. | Dataverse |
| RN-18 | Un fallo de notificación no eliminará ni revertirá una solicitud o resolución ya guardada. | Power Automate |
| RN-19 | Los reintentos no generarán asignaciones ni comunicaciones duplicadas sin control. | Dataverse / Power Automate |
| RN-20 | El solicitante no podrá cambiar campos internos, propietarios, responsables ni decisiones. | Seguridad |
| RN-21 | El técnico no podrá aprobar o rechazar por defecto. | Seguridad |
| RN-22 | Los tipos inactivos no estarán disponibles para nuevas solicitudes, pero seguirán vinculados a los expedientes históricos. | Dataverse |
| RN-23 | No se borrarán físicamente solicitudes cerradas como operación ordinaria. | Gobierno de datos |
| RN-24 | Los datos descargados para uso offline se limitarán a los estrictamente necesarios. | Canvas / seguridad |
| RN-25 | Los conflictos de sincronización no se resolverán mediante sobrescritura silenciosa. | Canvas / Dataverse |
| RN-26 | La configuración de un tipo no se utilizará como lenguaje genérico para ejecutar procesos arbitrarios. | Arquitectura |
| RN-27 | Los documentos tendrán un nivel de acceso igual o más restrictivo que el expediente al que pertenecen. | Seguridad documental |
| RN-28 | Los cambios de configuración no alterarán retroactivamente la interpretación de expedientes cerrados sin migración controlada. | Gobierno de datos |

---

## 9. Arquitectura de solución

### 9.1 Diagrama de contexto

```mermaid
flowchart LR
    APPLICANT[Solicitante externo] --> PORTAL[Power Pages]
    OFFICER[Funcionario / gestor] --> MDA[Model-driven App]
    TECHNICIAN[Técnico] --> CANVAS[Canvas App]
    ADMIN[Administrador de configuración] --> MDA
    PORTAL --> DV[(Dataverse - CaseFlow Core)]
    MDA --> DV
    CANVAS --> DV
    DV --> FLOWS[Power Automate]
    FLOWS --> MAIL[Email / canales autorizados]
    FLOWS --> LOG[Communication Log]
    IDP[Proveedor de identidad] -. autenticación .-> PORTAL
    OPS[Operaciones / soporte] --> MON[Historial de flujos y monitorización]
    FLOWS --> MON
```

Los canales acceden al mismo dominio de información. La autenticación del portal identifica a la persona; las table permissions y la relación con Contact determinan qué registros puede consultar. El back-office utiliza security roles, ownership y equipos. Canvas aplica los permisos de Dataverse y limita además el conjunto de datos descargado para uso offline.

### 9.2 Arquitectura lógica por capas

```mermaid
flowchart TB
    subgraph CHANNELS[Canales de presentación]
        P[Power Pages]
        M[Model-driven App]
        C[Canvas App]
    end
    subgraph DOMAIN[Dominio CaseFlow]
        R[Request]
        RT[Request Type]
        A[Assignment]
        W[Work Item]
        WR[Work Report]
        REV[Review]
        RES[Resolution]
        SH[Status History]
    end
    subgraph SECURITY[Seguridad y reglas]
        ID[Identidad y roles]
        AUTH[Autorización por registro]
        TRANS[Validación de transiciones]
    end
    subgraph ASYNC[Procesamiento asíncrono]
        F1[Request Submitted]
        F2[Request Resolved]
        F3[Assignment / Recovery]
        OBS[Observabilidad e idempotencia]
    end
    subgraph DATA[Plataforma de datos]
        DV[(Dataverse)]
        DOC[File / SharePoint, si aplica]
    end
    P --> ID
    M --> ID
    C --> ID
    ID --> AUTH
    AUTH --> DOMAIN
    DOMAIN --> TRANS
    DOMAIN --> DV
    DV --> F1
    DV --> F2
    DV --> F3
    F1 --> OBS
    F2 --> OBS
    F3 --> OBS
    F1 --> DOC
    F2 --> DOC
```

El diagrama es lógico. No implica que exista un servicio de dominio independiente implementado en C#. Las reglas pueden utilizar capacidades nativas de Dataverse, Power Automate y componentes server-side según el nivel de atomicidad y seguridad requerido.

### 9.3 Diagrama de despliegue lógico

```mermaid
flowchart TB
    BROWSER[Browser externo] --> PP[Power Pages]
    CLIENT[Browser / Teams / móvil interno] --> MDA[Model-driven App]
    MOBILE[Power Apps Mobile] --> CA[Canvas App]
    PP --> DV[(Dataverse environment)]
    MDA --> DV
    CA --> DV
    DV --> PA[Cloud flows]
    PA --> EXTERNAL[Email / sistemas externos autorizados]
    DEV[Repositorio y herramientas de desarrollo] --> ALM[Build / PAC CLI / pipeline]
    ALM --> DEVENV[DEV]
    ALM --> TESTENV[TEST]
    ALM --> PRODENV[PROD]
```

Los entornos DEV, TEST y PROD son entornos de plataforma separados. El diagrama no significa que las aplicaciones de usuario se conecten a todos ellos simultáneamente.

### 9.4 Interacciones principales entre componentes

**Registro de solicitud**

```mermaid
sequenceDiagram
    autonumber
    actor U as Solicitante
    participant P as Power Pages
    participant D as Dataverse
    participant F as Flow RequestSubmitted
    participant C as Communication Log
    U->>P: Completa y envía formulario
    P->>D: Crear Request y datos de extensión
    D-->>P: Request ID y referencia
    P-->>U: Confirmación en pantalla
    D-->>F: Cambio a Submitted
    F->>D: Resolver regla de asignación
    F->>D: Crear Assignment / actualizar owner
    F->>C: Registrar notificación de asignación
    F-->>U: Aviso por canal configurado
```

**Resolución y comunicación**

```mermaid
sequenceDiagram
    autonumber
    actor A as Aprobador
    participant D as Dataverse
    participant F as Flow RequestResolved
    participant L as Communication Log
    participant M as Canal de notificación
    A->>D: Registrar Approved / Rejected
    D-->>A: Confirmación de decisión persistida
    D-->>F: Evento de resolución
    F->>L: Crear o reclamar clave idempotente
    alt Operación ya procesada
        L-->>F: Detectar duplicado
        F-->>F: Finalizar sin reenviar
    else Operación nueva
        F->>M: Enviar comunicación
        alt Envío correcto
            M-->>F: Confirmación del proveedor
            F->>L: Marcar Sent y guardar referencia externa
        else Error
            M-->>F: Error
            F->>L: Marcar Failed y registrar causa saneada
        end
    end
```

### 9.5 Responsabilidades de cada componente

| Componente | Responsabilidad | No debe asumir |
|---|---|---|
| Power Pages | Registro, consulta propia, respuesta a información adicional y presentación de resolución pública. | Autorizar decisiones internas o exponer tablas técnicas. |
| Model-driven App | Gestión administrativa, bandejas, asignaciones, revisión, configuración y resolución según rol. | Sustituir validaciones server-side mediante ocultación de controles. |
| Canvas App | Ejecución de tareas técnicas, UX móvil y offline cuando esté configurado. | Mantener una base maestra independiente de Dataverse. |
| Dataverse | Persistencia, relaciones, ownership, seguridad, auditoría y estado del dominio. | Enviar comunicaciones externas por sí solo. |
| Power Automate | Asignaciones, notificaciones, orquestación, reintentos y tareas asíncronas. | Ser la única barrera de seguridad o la única validación de transacciones críticas. |
| Plugin / Custom API | Validaciones transaccionales, operaciones de dominio que requieren consistencia server-side. | Sustituir flujos de comunicación sencillos sin necesidad. |
| MCP / agente IA | Acelerar análisis, generación, inspección y pruebas durante el desarrollo. | Ser parte del runtime funcional ni aprobar cambios sin revisión humana. |

### 9.6 Criterio de selección de interfaz

- Utilizar **Model-driven App** cuando predominen formularios de registros, vistas, relaciones, subgrids, historial y administración.
- Utilizar **Canvas App** cuando la interacción requiera una experiencia táctil o guiada, captura de datos en campo, controles específicos o modo offline.
- Utilizar **Power Pages** cuando la persona usuaria sea externa y deba acceder de forma autenticada a una parte limitada del expediente.
- No duplicar en Canvas y Model-driven todas las operaciones internas salvo que exista una necesidad clara de experiencia o dispositivo.

---

## 10. Modelo de datos completo

### 10.1 Criterios generales de modelado

- El prefijo `cf_` es ilustrativo; se debe usar el publisher prefix real del entorno.
- Cada tabla personalizada tendrá su GUID primario generado por Dataverse.
- Los nombres lógicos se expresan en minúsculas y en inglés para facilitar integración y mantenimiento.
- Las etiquetas visibles podrán localizarse al español u otros idiomas sin cambiar los nombres lógicos.
- Los campos estándar `ownerid`, `createdon`, `createdby`, `modifiedon`, `modifiedby`, `statecode` y `statuscode` se utilizarán cuando correspondan al tipo de tabla.
- Las tablas marcadas como **núcleo** se implementarán primero. Las tablas de **proceso completo** se incorporarán al habilitar la tramitación técnica, información adicional y resolución. Las tablas **condicionales** dependen de requisitos confirmados.
- No se recomienda guardar listas estructuradas, resultados técnicos o múltiples responsables en campos de texto multilínea o JSON cuando requieren consultas, permisos o historial independientes.

### 10.2 Vista conceptual del modelo entidad-relación

```mermaid
erDiagram
    CONTACT ||--o{ CF_REQUEST : submits
    ACCOUNT o|--o{ CF_REQUEST : represents
    CF_REQUESTTYPE ||--o{ CF_REQUEST : classifies
    CF_REQUEST ||--o{ CF_ASSIGNMENT : has
    CF_WORKITEM o|--o{ CF_ASSIGNMENT : assigned_through
    CF_REQUEST ||--o{ CF_WORKITEM : contains
    CF_WORKITEM ||--o{ CF_WORKREPORT : produces
    CF_WORKITEM ||--o{ CF_WORKITEMHISTORY : records
    CF_WORKREPORT ||--o{ CF_REVIEW : receives
    CF_REQUEST ||--o{ CF_RESOLUTION : has_decisions
    CF_REQUEST ||--o{ CF_STATUSHISTORY : records
    CF_REQUEST ||--o{ CF_INFORMATIONREQUEST : asks
    CF_INFORMATIONREQUEST ||--o{ CF_INFORMATIONRESPONSE : receives
    CF_REQUEST ||--o{ CF_COMMUNICATIONLOG : logs
    CF_REQUESTTYPE ||--o{ CF_ASSIGNMENTRULE : routes
    CF_REQUEST ||--o{ CF_DOCUMENTRECORD : contains
    CF_REQUEST ||--o| CF_LICENSEDETAILS : specializes
    CF_REQUEST ||--o{ CF_AUTOMATIONOPERATION : processes

    CONTACT {
        guid contactid PK
        string fullname
        string emailaddress1
    }
    ACCOUNT {
        guid accountid PK
        string name
    }
    CF_REQUESTTYPE {
        guid cf_requesttypeid PK
        string cf_code UK
        string cf_name
        boolean cf_isactive
    }
    CF_REQUEST {
        guid cf_requestid PK
        string cf_requestnumber UK
        guid cf_requesttypeid FK
        guid cf_applicantcontactid FK
        choice cf_requeststatus
        guid ownerid
    }
    CF_ASSIGNMENT {
        guid cf_assignmentid PK
        guid cf_requestid FK
        guid cf_workitemid FK
        choice cf_assignmentrole
        choice cf_assignmentstatus
    }
    CF_WORKITEM {
        guid cf_workitemid PK
        guid cf_requestid FK
        choice cf_workitemstatus
        guid ownerid
    }
    CF_WORKITEMHISTORY {
        guid cf_workitemhistoryid PK
        guid cf_workitemid FK
        choice cf_fromstatus
        choice cf_tostatus
    }
    CF_WORKREPORT {
        guid cf_workreportid PK
        guid cf_workitemid FK
        int cf_versionnumber
        choice cf_reportstatus
    }
    CF_REVIEW {
        guid cf_reviewid PK
        guid cf_workreportid FK
        choice cf_reviewdecision
    }
    CF_RESOLUTION {
        guid cf_resolutionid PK
        guid cf_requestid FK
        choice cf_decision
        boolean cf_iscurrent
    }
    CF_STATUSHISTORY {
        guid cf_statushistoryid PK
        guid cf_requestid FK
        choice cf_fromstatus
        choice cf_tostatus
    }
    CF_INFORMATIONREQUEST {
        guid cf_informationrequestid PK
        guid cf_requestid FK
        choice cf_informationstatus
    }
    CF_INFORMATIONRESPONSE {
        guid cf_informationresponseid PK
        guid cf_informationrequestid FK
    }
    CF_COMMUNICATIONLOG {
        guid cf_communicationlogid PK
        guid cf_requestid FK
        string cf_idempotencykey UK
        choice cf_deliverystatus
    }
    CF_ASSIGNMENTRULE {
        guid cf_assignmentruleid PK
        guid cf_requesttypeid FK
        choice cf_assignmentrole
    }
    CF_DOCUMENTRECORD {
        guid cf_documentrecordid PK
        guid cf_requestid FK
        string cf_filename
        choice cf_visibility
    }
    CF_LICENSEDETAILS {
        guid cf_licensedetailsid PK
        guid cf_requestid FK
    }
    CF_AUTOMATIONOPERATION {
        guid cf_automationoperationid PK
        guid cf_requestid FK
        string cf_operationkey UK
        choice cf_operationstatus
    }
```

> El diagrama es conceptual. `ownerid` es un lookup polimórfico estándar que puede apuntar a usuario o equipo; no se representa como una relación simple. Las cardinalidades y comportamientos de cascada se configurarán en Dataverse y se verificarán en los metadatos reales.

### 10.3 Catálogo de tablas y prioridad

| Tabla lógica | Nombre funcional | Ownership recomendado | Nivel | Propósito |
|---|---|---|---|---|
| `cf_requesttype` | Tipo de solicitud | Organization-owned | Núcleo | Catálogo de procesos y parámetros sencillos. |
| `cf_request` | Solicitud | User/Team-owned | Núcleo | Registro principal y estado global. |
| `cf_assignment` | Asignación | Organization-owned | Proceso completo | Historial de asignaciones a funcionarios y técnicos. |
| `cf_workitem` | Trabajo técnico | User/Team-owned | Proceso completo | Unidad de trabajo asignable a una persona o equipo. |
| `cf_workreport` | Informe técnico | User/Team-owned | Proceso completo | Resultado versionado de la ejecución técnica. |
| `cf_workitemhistory` | Historial de tarea técnica | Organization-owned | Condicional | Línea temporal consultable de estados de Work Item, si la auditoría nativa no basta. |
| `cf_review` | Revisión técnica | Organization-owned | Proceso completo | Aceptación o devolución de un informe. |
| `cf_resolution` | Resolución | Organization-owned | Proceso completo | Decisión administrativa final y su historial. |
| `cf_statushistory` | Historial de estados | Organization-owned | Núcleo ampliado | Trazabilidad de transiciones de la solicitud. |
| `cf_informationrequest` | Petición de información | User/Team-owned | Extensión funcional | Solicitud de aclaración al solicitante. |
| `cf_informationresponse` | Respuesta de información | User/Team-owned | Extensión funcional | Respuesta asociada a una petición. |
| `cf_communicationlog` | Registro de comunicación | Organization-owned | Núcleo ampliado | Trazabilidad e idempotencia de notificaciones. |
| `cf_assignmentrule` | Regla de asignación | Organization-owned | Extensión de configuración | Enrutamiento determinista por tipo y criterio. |
| `cf_documentrecord` | Documento del expediente | User/Team-owned | Condicional | Metadatos y referencia al contenido documental. |
| `cf_licensedetails` | Datos de licencia | User/Team-owned | Especialización | Datos propios del escenario inicial. |
| `cf_automationoperation` | Operación automatizada | Organization-owned | Condicional | Reserva y seguimiento de operaciones asíncronas. |

**MVP mínimo:** `cf_requesttype`, `cf_request` y tablas estándar `contact`, `systemuser`, `team` y, si procede, `account`. Para una demo de asignación, tramitación y resolución con historial fiable, se incorporarán las entidades de proceso completo. El modelo objetivo se documenta ahora para evitar decisiones incompatibles en futuras iteraciones, no para crear todas las tablas sin necesidad.

### 10.4 Tabla `cf_requesttype` — Tipo de solicitud

**Responsabilidad:** definir los tipos disponibles y las reglas de configuración simples que determinan la ruta del proceso. No debe convertirse en un motor que interprete procesos arbitrarios.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_requesttypeid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_name` | Text (100) | Sí | Nombre visible, por ejemplo `License`. |
| `cf_code` | Text (50) | Sí | Código estable y único; candidato a alternate key. |
| `cf_description` | Multiple lines of text | No | Descripción funcional. |
| `cf_isactive` | Yes/No | Sí | Controla disponibilidad para nuevas solicitudes. |
| `cf_portalenabled` | Yes/No | Sí | Indica si puede seleccionarse desde Power Pages. |
| `cf_requirestechnicalwork` | Yes/No | Sí | Determina si el proceso crea trabajo técnico. |
| `cf_requiresfinaldecision` | Yes/No | Sí | Determina si se necesita aprobación/rechazo formal. |
| `cf_allowsadditionalinfo` | Yes/No | Sí | Permite peticiones de información adicional. |
| `cf_offlineeligible` | Yes/No | Sí | Marca si el tipo puede participar en trabajo offline. No basta por sí solo para configurar el perfil offline. |
| `cf_defaultpriority` | Choice | Sí | Prioridad por defecto. |
| `cf_defaultofficerteamid` | Lookup → Team | No | Equipo inicial para la asignación administrativa. |
| `cf_defaultapproverteamid` | Lookup → Team | No | Equipo de aprobación, si existe. |
| `cf_sortorder` | Whole Number | No | Orden de presentación. |
| `cf_validfrom` | Date Only | No | Inicio de vigencia. |
| `cf_validto` | Date Only | No | Fin de vigencia. |
| `statecode` / `statuscode` | Standard | Sistema | Estado técnico del registro. |

**Restricciones:** `cf_code` no se reutiliza para otro tipo. `cf_isactive` controla la disponibilidad funcional para nuevas solicitudes; `statecode/statuscode` conserva la semántica técnica del registro. Un tipo inactivo no se elimina si existen solicitudes históricas. Las modificaciones de reglas no cambian retroactivamente expedientes ya creados salvo migración explícita.

### 10.5 Tabla `cf_request` — Solicitud

**Responsabilidad:** representar el expediente y su ciclo de vida global. No debe almacenar en campos genéricos el detalle estructurado de tareas, informes, revisiones o documentos.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_requestid` | Unique Identifier | Sistema | Clave primaria GUID. |
| `cf_requestnumber` | Autonumber / Text | Sí | Referencia legible única. No se utilizará como mecanismo de autorización. |
| `cf_name` | Text (150) | Sí | Asunto breve de la solicitud. |
| `cf_requesttypeid` | Lookup → `cf_requesttype` | Sí | Tipo que gobierna el proceso. |
| `cf_applicantcontactid` | Lookup → Contact | Sí para solicitudes externas | Identidad de la persona solicitante. |
| `cf_applicantaccountid` | Lookup → Account | No | Organización asociada, si el escenario lo requiere. |
| `cf_description` | Multiple lines of text | Sí | Descripción inicial aportada por la persona solicitante. |
| `cf_requeststatus` | Global Choice | Sí | Estado funcional actual. |
| `cf_priority` | Choice | Sí | Prioridad funcional. |
| `cf_sourcechannel` | Choice | Sí | Portal, back-office, integración u otro canal autorizado. |
| `cf_routingkey` | Text (100) | No | Criterio simple para reglas de asignación, por ejemplo una zona o unidad. |
| `cf_receivedon` | Date and Time | Sí | Fecha de recepción en el sistema. |
| `cf_submittedon` | Date and Time | Condicional | Se completa al enviar por primera vez. |
| `cf_laststatuschangedon` | Date and Time | Sí | Último cambio de estado funcional. |
| `cf_resolvedon` | Date and Time | No | Fecha de la resolución vigente. |
| `cf_closedon` | Date and Time | No | Fecha de cierre. |
| `cf_externalreference` | Text (100) | No | Referencia externa opcional de otro sistema. |
| `ownerid` | Owner (User/Team) | Sí | Propietario operativo y base de seguridad interna. |
| `createdon`, `createdby`, `modifiedon`, `modifiedby` | Standard | Sistema | Auditoría técnica de Dataverse. |
| `statecode`, `statuscode` | Standard | Sistema | Estado técnico del registro, separado del estado de negocio. |

**Reglas de diseño:**
- `cf_requestnumber` se genera en Dataverse y es único. Si se muestra en el portal, no se considera un secreto.
- `cf_applicantcontactid` identifica al solicitante; no debe sustituirse por `ownerid`.
- `ownerid` identifica al propietario interno (usuario o equipo), no al solicitante externo.
- `cf_resolution` conserva el histórico completo; `cf_iscurrent` identifica la resolución vigente y su unicidad debe protegerse en servidor.
- La referencia externa solo se utilizará como alternate key si existe una garantía de unicidad en su sistema de origen.

### 10.6 Tabla `cf_assignment` — Asignación e historial

**Responsabilidad:** registrar quién recibió una responsabilidad, cuándo, por qué y cuándo terminó. Permite conservar asignaciones anteriores en lugar de sobrescribir el responsable sin historial.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_assignmentid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requestid` | Lookup → Request | Sí | Solicitud relacionada. |
| `cf_workitemid` | Lookup → Work Item | No | Se informa cuando la asignación corresponde a una tarea técnica. Nulo para asignación administrativa de solicitud. |
| `cf_assignmentrole` | Choice | Sí | Officer, Technician, Approver u otro rol aprobado. |
| `cf_assigneeuserid` | Lookup → System User | Condicional | Usuario asignado. |
| `cf_assigneeteamid` | Lookup → Team | Condicional | Equipo asignado. |
| `cf_assignedbyuserid` | Lookup → System User | Sí | Usuario que realizó la asignación; puede ser una identidad de sistema autorizada. |
| `cf_assignedon` | Date and Time | Sí | Fecha de asignación. |
| `cf_endedon` | Date and Time | No | Fecha en que la asignación dejó de estar activa. |
| `cf_assignmentstatus` | Choice | Sí | Active, Completed, Superseded, Cancelled. |
| `cf_reason` | Multiple lines of text | No | Motivo de asignación o reasignación. |
| `cf_assignmentkey` | Text (200) | No | Clave idempotente para una asignación generada por automatización. |
| `cf_sequence` | Whole Number | Sí | Secuencia de asignación dentro del expediente o tarea. |

**Restricciones:** exactamente uno de `cf_assigneeuserid` o `cf_assigneeteamid` debe estar informado. Solo debe existir una asignación activa por ámbito y rol. Si esta unicidad debe resistir ejecuciones concurrentes, se implementará una clave/operación server-side atómica; no se confiará únicamente en una comprobación previa del flujo.

### 10.7 Tabla `cf_workitem` — Trabajo técnico

**Responsabilidad:** unidad de trabajo que puede asignarse, ejecutarse, devolverse y completarse de forma independiente de la solicitud global. Una solicitud puede tener cero, una o varias tareas técnicas.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_workitemid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requestid` | Lookup → Request | Sí | Solicitud padre. |
| `cf_name` | Text (150) | Sí | Título de la tarea. |
| `cf_workitemtype` | Choice | Sí | Tipo de trabajo definido por el proceso. |
| `cf_description` | Multiple lines of text | No | Instrucciones y alcance de la tarea. |
| `cf_workitemstatus` | Choice | Sí | Pending, Assigned, In Progress, Submitted, Returned, Accepted, Cancelled. |
| `cf_priority` | Choice | Sí | Prioridad de ejecución. |
| `ownerid` | Owner (User/Team) | Sí cuando se asigna | Técnico o equipo responsable actual. |
| `cf_assignedon` | Date and Time | No | Momento de asignación. |
| `cf_startedon` | Date and Time | No | Inicio efectivo del trabajo. |
| `cf_dueon` | Date and Time | No | Fecha objetivo, si existe. |
| `cf_submittedon` | Date and Time | No | Último envío a revisión. |
| `cf_completedon` | Date and Time | No | Fecha de aceptación/cierre técnico. |
| `cf_offlineeligible` | Yes/No | Sí | Indica si la tarea puede descargarse en el perfil offline. |
| `cf_sequence` | Whole Number | Sí | Orden de la tarea dentro de la solicitud. |
| `cf_requiresreview` | Yes/No | Sí | Determina si necesita revisión antes de continuar. |

**Reglas:** una tarea no puede iniciar sin responsable activo. `Submitted` requiere al menos un informe enviado. `Accepted` requiere una revisión aceptada si `cf_requiresreview` está activo.

### 10.8 Tabla `cf_workreport` — Informe técnico versionado

**Responsabilidad:** conservar el resultado de cada ejecución o corrección del trabajo técnico.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_workreportid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_workitemid` | Lookup → Work Item | Sí | Tarea a la que pertenece. |
| `cf_versionnumber` | Whole Number | Sí | Número de versión creciente por tarea. |
| `cf_reportstatus` | Choice | Sí | Draft, Submitted, Accepted, Superseded. |
| `cf_result` | Choice | Sí al enviar | Resultado: Positive, Negative, Conditional, Inconclusive u opciones del dominio. |
| `cf_summary` | Text (250) | Sí al enviar | Resumen ejecutivo del resultado. |
| `cf_findings` | Multiple lines of text | Sí al enviar | Observaciones y comprobaciones realizadas. |
| `cf_recommendation` | Multiple lines of text | No | Recomendación técnica, si procede. |
| `cf_authoruserid` | Lookup → System User | Sí | Técnico que presenta el informe. |
| `cf_submittedon` | Date and Time | No | Fecha de envío a revisión. |
| `cf_supersedesreportid` | Lookup → Work Report | No | Informe anterior que esta versión sustituye. |
| `cf_clientoperationid` | Text (100) | No | Identificador generado por cliente para deduplicar una subida offline, si se necesita. |

**Reglas:** no actualizar un informe enviado para cambiar su contenido. Una corrección crea una nueva versión y enlaza la versión anterior. La secuencia de versiones debe ser única por `Work Item`.

### 10.9 Tabla `cf_review` — Revisión del trabajo

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_reviewid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_workreportid` | Lookup → Work Report | Sí | Informe revisado. |
| `cf_reviewdecision` | Choice | Sí | Accepted o Returned for Correction. |
| `cf_revieweruserid` | Lookup → System User | Sí | Funcionario que revisa. |
| `cf_comments` | Multiple lines of text | Sí | Comentarios de revisión. |
| `cf_returnreason` | Multiple lines of text | Condicional | Obligatorio cuando se devuelve. |
| `cf_reviewedon` | Date and Time | Sí | Fecha de revisión. |

Una revisión es un evento histórico. Si se revisa una nueva versión del informe, se crea una nueva fila de revisión.

### 10.10 Tabla `cf_resolution` — Resolución administrativa

**Responsabilidad:** representar la decisión final de negocio. Se mantiene separada de `cf_request` para conservar decisiones anteriores y sus justificaciones.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_resolutionid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requestid` | Lookup → Request | Sí | Solicitud resuelta. |
| `cf_decision` | Choice | Sí | Approved, Rejected u otra decisión validada. |
| `cf_reason` | Multiple lines of text | Sí | Justificación interna de la decisión. |
| `cf_publicmessage` | Multiple lines of text | Sí cuando se publica | Texto autorizado para la persona solicitante. |
| `cf_internalnotes` | Multiple lines of text | No | Observaciones internas no visibles en el portal. |
| `cf_decidedbyuserid` | Lookup → System User | Sí | Aprobador que registra la decisión. |
| `cf_decidedon` | Date and Time | Sí | Fecha efectiva de la decisión. |
| `cf_effectivefrom` | Date Only | No | Fecha de efecto, si aplica al dominio. |
| `cf_effectiveto` | Date Only | No | Fecha final, si aplica. |
| `cf_versionnumber` | Whole Number | Sí | Versión de resolución dentro de la solicitud. |
| `cf_iscurrent` | Yes/No | Sí | Indica si es la resolución vigente. |
| `cf_supersedesresolutionid` | Lookup → Resolution | No | Resolución anterior que sustituye. |

Solo una resolución estará marcada como vigente por solicitud. La revocación o rectificación deberá ser una operación autorizada y dejar trazabilidad.

### 10.11 Tabla `cf_statushistory` — Historial de estados

**Responsabilidad:** conservar cada transición funcional de la solicitud como un evento de solo lectura para los perfiles ordinarios.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_statushistoryid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requestid` | Lookup → Request | Sí | Solicitud afectada. |
| `cf_fromstatus` | Choice | No | Estado anterior; vacío para el primer evento. |
| `cf_tostatus` | Choice | Sí | Nuevo estado. |
| `cf_action` | Text (100) o Choice | Sí | Acción de negocio que originó el cambio. |
| `cf_reason` | Multiple lines of text | No | Motivo o contexto. |
| `cf_actoruserid` | Lookup → System User | Condicional | Actor interno. |
| `cf_actorcontactid` | Lookup → Contact | Condicional | Actor externo. |
| `cf_actorchannel` | Choice | Sí | Portal, Model-driven, Canvas, Flow, Integration. |
| `cf_changedon` | Date and Time | Sí | Fecha de la transición. |
| `cf_correlationid` | Text (100) | No | Correlación con flujo o integración. |
| `cf_operationkey` | Text (200) | No | Clave idempotente de la transición. |
| `cf_sequence` | Whole Number | Sí | Orden dentro del expediente. |

Solo uno de `cf_actoruserid` o `cf_actorcontactid` debería estar informado para una acción humana. Para acciones del sistema se utilizará una identidad técnica y `cf_actorchannel` identificará el origen.

### 10.12 Tabla `cf_informationrequest` — Petición de información adicional

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_informationrequestid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requestid` | Lookup → Request | Sí | Expediente relacionado. |
| `cf_question` | Multiple lines of text | Sí | Información concreta que se solicita. |
| `cf_reason` | Multiple lines of text | Sí | Motivo de la petición. |
| `cf_publicinstruction` | Multiple lines of text | No | Instrucciones visibles para el solicitante. |
| `cf_requestedbyuserid` | Lookup → System User | Sí | Funcionario solicitante. |
| `cf_requestedon` | Date and Time | Sí | Fecha de apertura. |
| `cf_dueon` | Date and Time | No | Fecha límite, si existe. |
| `cf_informationstatus` | Choice | Sí | Open, Responded, Cancelled, Expired. |
| `cf_closedon` | Date and Time | No | Fecha de cierre de la petición. |

### 10.13 Tabla `cf_informationresponse` — Respuesta a petición

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_informationresponseid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_informationrequestid` | Lookup → Information Request | Sí | Petición a la que responde. |
| `cf_respondercontactid` | Lookup → Contact | Sí para respuesta externa | Contacto autenticado que responde. |
| `cf_response` | Multiple lines of text | Sí | Respuesta aportada. |
| `cf_submittedon` | Date and Time | Sí | Fecha de envío. |
| `cf_submissionchannel` | Choice | Sí | Portal u otro canal autorizado. |

### 10.14 Tabla `cf_communicationlog` — Registro de comunicaciones

**Responsabilidad:** auditar los intentos de notificación y evitar duplicidades de negocio. No garantiza por sí sola entrega exactamente una vez por parte del proveedor de correo.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_communicationlogid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requestid` | Lookup → Request | Sí | Expediente relacionado. |
| `cf_eventtype` | Choice | Sí | Submitted, Assigned, InformationRequested, Resolved, Closed, etc. |
| `cf_channel` | Choice | Sí | Email, Portal Notification u otro canal aprobado. |
| `cf_recipientcontactid` | Lookup → Contact | No | Destinatario vinculado. |
| `cf_recipientemail` | Email / Text | Sí | Dirección usada en el envío; snapshot de auditoría. |
| `cf_templatecode` | Text (100) | Sí | Identificador estable de la plantilla. |
| `cf_idempotencykey` | Text (200) | Sí | Clave única por evento y versión de decisión. Alternate key recomendado. |
| `cf_deliverystatus` | Choice | Sí | Pending, Processing, Sent, Failed, Suppressed. |
| `cf_attemptcount` | Whole Number | Sí | Número de intentos. |
| `cf_lastattempton` | Date and Time | No | Último intento. |
| `cf_senton` | Date and Time | No | Fecha de envío aceptado por el proveedor. |
| `cf_externalmessageid` | Text (200) | No | Identificador del proveedor. |
| `cf_errorcategory` | Choice | No | Transient, Functional, Authorization, Contract, Unknown. |
| `cf_errordetail` | Multiple lines of text | No | Detalle saneado, sin tokens ni secretos. |
| `cf_correlationid` | Text (100) | No | Correlación con ejecución de flujo. |

### 10.15 Tabla `cf_assignmentrule` — Reglas de asignación

**Responsabilidad:** soportar enrutamiento sencillo y determinista. No implementa balanceo avanzado ni disponibilidad en tiempo real.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_assignmentruleid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requesttypeid` | Lookup → Request Type | Sí | Tipo al que aplica. |
| `cf_assignmentrole` | Choice | Sí | Officer, Technician o Approver. |
| `cf_routingkey` | Text (100) | No | Criterio de selección. |
| `cf_targetuserid` | Lookup → System User | Condicional | Usuario destino. |
| `cf_targetteamid` | Lookup → Team | Condicional | Equipo destino. |
| `cf_sortorder` | Whole Number | Sí | Prioridad de evaluación. |
| `cf_isactive` | Yes/No | Sí | Regla activa. |
| `cf_validfrom` | Date Only | No | Inicio de vigencia. |
| `cf_validto` | Date Only | No | Fin de vigencia. |
| `cf_description` | Multiple lines of text | No | Justificación de la regla. |

**Resolución de reglas:** primero se evalúan las reglas activas más específicas; después, el equipo por defecto del tipo. Si no existe destino, se deriva a asignación manual. No se implementa round-robin ni cálculo de carga hasta que se solicite.

### 10.16 Tabla `cf_documentrecord` — Documentos del expediente (condicional)

**Responsabilidad:** mantener metadatos y seguridad de documentos. El contenido binario puede residir en una columna File de Dataverse o en SharePoint, según tamaño, retención, costes y requisitos de acceso externo.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_documentrecordid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requestid` | Lookup → Request | Sí | Expediente relacionado. |
| `cf_name` | Text (150) | Sí | Nombre descriptivo. |
| `cf_filename` | Text (260) | Sí | Nombre original del archivo. |
| `cf_documentcategory` | Choice | Sí | Applicant Evidence, Technical Evidence, Resolution, Other. |
| `cf_visibility` | Choice | Sí | Internal o Applicant Visible. |
| `cf_storageprovider` | Choice | Sí | Dataverse File o SharePoint. |
| `cf_file` | File | Condicional | Contenido cuando se almacena en Dataverse. |
| `cf_sharepointreference` | Text / URL controlada | Condicional | Referencia interna al documento en SharePoint. No se expone directamente sin validar permisos. |
| `cf_mimetype` | Text (100) | Sí | Tipo MIME. |
| `cf_sizebytes` | Whole Number | Sí | Tamaño del archivo. |
| `cf_uploadedbycontactid` | Lookup → Contact | Condicional | Persona externa que adjunta. |
| `cf_uploadedbyuserid` | Lookup → System User | Condicional | Usuario interno que adjunta. |
| `cf_uploadedon` | Date and Time | Sí | Fecha de carga. |
| `cf_scanstatus` | Choice | No | Pending, Clean, Rejected, Error, si existe análisis antimalware. |
| `cf_checksum` | Text (128) | No | Hash para integridad/deduplicación si se requiere. |

No se habilitarán descargas públicas por URL compartida sin control de identidad. La visibilidad del documento no puede ser más amplia que la del expediente y su categoría.

### 10.17 Tabla `cf_licensedetails` — Especialización de licencias

Esta tabla representa la extensión de dominio del caso inicial. La relación será 1:1 con `cf_request`, mediante un lookup obligatorio y una alternate key que garantice una única extensión por solicitud.

**Campos base propuestos:**

| Campo lógico | Tipo Dataverse | Estado |
|---|---|---|
| `cf_licensedetailsid` | Unique Identifier | Sistema |
| `cf_requestid` | Lookup → Request | Obligatorio y único |
| `cf_licensetype` | Choice | Pendiente de validar con el formulario real |
| `cf_activitydescription` | Multiple lines of text | Pendiente de validar |
| `cf_activitylocation` | Text / Address fields | Pendiente de validar |
| `cf_requestedvalidfrom` | Date Only | Pendiente de validar |
| `cf_requestedvalidto` | Date Only | Pendiente de validar |
| `cf_specificrequirements` | Multiple lines of text | Pendiente de validar |

Estos campos son una plantilla inicial de diseño, no requisitos normativos confirmados. Antes de crearlos se debe revisar el formulario real, los datos necesarios para la evaluación técnica y los documentos que deben acompañar la solicitud. Si el dominio requiere varias licencias o ubicaciones por expediente, se sustituirá la relación 1:1 por tablas hijas específicas.

### 10.18 Tabla `cf_automationoperation` — Operación automatizada (condicional)

Se incorpora cuando se necesite auditar y deduplicar operaciones asíncronas distintas de las comunicaciones.

| Campo lógico | Tipo Dataverse | Obligatorio | Regla / uso |
|---|---|---:|---|
| `cf_automationoperationid` | Unique Identifier | Sistema | Clave primaria. |
| `cf_requestid` | Lookup → Request | Sí | Solicitud afectada. |
| `cf_operationkey` | Text (200) | Sí | Clave única de la operación. Alternate key recomendado. |
| `cf_operationtype` | Choice | Sí | Assign Officer, Assign Technician, Create Work Item, Notify, etc. |
| `cf_operationstatus` | Choice | Sí | Pending, Claimed, Completed, Failed, Cancelled. |
| `cf_claimedon` | Date and Time | No | Momento de reserva. |
| `cf_completedon` | Date and Time | No | Finalización. |
| `cf_attemptcount` | Whole Number | Sí | Intentos realizados. |
| `cf_lasterrorcategory` | Choice | No | Categoría del último error. |
| `cf_lasterrordetail` | Multiple lines of text | No | Error saneado. |
| `cf_correlationid` | Text (100) | No | Correlación con flujo o integración. |

### 10.19 Relaciones y cardinalidades

| Tabla padre | Tabla hija | Cardinalidad | Regla |
|---|---|---|---|
| `cf_requesttype` | `cf_request` | 1:N | Un tipo clasifica muchas solicitudes. |
| `contact` | `cf_request` | 1:N | Un contacto puede presentar muchas solicitudes. |
| `account` | `cf_request` | 1:N opcional | Una organización puede estar asociada a varias solicitudes. |
| `cf_request` | `cf_assignment` | 1:N | Se conserva el historial de asignaciones. |
| `cf_request` | `cf_workitem` | 1:N | Una solicitud puede generar varias tareas. |
| `cf_workitem` | `cf_assignment` | 1:N opcional | Asignaciones específicas de una tarea. |
| `cf_workitem` | `cf_workreport` | 1:N | Cada envío o corrección crea un informe versionado. |
| `cf_workitem` | `cf_workitemhistory` | 1:N opcional | Historial de estados consultable si se requiere como entidad de negocio. |
| `cf_workreport` | `cf_review` | 1:N | Cada revisión queda registrada. |
| `cf_request` | `cf_resolution` | 1:N | Se conservan decisiones y rectificaciones. |
| `cf_request` | `cf_statushistory` | 1:N | Cada transición crea un evento. |
| `cf_request` | `cf_informationrequest` | 1:N | Puede haber varias peticiones de información. |
| `cf_informationrequest` | `cf_informationresponse` | 1:N | Se conservan respuestas y reenvíos si se permiten. |
| `cf_request` | `cf_communicationlog` | 1:N | Cada evento de comunicación tiene trazabilidad. |
| `cf_requesttype` | `cf_assignmentrule` | 1:N | Cada tipo puede tener varias reglas de asignación. |
| `cf_request` | `cf_documentrecord` | 1:N | Un expediente puede contener varios documentos. |
| `cf_request` | `cf_licensedetails` | 1:1 | Extensión del escenario de licencias. |
| `cf_request` | `cf_automationoperation` | 1:N | Registro de operaciones automatizadas, si se habilita. |

### 10.20 Tablas estándar de Dataverse

| Tabla estándar | Uso en CaseFlow | Consideraciones |
|---|---|---|
| `contact` | Persona solicitante externa. | Se vincula a la identidad autenticada de Power Pages. No equivale al propietario interno. |
| `account` | Organización a la que pertenece la persona o que presenta la solicitud, si aplica. | Opcional; no debe exigirse si el proceso es individual. |
| `systemuser` | Funcionarios, técnicos, aprobadores y usuarios de sistema. | Gestionada por la plataforma; requiere licencia y roles apropiados. |
| `team` | Equipos propietarios o asignados. | Puede utilizarse para ownership, acceso y asignación por unidad. |
| `annotation` / Notes | Notas o adjuntos simples si se selecciona ese patrón. | Evaluar tamaño, seguridad y experiencia del portal antes de usarlo. |
| `activity` | Actividades de seguimiento, si se decide utilizar la funcionalidad estándar. | No crear una tabla custom si la actividad estándar cubre el requisito. |

### 10.21 Choices globales propuestos

Los valores numéricos de los Choices serán asignados por Dataverse y no deben codificarse manualmente en integraciones sin extraer los metadatos de la solución.

**`cf_requeststatus`**

- Draft
- Submitted
- Assigned to Officer
- In Review
- More Information Required
- Assigned to Technician
- In Progress
- Work Completed
- Returned to Technician
- Pending Final Decision
- Approved
- Rejected
- Closed

**`cf_priority`**

- Low
- Normal
- High
- Urgent

**`cf_assignmentrole`**

- Officer
- Technician
- Approver
- Reviewer

**`cf_assignmentstatus`**

- Active
- Completed
- Superseded
- Cancelled

**`cf_workitemstatus`**

- Pending
- Assigned
- In Progress
- Submitted
- Returned
- Accepted
- Cancelled

**`cf_reportstatus`**

- Draft
- Submitted
- Accepted
- Superseded

**`cf_workresult`**

- Positive
- Negative
- Conditional
- Inconclusive

**`cf_reviewdecision`**

- Accepted
- Returned for Correction

**`cf_decision`**

- Approved
- Rejected

**`cf_informationstatus`**

- Open
- Responded
- Cancelled
- Expired

**`cf_deliverystatus`**

- Pending
- Processing
- Sent
- Failed
- Suppressed

**`cf_sourcechannel` / `cf_actorchannel`**

- Power Pages
- Model-driven App
- Canvas App
- Power Automate
- Integration
- Administration

### 10.22 Claves, integridad y concurrencia

- **GUID:** clave primaria técnica de cada registro.
- **Request Number:** referencia de negocio generada por Dataverse; debe ser única, pero no se utilizará para autorizar accesos.
- **Request Type Code:** `cf_code` será único y estable.
- **Idempotency Key:** `cf_idempotencykey` será única por evento de comunicación. Las operaciones de asignación pueden usar `cf_assignmentkey` o `cf_automationoperation.cf_operationkey`.
- **Versiones:** `cf_versionnumber` será única por Work Item o por Request según la entidad.
- **Relación 1:1:** `cf_licensedetails.cf_requestid` debe tener unicidad garantizada.
- **Referencias históricas:** no se borrará un Request Type que esté siendo utilizado por expedientes; se desactivará.
- **Concurrencia:** las operaciones críticas deberán considerar `RowVersion`/concurrencia optimista cuando el SDK o la Web API utilizada lo soporte. No asumir que todos los formularios realizan automáticamente el mismo control.
- **Atomicidad:** si la actualización del estado y la creación del historial deben confirmarse juntas, se implementará una operación server-side transaccional, por ejemplo plugin o Custom API según el caso.
- **Borrado:** no usar cascada de eliminación para historial, resoluciones, informes y comunicaciones. Se prefiere desactivación/archivo y política de retención.
- **Fechas:** persistir Date and Time en UTC cuando representen instantes; usar Date Only para fechas de vigencia sin hora.

### 10.23 Comportamiento de relaciones y cascada

| Relación | Comportamiento recomendado |
|---|---|
| Request Type → Request | Restringir eliminación si existen solicitudes; permitir desactivar el tipo. |
| Contact → Request | Restringir eliminación o anonimizar conforme a política de privacidad; no borrar expedientes automáticamente. |
| Request → Assignment / Status History / Resolution | No cascade delete; conservar trazabilidad. |
| Request → Work Item | No cascade delete; cancelar o archivar tareas según política. |
| Work Item → Work Report / Review | No cascade delete; conservar versiones y revisiones. |
| Request → Communication Log | No cascade delete; conservar evidencia de envío. |
| Request → Document Record | Eliminar o retener según política documental explícita; no exponer automáticamente. |
| Request → License Details | Restrict o cascade controlada solo en datos de prueba; revisar antes de producción. |

### 10.24 Matriz de lectura y escritura por entidad

| Entidad | Solicitante | Funcionario | Técnico | Aprobador | Admin. configuración |
|---|---|---|---|---|---|
| Request | Crear/leer propia; edición limitada | Leer/editar en ámbito | Leer campos necesarios | Leer en ámbito | Sin acceso funcional por defecto |
| Request Type | Leer tipos portal habilitados | Leer | Leer | Leer | Crear/editar |
| Assignment | No | Leer/crear según permisos | Leer su asignación | Leer | No por defecto |
| Work Item | No | Crear/asignar/revisar | Leer/actualizar asignado | Leer | No por defecto |
| Work Report | No | Leer | Crear y enviar el propio | Leer | No por defecto |
| Work Item History | No | Leer en ámbito | Leer tareas propias | Leer en ámbito | Soporte restringido |
| Review | No | Crear/revisar | No modificar | Leer | No |
| Resolution | Leer mensaje público | Según autorización | No | Crear/leer | No |
| Status History | Solo estados públicos proyectados | Leer en ámbito | Leer estados necesarios | Leer en ámbito | Acceso de soporte restringido |
| Information Request | Leer/respond own | Crear/gestionar | No | Leer si procede | No |
| Information Response | Crear/leer propia | Leer | No | Leer si procede | No |
| Communication Log | No | Leer estado resumido según permiso | No | Leer si procede | Soporte restringido |
| Assignment Rule | No | Leer si aplica | No | No | Crear/editar |
| Document Record | Solo documentos visibles propios | Leer/gestionar en ámbito | Adjuntar evidencia técnica autorizada | Leer según permiso | Soporte restringido |

La matriz es funcional. Los privilegios concretos de Dataverse y Power Pages se definirán en la configuración de seguridad y se probarán con identidades distintas.

### 10.25 Historial de estados de Work Item

El historial de la solicitud se conserva en `cf_statushistory`. Para las tareas técnicas, el MVP puede utilizar la auditoría nativa de Dataverse sobre `cf_workitemstatus`, siempre que permita consultar y soportar el nivel de trazabilidad requerido. Si el negocio necesita una línea temporal consultable desde la interfaz, se añadirá una tabla opcional `cf_workitemhistory` con: `cf_workitemid` (Lookup obligatorio), `cf_fromstatus`, `cf_tostatus`, `cf_action`, `cf_actoruserid`, `cf_changedon`, `cf_reason`, `cf_correlationid` y `cf_operationkey`.

No se creará esta tabla por duplicar la auditoría nativa; se incorporará cuando exista un requisito funcional de consulta, reporting o reconstrucción operativa.

### 10.26 Reglas de integridad del modelo

- En `cf_assignment`, exactamente uno de `cf_assigneeuserid` y `cf_assigneeteamid` debe estar informado. Para una asignación de rol `Technician`, `cf_workitemid` debe estar informado; para una asignación administrativa de solicitud, puede quedar vacío.
- En `cf_assignmentrule`, exactamente uno de `cf_targetuserid` y `cf_targetteamid` debe estar informado.
- En `cf_resolution`, solo puede existir una resolución vigente por solicitud (`cf_iscurrent = true`). La actualización de la resolución vigente y la creación de una nueva versión deben protegerse en servidor si pueden ocurrir en concurrencia.
- En `cf_workreport`, la combinación `cf_workitemid + cf_versionnumber` debe ser única.
- En `cf_communicationlog`, `cf_idempotencykey` debe ser única para impedir la creación de dos registros de comunicación para el mismo evento lógico.
- En `cf_informationresponse`, la respuesta debe corresponder a una petición abierta y al Contact autenticado, cuando la respuesta proceda del portal.
- En `cf_documentrecord`, debe existir un expediente padre y la visibilidad debe ser coherente con el tipo de documento y el rol que lo aporta.
- Las reglas que exigen exclusión mutua, atomicidad o unicidad bajo concurrencia se implementarán mediante alternate keys, plugins o Custom APIs según el caso; una comprobación previa en Power Automate no constituye una garantía atómica.

---

## 11. Seguridad e identidad

### 11.1 Separación entre autenticación y autorización

La autenticación confirma quién accede. La autorización determina qué registros y operaciones puede utilizar esa identidad. Un usuario autenticado no obtiene acceso automático a todas las solicitudes.

```mermaid
sequenceDiagram
    autonumber
    actor U as Solicitante
    participant P as Power Pages
    participant IDP as Identity Provider
    participant C as Dataverse Contact
    participant W as Web Roles / Table Permissions
    participant R as Dataverse Request
    U->>P: Accede a Mis solicitudes
    P->>IDP: Autenticación
    IDP-->>P: Identidad autenticada
    P->>C: Resolver Contact vinculado
    P->>W: Evaluar Web Role y permisos de tabla
    W->>R: Consultar filas relacionadas con Contact
    alt Acceso permitido
        R-->>P: Solo solicitudes autorizadas
        P-->>U: Mostrar información pública
    else Acceso denegado
        W-->>P: Denegar
        P-->>U: No mostrar el expediente
    end
```

### 11.2 Seguridad de Power Pages

- La identidad externa deberá estar autenticada mediante el proveedor de identidad configurado para el portal.
- La sesión deberá estar vinculada a un registro `contact` de Dataverse.
- `cf_request.cf_applicantcontactid` será la relación de referencia para el acceso del solicitante.
- Se creará un Web Role específico, por ejemplo `CF External Applicant`.
- Las Table Permissions de `cf_request` utilizarán el alcance por contacto y la relación correcta; no se utilizará acceso global para simplificar una prueba.
- Los permisos de `cf_informationrequest`, `cf_informationresponse`, `cf_documentrecord` y `cf_resolution` se configurarán por relación con el expediente y solo expondrán las columnas y filas necesarias.
- `cf_workitem`, `cf_workreport`, `cf_review`, `cf_assignment`, `cf_statushistory` y `cf_communicationlog` no se expondrán al portal salvo que exista una necesidad aprobada y una proyección pública específica.
- No se confiará en el número de solicitud, el GUID, el parámetro de URL ni el conocimiento de un identificador como prueba de autorización.
- Los permisos de adjuntos y descargas se probarán por separado; un documento no debe ser más accesible que el expediente.

### 11.3 Seguridad interna en Dataverse

Se definirán Security Roles y equipos de propietario según la estructura organizativa real. Como mínimo:

| Rol propuesto | Privilegios principales | Restricciones |
|---|---|---|
| `CF Request Officer` | Leer/actualizar solicitudes en ámbito; crear peticiones de información; crear tareas y asignaciones si está autorizado. | No aprobar por defecto. |
| `CF Technician` | Leer tareas asignadas; actualizar estado de trabajo; crear informes propios. | No editar identidad del solicitante ni decisión final. |
| `CF Reviewer` | Leer informes y crear revisiones; devolver trabajo. | No cambiar la resolución final salvo permiso adicional. |
| `CF Approver` | Leer expediente y evidencia; crear resolución. | Solo en ámbito autorizado y con segregación definida. |
| `CF Configuration Admin` | Mantener tipos y reglas de asignación. | Sin autoridad de negocio implícita. |
| `CF Integration User` | Privilegios mínimos para los flujos e integraciones que ejecute. | Sin administración global del entorno. |
| `CF Support Read Only` | Consultar datos técnicos necesarios para soporte. | Sin cambios de negocio. |

### 11.4 Ownership y asignación

- `cf_request.ownerid` representa el propietario operativo actual (usuario o equipo).
- `cf_workitem.ownerid` representa el técnico o equipo responsable de la tarea.
- `cf_assignment` conserva el historial de asignaciones y reasignaciones.
- `cf_applicantcontactid` representa al solicitante externo; no debe confundirse con `ownerid`.
- La pertenencia a un equipo y los privilegios de seguridad determinan el acceso efectivo; no basta con filtrar galerías o vistas.

### 11.5 Pruebas de seguridad con dos identidades

```mermaid
flowchart LR
    A[Contact A autenticado] --> RA[Request A]
    B[Contact B autenticado] --> RB[Request B]
    A -. acceso denegado .-> RB
    B -. acceso denegado .-> RA
    OFFICER[Funcionario autorizado] --> RA
    OFFICER --> RB
```

| Caso | Resultado esperado |
|---|---|
| Contact A consulta Request A | Permitido. |
| Contact A consulta Request B desde la lista | No aparece. |
| Contact A modifica el GUID de la URL para abrir Request B | Denegado. |
| Contact A consulta Request B mediante Web API | Denegado. |
| Contact A intenta editar o adjuntar a Request B | Denegado. |
| Usuario sin sesión consulta un expediente privado | Denegado. |
| Técnico intenta consultar una tarea no asignada | Denegado salvo permiso de equipo explícito. |
| Funcionario sin rol de aprobación intenta aprobar | Denegado por control efectivo, no solo por ocultación de botón. |
| Administrador de configuración intenta aprobar | Denegado por defecto. |

### 11.6 Amenazas y controles

| Riesgo | Ejemplo | Control |
|---|---|---|
| IDOR / acceso cruzado | Manipulación del identificador en URL o API. | Table Permissions por contacto y pruebas negativas. |
| Escalada de privilegios | Permiso global en la tabla de solicitudes. | Privilegios mínimos, revisión de Web Roles y pruebas con identidades distintas. |
| Exposición documental | URL compartida accesible sin sesión. | Repositorio protegido y validación de descarga. |
| Cambio no autorizado de estado | API o flujo que acepta `Approved` sin comprobar rol. | Validación server-side y operación de decisión controlada. |
| Acceso offline excesivo | Descargar expedientes de toda una unidad al dispositivo. | Perfil offline mínimo, gestión del dispositivo y pruebas. |
| Cuenta de automatización privilegiada | Flow ejecutado con administrador global. | Cuenta técnica limitada y conexión dedicada. |
| Exposición a agente IA | Datos personales copiados a prompts o logs. | Datos sintéticos, redacción y control de permisos MCP. |

---

## 12. Automatizaciones, eventos y fiabilidad

### 12.1 Principio de orquestación

Power Automate coordinará operaciones asíncronas: asignaciones, notificaciones, avisos y procesos de seguimiento. No será el único mecanismo para proteger invariantes críticas que deban cumplirse en cualquier canal o llamada API.

Las reglas que puedan impedir una operación inválida antes de persistirla se implementarán mediante capacidades nativas adecuadas o lógica server-side, por ejemplo plugin síncrono o Custom API. La decisión dependerá de atomicidad, complejidad, rendimiento y mantenimiento.

### 12.2 Flujo `CF_RequestSubmitted`

**Disparador:** cambio relevante de `cf_request` hacia `Submitted`.

**Responsabilidades:**
1. Confirmar que el estado y los datos mínimos son correctos.
2. Determinar la regla de asignación aplicable.
3. Crear una asignación administrativa y actualizar `ownerid` cuando proceda.
4. Registrar el evento y la correlación.
5. Generar la comunicación de confirmación o asignación si está habilitada.
6. Registrar errores y permitir recuperación controlada.

```mermaid
flowchart TD
    TRIGGER[Dataverse trigger: Request changed] --> FILTER{¿Estado Submitted?}
    FILTER -->|No| END[Finalizar sin acción]
    FILTER -->|Sí| VALIDATE[Validar tipo, solicitante y datos]
    VALIDATE --> RULE[Resolver regla de asignación]
    RULE --> FOUND{¿Destino válido?}
    FOUND -->|No| MANUAL[Marcar pendiente de asignación manual]
    FOUND -->|Sí| CLAIM[Crear / reclamar operación idempotente]
    CLAIM --> DUP{¿Operación ya procesada?}
    DUP -->|Sí| END
    DUP -->|No| ASSIGN[Crear Assignment y actualizar owner]
    ASSIGN --> COMM[Crear comunicación de asignación]
    COMM --> SEND[Enviar aviso si está habilitado]
    SEND --> RESULT{¿Envío correcto?}
    RESULT -->|Sí| SUCCESS[Marcar comunicación Sent]
    RESULT -->|No| FAILURE[Marcar Failed y registrar causa]
    FAILURE --> RECOVERY[Reintento o soporte controlado]
    MANUAL --> END
    SUCCESS --> END
```

### 12.3 Flujo `CF_WorkCompleted`

**Disparador:** un Work Item pasa a `Submitted` o la solicitud pasa a `Work Completed` después de que se haya registrado un informe válido.

**Responsabilidades:**
- Comprobar que existe un informe enviado.
- Notificar al funcionario revisor.
- Registrar la fecha de envío y la relación con el informe.
- No aceptar el cambio si falta el informe mínimo; esa validación debe estar protegida en servidor si puede llegar desde distintos canales.

### 12.4 Flujo `CF_RequestResolved`

**Disparador:** se crea una resolución o la solicitud cambia a `Approved` o `Rejected` después de una decisión autorizada.

**Responsabilidades:**
- Leer la resolución vigente y su versión.
- Generar una clave idempotente estable, por ejemplo `RequestId + DecisionVersion + Channel`.
- Crear o reclamar la operación de comunicación.
- Enviar el aviso por el canal configurado.
- Registrar éxito, error y referencia del proveedor.
- Permitir reintentos sin volver a crear la resolución.

### 12.5 Idempotencia y concurrencia

Una secuencia simple de `consultar si existe → enviar → registrar` puede producir duplicados si dos ejecuciones ocurren simultáneamente. El diseño deberá reservar la operación mediante una clave única en Dataverse antes de ejecutar el efecto externo.

| Mecanismo | Aporta | No garantiza por sí solo |
|---|---|---|
| Trigger filters | Evita ejecuciones irrelevantes. | No evita carreras entre ejecuciones distintas. |
| Concurrency control | Limita paralelismo dentro del flujo. | No deduplica rutas distintas o flujos diferentes. |
| Alternate key | Impone unicidad de la fila de operación. | No convierte el envío de correo en una transacción distribuida. |
| Reintentos | Recuperan errores transitorios. | Pueden duplicar efectos si la operación no es idempotente. |
| Communication Log | Permite auditoría y reconciliación. | No garantiza que el destinatario haya leído el mensaje. |

El correo electrónico no ofrece una garantía general de entrega exactamente una vez. La solución debe registrar lo que el proveedor confirma y permitir reconciliación operativa.

### 12.6 Manejo de errores

```mermaid
flowchart TB
    A[Trigger] --> T[Scope TRY]
    T --> OK{¿Ejecución correcta?}
    OK -->|Sí| FIN[Scope FINALLY]
    OK -->|No / timeout| C[Scope CATCH]
    C --> CLASSIFY[Clasificar error]
    CLASSIFY --> LOG[Registrar Request ID, Run ID y causa]
    LOG --> RECOVER{¿Reintentable?}
    RECOVER -->|Sí| RETRY[Reintento controlado]
    RECOVER -->|No| SUPPORT[Derivar a soporte]
    RETRY --> FIN
    SUPPORT --> FIN
```

Categorías mínimas:

- **Transitorio:** timeout o indisponibilidad temporal del proveedor; reintentar si la operación es segura.
- **Funcional:** faltan datos o documentos; no repetir indefinidamente.
- **Autorización:** la conexión perdió permisos; corregir identidad o privilegios.
- **Contrato:** un sistema externo cambió el esquema; detener la operación y revisar el contrato.
- **Desconocido:** conservar contexto saneado y derivar a soporte.

### 12.7 Cuándo utilizar plugin o Custom API

| Necesidad | Candidato | Justificación |
|---|---|---|
| Impedir una transición inválida desde cualquier canal | Plugin síncrono o Custom API | Validación server-side y consistencia. |
| Validar campos en un formulario | Validación de UI / Business Rule | Mejora la experiencia; no sustituye seguridad. |
| Notificar a un responsable | Power Automate | Efecto secundario asíncrono y observable. |
| Enviar comunicación externa | Power Automate / servicio autorizado | Permite reintentos y registro de resultados. |
| Ejecutar una operación de dominio compleja desde varios clientes | Custom API + plugin, si procede | Contrato estable compartido. |
| Ejecutar integración lenta | Proceso asíncrono | Evita bloquear la operación del usuario. |

### 12.8 Observabilidad

Cada ejecución relevante deberá poder correlacionarse mediante:

- GUID de la solicitud.
- GUID de la asignación o tarea cuando aplique.
- Identificador de ejecución del flujo.
- Clave idempotente.
- Fecha y hora.
- Categoría del error.
- Número de intentos.
- Estado final y siguiente acción operativa.

Los logs no almacenarán contraseñas, tokens, secretos ni contenido personal innecesario. La retención y el acceso a los registros deberán alinearse con las políticas de privacidad y auditoría.

---

## 13. Trabajo móvil y modo offline

### 13.1 Objetivo

Permitir que un técnico consulte las tareas descargadas y registre resultados en condiciones de conectividad intermitente. Offline no significa que toda la aplicación, todos los expedientes o todas las acciones estén disponibles sin red.

### 13.2 Flujo operativo

```mermaid
sequenceDiagram
    autonumber
    participant DV as Dataverse
    participant APP as Canvas App
    participant LOCAL as Almacenamiento offline gestionado
    actor T as Técnico
    DV-->>APP: Descargar tareas y datos autorizados
    APP->>LOCAL: Preparar datos para trabajo offline
    T->>APP: Abrir tarea sin conexión
    APP->>LOCAL: Leer asignación y datos disponibles
    T->>APP: Registrar observaciones y resultado
    APP->>LOCAL: Guardar cambios locales
    APP-->>T: Mostrar pendiente de sincronización
    Note over T,APP: La conexión puede no estar disponible
    APP->>DV: Sincronizar al recuperar conectividad
    alt Sincronización correcta
        DV-->>APP: Confirmar cambios
        APP-->>T: Estado sincronizado
    else Conflicto o rechazo
        DV-->>APP: Detalle del conflicto
        APP-->>T: Mostrar incidencia y acción requerida
    end
```

### 13.3 Estrategia recomendada

- Evaluar primero la capacidad mobile offline-first de Canvas Apps con Dataverse.
- Definir un perfil offline con las tablas, relaciones y filas estrictamente necesarias.
- Descargar solo tareas asignadas y datos de solicitud requeridos para su ejecución.
- No descargar expedientes completos de una unidad si el técnico solo necesita un subconjunto.
- Identificar las operaciones que pueden realizarse offline y las que requieren conexión.
- Mostrar claramente el estado local, pendiente, sincronizado o con error.
- Utilizar identificadores de operación del cliente para evitar duplicar informes cuando una subida se reintente.
- No asumir que adjuntos, relaciones complejas o todas las operaciones están disponibles offline sin comprobar la documentación y el comportamiento de la versión desplegada.

### 13.4 Máquina de estados conceptual de sincronización

```mermaid
stateDiagram-v2
    [*] --> Ready
    Ready --> LocallyChanged: Save offline
    LocallyChanged --> Syncing: Connectivity available
    Syncing --> Synced: Server confirms
    Syncing --> Conflict: Version conflict
    Syncing --> Failed: Recoverable failure
    Failed --> Syncing: Retry safely
    Conflict --> LocallyChanged: Resolve and save
    Synced --> Ready
```

Estos estados son un modelo conceptual de la experiencia y soporte. No se presentan como nombres literales de una API o del control nativo de offline.

### 13.5 Decisiones y pruebas necesarias

| Decisión | Pregunta | Consecuencia |
|---|---|---|
| Perfil offline | ¿Qué tareas, relaciones y documentos se descargan? | Tamaño, velocidad y exposición de datos. |
| Preparación | ¿Debe conectarse el dispositivo antes de salir? | Disponibilidad real del formulario. |
| Conflictos | ¿Qué pasa si el funcionario modifica la solicitud mientras el técnico está offline? | Resolución de versiones y autoridad de datos. |
| Datos sensibles | ¿Qué información puede permanecer en el dispositivo? | Retención, cifrado, MDM y privacidad. |
| Reintentos | ¿Cómo se evita crear dos informes tras reconexión? | Claves de operación e idempotencia. |
| UX | ¿Cómo se distingue guardado local de sincronización confirmada? | Confianza y soporte. |
| Pruebas | ¿Qué ocurre en modo avión, al cerrar la app y al recuperar cobertura? | Riesgo de pérdida de información. |

### 13.6 Condición para excluir offline del MVP

Si no se han definido los dispositivos, el volumen de datos, el perfil de seguridad y las operaciones necesarias, offline se mantendrá como extensión documentada. No se considerará implementado por el mero hecho de que Canvas App pueda abrirse en un dispositivo móvil.

---

## 14. Experiencia de usuario por canal

### 14.1 Power Pages — Portal externo

**Páginas objetivo:**
- Inicio y autenticación.
- Nueva solicitud.
- Mis solicitudes.
- Detalle y seguimiento de solicitud.
- Responder petición de información.
- Documentos aportados, si está habilitado.
- Resolución y resultado público.

**Comportamiento esperado:**
- Mostrar únicamente tipos activos habilitados para el portal.
- Validar campos obligatorios antes del envío.
- Mostrar errores comprensibles sin revelar información interna.
- Mostrar referencia y fecha de envío.
- Presentar estados traducidos a lenguaje comprensible; no exponer códigos internos si no aportan valor.
- Mostrar la resolución pública y no las notas internas.
- Mantener la seguridad al abrir un registro por URL directa.

### 14.2 Model-driven App — Gestión administrativa

**Vistas principales:**
- Solicitudes pendientes de asignación.
- Solicitudes asignadas a mí.
- Solicitudes de mi equipo.
- Solicitudes en revisión.
- Solicitudes pendientes de información.
- Solicitudes pendientes de decisión.
- Solicitudes cerradas.

**Formulario de solicitud:**
- Resumen: referencia, tipo, estado, prioridad y propietario.
- Solicitante: Contact y Account si procede.
- Datos de la solicitud: descripción y campos específicos del tipo.
- Asignaciones: responsable actual e histórico.
- Trabajo técnico: Work Items, informes y revisiones.
- Información adicional: peticiones y respuestas.
- Resolución: decisión vigente e histórico.
- Historial: cambios de estado y comunicaciones resumidas.

Los comandos de transición deberán comprobar el rol y la condición del proceso. No se permitirá que el usuario cambie libremente `cf_requeststatus` a cualquier valor desde un formulario.

### 14.3 Canvas App — Trabajo técnico

**Pantallas principales:**
- Mis tareas.
- Detalle de tarea.
- Contexto mínimo de la solicitud.
- Registro de comprobaciones y observaciones.
- Informe técnico.
- Enviar a revisión.
- Estado de sincronización.

**Comportamiento esperado:**
- Filtrar tareas por usuario/equipo autorizado.
- Mostrar datos necesarios, no el expediente completo por defecto.
- Permitir guardar un borrador de informe.
- Bloquear el envío si faltan datos mínimos.
- Conservar versiones anteriores.
- Distinguir guardado local de envío confirmado.
- Mostrar conflictos y permitir la intervención definida por el proceso.

### 14.4 Administrador de configuración

El catálogo de tipos y reglas se mantendrá preferiblemente desde una sección restringida de la Model-driven App. No se permitirá que un cambio de configuración habilite un tipo de solicitud con datos o permisos no revisados.

---

## 15. Requisitos no funcionales

### 15.1 Seguridad y privacidad

- Privilegios mínimos por perfil.
- Acceso externo limitado por relación con Contact.
- Separación entre datos públicos e internos.
- Control de acceso a documentos y datos offline.
- Secretos, tokens y credenciales fuera del repositorio y de los prompts.
- Auditoría de acciones relevantes y acceso restringido a los logs.

### 15.2 Usabilidad

- Interfaces centradas en la tarea de cada perfil.
- El solicitante podrá presentar y consultar una solicitud sin conocer el funcionamiento interno de la organización.
- El funcionario identificará rápidamente solicitudes pendientes, responsables y próximos pasos.
- El técnico podrá consultar una tarea y registrar el resultado con una secuencia breve de acciones.
- Los errores deberán explicar qué debe corregirse sin revelar información sensible.

### 15.3 Rendimiento y escalabilidad

- Las vistas internas utilizarán filtros por estado, propietario, equipo y fechas para evitar consultas innecesarias.
- Los formularios no cargarán subgrids o relaciones que no aporten valor a la operación actual.
- Los perfiles offline se limitarán al volumen de datos necesario.
- Los umbrales de rendimiento, volumen y concurrencia se definirán tras conocer el número de usuarios, solicitudes y tareas esperado; no se fijan cifras sin esa información.

### 15.4 Disponibilidad y recuperación

- Los cambios online deberán reflejarse en Dataverse según las garantías de la plataforma.
- Los fallos de automatización deberán quedar identificados y ser recuperables.
- La solución tendrá un procedimiento para revisar ejecuciones fallidas y reintentar operaciones seguras.
- Los cambios de esquema serán compatibles cuando sea posible; las migraciones destructivas requerirán un plan explícito.

### 15.5 Mantenibilidad

- Componentes organizados dentro de soluciones de Power Platform.
- Nombres lógicos y flujos con convenciones consistentes.
- Variables de entorno y Connection References para dependencias por entorno.
- Reglas de negocio, estados, permisos y decisiones documentados.
- Código C# / JavaScript / Power Fx versionado y revisado cuando se utilice.
- Pruebas de regresión para cambios de esquema, seguridad y automatización.

### 15.6 Accesibilidad y localización

- Etiquetas, errores y estados visibles deberán estar preparados para localización.
- Se evitará depender exclusivamente del color para indicar estado o error.
- Se validarán formatos regionales de fecha, hora y número.
- Los instantes se almacenarán con una política temporal consistente y se presentarán en la zona horaria del usuario cuando corresponda.

### 15.7 Gobierno y retención

- La política de conservación, archivo, anonimización y eliminación de datos personales está pendiente de definición.
- No se eliminarán expedientes cerrados como operación ordinaria.
- El acceso a auditoría, historial y comunicación estará restringido.
- Los datos de prueba serán ficticios o anonimizados.

---

## 16. Modularidad y reutilización

### 16.1 Modelo de reutilización

CaseFlow Core contiene el registro común, tipo, solicitante, propietario, estado, asignaciones, trazabilidad y operaciones de comunicación. Cada especialización incorpora únicamente las entidades, reglas y pantallas que pertenecen a su dominio.

```mermaid
flowchart TB
    CORE[CaseFlow Core: Request, Type, Status, Ownership]
    CORE --> LIC[Licencias\nDatos de licencia y evaluación]
    CORE --> HR[Recursos Humanos\nDatos laborales y aprobadores]
    CORE --> IT[Incidencias IT\nPrioridad, diagnóstico y SLA]
    CORE --> PUR[Compras\nImportes, líneas y centros de coste]
    CORE --> FIELD[Inspecciones\nVisitas, cuestionarios y offline]
    LIC --> PORTAL[Power Pages]
    HR --> MDA[Model-driven App]
    IT --> MDA
    PUR --> MDA
    FIELD --> CANVAS[Canvas App]
```

El diagrama representa escenarios posibles, no módulos instalados simultáneamente. Un dominio puede requerir entidades y estados propios e incluso resultar inadecuado reutilizar `cf_request` como entidad principal.

### 16.2 Matriz de adaptabilidad

| Escenario | Elementos reutilizados | Extensiones necesarias | Riesgo específico |
|---|---|---|---|
| Licencias | Request, tipo, solicitante, asignación, revisión y resolución | Datos de licencia, documentación y permisos externos | Exposición de expedientes y requisitos documentales. |
| Recursos Humanos | Request, tipo, estados, responsables y comunicación | Datos laborales, aprobadores y controles de privacidad | Acceso indebido a datos personales. |
| Incidencias IT | Request, asignación, estado y notificación | Severidad, SLA, diagnóstico y resolución técnica | Prioridad y reapertura. |
| Compras | Request, tipo, aprobación y trazabilidad | Importe, centro de coste, líneas y umbrales | Segregación de funciones y aprobaciones. |
| Inspecciones | Identificación del caso y asignación | Visitas, cuestionarios, evidencias y Canvas offline | Conflictos y pérdida de respuestas. |
| Cambio sobre aplicación existente | Método de análisis, pruebas y documentación | Modelo heredado y componente afectado | Regresión y dependencias ocultas. |

### 16.3 Ejemplo: pasar de licencia a solicitud de compra

**Se conserva:** identificación, solicitante, tipo, propietario, estado, historial, comunicación y resolución. **Se añade:** importe, centro de coste y una política de aprobación. Si existen varias líneas de compra, se crea una entidad hija específica `cf_purchaseline`.

No se deben codificar importes, líneas de compra y aprobadores dentro de `cf_description`. La estructura relacional y las reglas de negocio tienen prioridad sobre la falsa universalidad.

### 16.4 Criterio para añadir una tabla o módulo

Crear una entidad específica cuando la información:
- tenga identidad o ciclo de vida propio;
- necesite múltiples registros por solicitud;
- requiera permisos, historial o consultas independientes;
- tenga campos estructurados que se utilicen en reglas o informes;
- no represente el mismo concepto en todos los tipos de solicitud.

No crear una tabla por cada campo ni un motor de metadatos dinámico sin un requisito que lo justifique.

### 16.5 Reutilización entre organizaciones

Un acelerador puede contener convenciones, componentes genéricos, documentación y patrones. La reutilización de activos desarrollados para terceros depende de contratos, propiedad intelectual, confidencialidad, licencias y derechos de uso. No se copiarán datos, conectores, esquemas particulares o componentes de terceros sin autorización. El núcleo reusable deberá permanecer libre de dependencias de un tenant real.

---

## 17. ALM, entornos y despliegues

### 17.1 Topología de referencia

```mermaid
flowchart LR
    GIT[(Repositorio Git)] --> CI[Validación y empaquetado]
    DEV[DEV\nUnmanaged source] --> CI
    CI --> ART[Managed solution artifact]
    ART --> TEST[TEST\nManaged solution]
    TEST --> UAT[UAT\nManaged solution]
    UAT --> PROD[PROD\nManaged solution]
    CFG[Environment Variables\nConnection References] --> TEST
    CFG --> UAT
    CFG --> PROD
    TEST --> GATE1{Pruebas OK}
    UAT --> GATE2{Aprobación}
```

### 17.2 Soluciones

La primera versión utilizará una solución `CaseFlow_Core` para reducir dependencias y complejidad de ALM. Cuando existan ciclos de publicación independientes, se podrá separar en:

- `CaseFlow_Core`: tablas, relaciones, choices, reglas de dominio y roles base.
- `CaseFlow_BackOffice`: Model-driven App, formularios, vistas y comandos.
- `CaseFlow_Automation`: cloud flows y referencias de conexión.
- `CaseFlow_Portal`: Power Pages, páginas, configuración y componentes relacionados.
- `CaseFlow_Mobile`: Canvas App y configuración asociada.

No se fragmentará la solución antes de que exista una razón real de propiedad, calendario de publicación, dependencia o seguridad.

### 17.3 Convenciones

| Elemento | Convención propuesta | Ejemplo |
|---|---|---|
| Publisher prefix | `cf` | `cf_request` |
| Tabla | `cf_<singular>` | `cf_workitem` |
| Campo | `cf_<semanticname>` | `cf_submittedon` |
| Flow | `CF_<EventOrAction>` | `CF_RequestSubmitted` |
| App | `CaseFlow_<Channel>` | `CaseFlow_BackOffice` |
| Environment Variable | `cf_<purpose>` | `cf_portalbaseurl` |
| Connection Reference | `cf_<connector>_<purpose>` | `cf_outlook_notifications` |
| Choice | `cf_<domain>` | `cf_requeststatus` |

Los nombres definitivos deberán comprobarse contra las convenciones del publisher. No se renombrarán componentes publicados sin analizar las dependencias.

### 17.4 Contratos entre entornos

| Elemento | Portable | Revisión al promover |
|---|---|---|
| Tablas, relaciones y Choices | Sí, mediante solución | Prefijos, dependencias y cambios destructivos. |
| Model-driven App / Canvas App | Sí | Roles, conexiones, referencias y publicación. |
| Cloud flows | Sí, dentro de solución | Activación, trigger, conexiones y permisos. |
| Environment Variables | Definición portable | Valor correcto en destino y gestión de secretos. |
| Connection References | Definición portable | Conexión real autorizada en destino. |
| Roles y equipos | Según diseño y administración | Asignación efectiva de usuarios y unidades. |
| Datos de ejemplo | No por defecto | Cargar datos ficticios mediante procedimiento controlado. |
| Power Pages | Depende del tipo de sitio y proceso admitido | Sitio, identidad, permisos, settings y publicación. |

### 17.5 Política de cambios y despliegue

**Antes del despliegue:**
1. Inventariar componentes y dependencias.
2. Revisar cambios de esquema, relaciones y Choices.
3. Verificar roles, Web Roles y Table Permissions.
4. Confirmar Environment Variables y Connection References.
5. Ejecutar pruebas funcionales y negativas.
6. Registrar versión, fecha, entorno y responsable de aprobación.

**Después del despliegue:**
1. Abrir la aplicación y comprobar navegación.
2. Crear y consultar una solicitud de prueba.
3. Ejecutar una transición de estado.
4. Comprobar un flujo y su historial de ejecución.
5. Verificar permisos con identidades distintas.
6. Comprobar la configuración del portal y la sincronización offline si aplica.

Una importación correcta no demuestra que las conexiones, permisos o flujos funcionen. La reversión tampoco debe asumirse como recuperación automática de datos o deshacer cambios de esquema. Los cambios destructivos requieren migración y recuperación planificadas.

### 17.6 Diferencia entre Managed Solution y Managed Environment

Una solución administrada y un entorno administrado son conceptos diferentes. `Managed Solution` describe el empaquetado y la instalación de componentes. `Managed Environment` describe capacidades de gobernanza del entorno. No deben confundirse.

### 17.7 Comprobación operativa de entornos Developer — diciembre de 2026

La documentación de Microsoft anuncia la suspensión desde el **15 de diciembre de 2026** de entornos Developer no administrados y el inicio de su eliminación desde el **15 de enero de 2027**. Antes de desarrollar, revisar en `Power Platform admin center → Manage → Environments` los campos `Type` y `Managed`.

Si un entorno aparece como `Type: Developer` y `Managed: No`, exportar los componentes y evaluar la alternativa de conversión o migración conforme a la documentación y licenciamiento aplicables. No utilizar un entorno productivo como laboratorio.

Referencia: [Microsoft Learn — Important changes coming to Power Platform](https://learn.microsoft.com/en-us/power-platform/important-changes-coming).

---

## 18. Desarrollo asistido con IA y MCP

### 18.1 Alcance de las herramientas

Claude Code, GitHub Copilot CLI y Codex pueden asistir en análisis, generación de artefactos, código, documentación y pruebas. MCP permite conectar un agente con herramientas externas. PAC CLI ofrece operaciones soportadas de Power Platform. Estas herramientas pertenecen al ciclo de desarrollo y **no forman parte del runtime funcional de CaseFlow**.

### 18.2 Arquitectura de herramientas

```mermaid
flowchart TB
    HUMAN[Especificación y aprobación humana] --> AGENT{Agente seleccionado}
    AGENT --> CLAUDE[Claude Code]
    AGENT --> COPILOT[GitHub Copilot CLI]
    AGENT --> CODEX[Codex CLI]
    CLAUDE --> SKILLS[Power Platform Skills]
    COPILOT --> SKILLS
    CLAUDE --> PAC[PAC CLI MCP]
    COPILOT --> PAC
    CODEX --> MCP[Herramientas MCP compatibles]
    SKILLS --> SPECIFIC[MCP / plugins específicos]
    PAC --> ENV[Entorno Power Platform de desarrollo]
    MCP --> ENV
    SPECIFIC --> ENV
    ENV --> VERIFY[Revisión en portal y pruebas reales]
    VERIFY --> HUMAN
```

Las flechas representan rutas posibles, no paridad funcional entre los agentes. La disponibilidad de cada plugin, skill y operación debe comprobarse en la instalación real.

### 18.3 Comparación operativa

| Dimensión | Claude Code | GitHub Copilot CLI | Codex CLI |
|---|---|---|---|
| Plugins específicos oficiales de Power Platform | Documentación explícita para skills/plugins seleccionados | Documentación explícita para skills/plugins seleccionados | No se presume paridad completa con los plugins anteriores |
| Model-driven Apps | Ruta documentada mediante skill/plugin compatible | Ruta documentada mediante skill/plugin compatible | Herramientas de código/MCP; verificar operación concreta |
| Cloud flows | Plugin/skill de Power Automate documentado | Plugin/skill de Power Automate documentado | No asumir mismas operaciones especializadas |
| Power Pages | Plugin/skill documentado | Plugin/skill documentado | Código y MCP genérico; equivalencia específica no confirmada |
| Canvas authoring | Capacidades documentadas en preview según la herramienta | Capacidades documentadas en preview según la herramienta | No asumir paridad de authoring |
| PAC CLI MCP | Registro local documentado | Compatible según configuración y versión | MCP genérico admitido; verificar operación concreta |
| Código, documentación y pruebas | Sí | Sí | Sí |

### 18.4 Herramientas y componentes

- **Power Platform Skills:** instrucciones y flujos especializados para crear o modificar artefactos de Power Platform.
- **PAC CLI MCP:** servidor local que expone operaciones de PAC CLI mediante MCP, sujeto a versión y autenticación.
- **Dataverse MCP:** servidor remoto que puede exponer operaciones de Dataverse cuando está habilitado y autorizado en el entorno.
- **Plugins de Power Automate / Power Pages / Canvas:** pueden instalar y gestionar sus propios MCP o herramientas; registrar PAC MCP no los instala automáticamente.

### 18.5 Comprobaciones locales antes de conectar

Ejemplos de comprobaciones de disponibilidad en PowerShell:

```powershell
node --version
dotnet --version
pac --version
pac auth list
az version
claude --version
```

Los prerrequisitos dependen del servidor y plugin. La documentación de PAC CLI MCP puede exigir una versión concreta de .NET; el plugin de Power Automate puede depender de Node.js y Azure CLI autenticada. Verificar la versión local y la documentación actual antes de ejecutar comandos de instalación.

Para revisar autenticación y entornos:

```powershell
az login --allow-no-subscriptions
pac auth list
```

La autenticación deberá utilizar una cuenta autorizada para el entorno de desarrollo. No incluir tokens ni secretos en prompts, archivos `.env` versionados o logs.

### 18.6 Plugins y skills de Power Platform

Instalar únicamente lo necesario para el trabajo previsto. Para el núcleo inicial, la ruta de Model-driven Apps y Power Automate suele ser suficiente. Power Pages y Canvas se incorporan cuando sus módulos se implementan.

Repositorio de referencia: [Microsoft Power Platform Skills](https://github.com/microsoft/power-platform-skills).

Los nombres de skills y comandos de instalación pueden variar por versión y cliente. No copiar literalmente comandos de Claude Code a Copilot CLI ni asumir que Codex expone las mismas operaciones.

### 18.7 Dos registros MCP distintos

**PAC CLI MCP:** servidor local, normalmente transportado por STDIO, orientado a operaciones documentadas de Power Platform CLI. Puede iniciarse mediante `pac copilot mcp --run` o el mecanismo de registro indicado por la versión instalada.

**Dataverse MCP:** servidor remoto cuya dirección documentada sigue un patrón como `https://{organizacion}.crm.dynamics.com/api/mcp`. Requiere que la capacidad esté habilitada y que la identidad tenga permisos. No se deben deducir herramientas disponibles únicamente a partir de la URL.

Los plugins de Power Automate, Power Pages o Canvas pueden proporcionar sus propios servidores o herramientas. La presencia de PAC CLI MCP no demuestra que esos plugins estén instalados.

### 18.8 Flujo seguro de trabajo de un agente

```mermaid
flowchart TD
    TICKET[Requisito o ticket] --> DISCOVER[Descubrir entorno, tools y permisos]
    DISCOVER --> PLAN[Proponer modelo, cambios y pruebas]
    PLAN --> APPROVE{Aprobación humana}
    APPROVE -->|No| PLAN
    APPROVE -->|Sí| CHANGE[Crear o modificar componentes mínimos]
    CHANGE --> REVIEW[Revisar diff, esquema, roles y conexiones]
    REVIEW --> TEST[Ejecutar pruebas en entorno]
    TEST --> PASS{¿Evidencias satisfactorias?}
    PASS -->|No| FIX[Corregir y volver a probar]
    FIX --> TEST
    PASS -->|Sí| DOC[Documentar versión, límites y resultados]
```

### 18.9 Operaciones que requieren aprobación explícita

- Crear o eliminar tablas y columnas.
- Modificar relaciones, ownership o seguridad.
- Cambiar Web Roles o Table Permissions.
- Activar flujos que envíen comunicaciones reales.
- Modificar conexiones y credenciales.
- Importar soluciones en TEST, UAT o PROD.
- Publicar cambios de Power Pages.
- Eliminar datos o ejecutar migraciones destructivas.

### 18.10 Prompts de trabajo reutilizables

**Prompt A — Discovery sin modificaciones**

```text
Actúa como arquitecto senior de Microsoft Power Platform.
Inspecciona el entorno de desarrollo autorizado y el repositorio de CaseFlow.
No modifiques ni crees componentes.

1. Identifica el entorno, solución, publisher y componentes existentes.
2. Inspecciona tablas, columnas, relaciones, Choices y ownership.
3. Revisa roles, equipos, conexiones y flujos relevantes sin revelar secretos.
4. Compara el estado real con la especificación funcional.
5. Identifica diferencias, riesgos y dependencias.
6. Propón el cambio mínimo y sus pruebas.
7. Distingue claramente lo observado de lo supuesto.
No declares que un componente existe si no has inspeccionado sus metadatos.
```

**Prompt B — Implementación controlada**

```text
Implementa únicamente el alcance aprobado de CaseFlow.
Antes de escribir, presenta un plan breve y enumera los componentes que cambiarás.

- Respeta los nombres lógicos, relaciones y reglas aprobadas.
- No crees tablas o campos adicionales sin justificar su necesidad.
- No alteres datos productivos ni conexiones no autorizadas.
- Aplica seguridad en los datos y operaciones, no solo en la interfaz.
- Mantén los cambios dentro de la solución y el repositorio acordados.
- Ejecuta las pruebas definidas y conserva la evidencia.
- Si una operación requiere un permiso no disponible, detente y explica el bloqueo.
No afirmes que está desplegado o probado si no existe evidencia real.
```

**Prompt C — Revisión independiente**

```text
Revisa CaseFlow como arquitecto técnico independiente.

1. Compara componentes desplegados con los criterios de aceptación.
2. Inspecciona relaciones, ownership, estados, roles y permisos reales.
3. Ejecuta las pruebas disponibles y registra el resultado observable.
4. Para Power Automate, revisa el historial de ejecución y errores sin secretos.
5. Si existe Power Pages, ejecuta pruebas negativas con dos contactos.
6. Revisa idempotencia, concurrencia, errores y recuperación.
7. Describe riesgos, limitaciones, deuda técnica y alcance no implementado.
8. Genera un README que distinga diseñado, creado, desplegado y probado.
No inventes ejecuciones ni declares éxito sin evidencia.
```

### 18.11 Precauciones con IA generativa

- No aceptar invenciones operativas: una explicación no demuestra que se haya llamado a una API.
- No aceptar pruebas simuladas como resultados reales.
- No conceder permisos innecesarios al agente.
- Utilizar datos sintéticos o anonimizados.
- No copiar información confidencial de terceros a prompts.
- Revisar cambios de esquema, permisos y conexiones antes de confirmar.
- No utilizar agentes para saltarse aprobaciones o controles de gobierno.

---

## 19. Pruebas y criterios de aceptación

### 19.1 Estrategia de pruebas

```mermaid
flowchart TB
    E2E[End-to-end: registro → trabajo → decisión → consulta]
    INT[Integración: Dataverse y cloud flows]
    SEC[Seguridad: accesos permitidos y denegados]
    DOMAIN[Reglas: estados, asignaciones y datos obligatorios]
    OFFLINE[Offline: guardado, sincronización y conflictos]
    E2E --> INT
    INT --> SEC
    SEC --> DOMAIN
    DOMAIN --> OFFLINE
```

Los niveles no representan porcentajes ni un orden rígido. Permiten aislar errores de reglas, integración, seguridad y sincronización.

### 19.2 Criterios de aceptación funcionales

| ID | Escenario | Resultado esperado |
|---|---|---|
| CA-01 | Solicitante autenticado abre el portal. | Accede al espacio autorizado. |
| CA-02 | Solicitante crea solicitud de licencia con datos válidos. | Se crea un registro vinculado a su Contact. |
| CA-03 | Solicitante intenta enviar sin campo obligatorio. | El envío se bloquea y se identifica el dato pendiente. |
| CA-04 | Solicitud se envía correctamente. | Pasa a `Submitted`, recibe referencia y fecha. |
| CA-05 | Solicitud se persiste en Dataverse. | El registro y sus relaciones quedan almacenados. |
| CA-06 | Se ejecuta la asignación administrativa. | Se crea Assignment y se actualiza el owner o la bandeja manual. |
| CA-07 | Funcionario abre su bandeja. | Localiza únicamente solicitudes de su ámbito. |
| CA-08 | Funcionario inicia la revisión. | Estado pasa a `In Review` y queda historial. |
| CA-09 | Funcionario solicita información. | Se crea una petición con motivo y estado abierto. |
| CA-10 | Solicitante responde. | Se crea una respuesta vinculada y vuelve a revisión. |
| CA-11 | Funcionario asigna técnico. | Se crea Work Item y Assignment para el técnico. |
| CA-12 | Técnico consulta sus tareas. | Solo ve tareas autorizadas. |
| CA-13 | Técnico inicia tarea. | Se valida asignación activa y se registra fecha. |
| CA-14 | Técnico envía informe. | Se crea Work Report con versión y queda pendiente de revisión. |
| CA-15 | Funcionario acepta informe. | Se registra Review y la solicitud pasa a decisión. |
| CA-16 | Funcionario devuelve informe. | Se registra motivo y la tarea vuelve al técnico. |
| CA-17 | Técnico corrige informe. | Se crea nueva versión y la anterior se conserva. |
| CA-18 | Aprobador registra aprobación. | Se crea Resolution y estado `Approved`. |
| CA-19 | Aprobador registra rechazo. | Se crea Resolution con motivo y estado `Rejected`. |
| CA-20 | Se comunica una resolución. | Se crea Communication Log y se registra resultado del envío. |
| CA-21 | Falla la notificación. | La resolución permanece guardada y la comunicación queda recuperable. |
| CA-22 | Solicitante consulta su expediente. | Visualiza estado y resolución pública autorizada. |
| CA-23 | Contact A intenta consultar Request B. | Acceso denegado por lista, URL y Web API. |
| CA-24 | Usuario sin permiso intenta aprobar. | La operación se rechaza en el nivel efectivo de seguridad. |
| CA-25 | Se produce un trigger duplicado. | No se crea una segunda asignación o comunicación de negocio. |
| CA-26 | Técnico trabaja sin conexión dentro del alcance aprobado. | Los cambios se conservan localmente y quedan pendientes. |
| CA-27 | Técnico recupera conectividad. | Los cambios se sincronizan o se muestra un error/conflicto explícito. |
| CA-28 | Se crea un segundo tipo de solicitud. | Reutiliza el núcleo y añade solo las extensiones necesarias. |
| CA-29 | Se importa la solución en TEST. | Dependencias, conexiones y smoke tests se completan correctamente. |
| CA-30 | Se consulta historial. | Se reconstruyen estados, responsables, informes, revisiones y resolución. |

CA-26 y CA-27 solo se considerarán superados cuando exista una configuración offline real y se hayan probado en un dispositivo compatible. Una simulación visual no es evidencia suficiente.

### 19.3 Pruebas negativas prioritarias

- Intentar enviar una solicitud sin tipo activo.
- Intentar consultar una solicitud de otro contacto.
- Intentar modificar el propietario desde el portal.
- Intentar asignar una tarea sin rol autorizado.
- Intentar iniciar una tarea sin asignación activa.
- Intentar enviar un informe sin campos mínimos.
- Intentar modificar un informe ya enviado.
- Intentar aprobar sin permiso o sin revisión técnica requerida.
- Intentar cerrar sin resolución cuando el tipo la exige.
- Repetir el evento de notificación con la misma clave idempotente.
- Reintentar una operación después de un error externo.
- Sincronizar cambios offline tras una modificación concurrente.

### 19.4 Evidencia mínima

Cada prueba conservará:
- Identificador de requisito y caso de prueba.
- Entorno y versión de solución.
- Identidad/rol utilizado, sin credenciales.
- Datos de prueba ficticios.
- Pasos ejecutados.
- Resultado esperado y resultado real.
- Captura o log relevante.
- Fecha, responsable y defectos encontrados.

### 19.5 Diagnóstico de incidencias

```mermaid
flowchart TD
    BUG[Incidencia reportada] --> REPRO[Reproducir y delimitar impacto]
    REPRO --> TRACE[Correlacionar Request, usuario y ejecución]
    TRACE --> ROOT[Determinar causa raíz]
    ROOT --> FIX[Aplicar cambio mínimo]
    FIX --> REG[Ejecutar regresión y pruebas de permisos]
    REG --> DEP[Desplegar y comprobar]
    DEP --> CLOSE[Documentar resultado y cerrar]
```

---

## 20. Plan de implementación y backlog

### 20.1 Roadmap

```mermaid
flowchart LR
    A[0. Validar requisitos y entorno] --> B[1. Dataverse Core]
    B --> C[2. Model-driven Back-office]
    C --> D[3. Asignación y flujo principal]
    D --> E[4. Pruebas y evidencias]
    E --> F{¿Extensión requerida?}
    F -->|Portal externo| G[5A. Power Pages y seguridad]
    F -->|Trabajo técnico| H[5B. Work Items y Canvas]
    G --> I[6. Resolución y comunicación]
    H --> I
    I --> J{¿Offline necesario?}
    J -->|Sí| K[7. Perfil offline y sincronización]
    J -->|No| L[8. Cierre del alcance]
    K --> L
```

### 20.2 Backlog sugerido

| ID | Entregable | Prioridad | Dependencia | Criterio de aceptación |
|---|---|---|---|---|
| CF-00 | Verificar entorno, permisos y herramientas | Must | Ninguna | Tipo de entorno, acceso y límites conocidos. |
| CF-01 | Crear publisher y solución `CaseFlow_Core` | Must | CF-00 | Solución disponible en DEV. |
| CF-02 | Crear `cf_requesttype` | Must | CF-01 | Catálogo y clave `cf_code` probados. |
| CF-03 | Crear `cf_request` | Must | CF-02 | Campos, relaciones y estados disponibles. |
| CF-04 | Crear roles y equipos base | Must | CF-03 | Acceso interno mínimo configurado. |
| CF-05 | Crear Model-driven App | Must | CF-03 | Vistas y formulario funcionales. |
| CF-06 | Implementar transición inicial | Must | CF-05 | `Submitted` → `Assigned to Officer` → `In Review`. |
| CF-07 | Crear `cf_statushistory` | Should | CF-06 | Transiciones registradas y consultables. |
| CF-08 | Implementar `CF_RequestSubmitted` | Should | CF-06 | Asignación observable y sin duplicados. |
| CF-09 | Crear `cf_assignmentrule` | Should | CF-08 | Regla por tipo/criterio y fallback manual. |
| CF-10 | Implementar Power Pages | Must si hay solicitante externo | CF-03 | Alta y consulta de solicitudes propias. |
| CF-11 | Configurar seguridad del portal | Must si CF-10 | CF-10 | Contact A no accede a Request B. |
| CF-12 | Crear Information Request/Response | Should | CF-10 / CF-05 | Solicitud y respuesta trazables. |
| CF-13 | Crear Work Item y Assignment | Must para tipos técnicos | CF-05 | Técnico recibe tarea asignada. |
| CF-14 | Crear Work Report y Review | Must para tipos técnicos | CF-13 | Informe versionado y revisión. |
| CF-15 | Crear Resolution | Must para tipos con decisión | CF-14 o CF-05 | Aprobación/rechazo autorizado. |
| CF-16 | Crear Communication Log | Should | CF-08 / CF-15 | Notificaciones registradas e idempotentes. |
| CF-17 | Crear Canvas App técnica | Could | CF-13 | Técnico ejecuta trabajo desde móvil. |
| CF-18 | Configurar offline | Could | CF-17 | Perfil y sincronización probados. |
| CF-19 | Documentos del expediente | Could | CF-10 / CF-13 | Adjuntos seguros y visibles según rol. |
| CF-20 | ALM y despliegue a TEST | Should | CF-05–16 | Importación y smoke tests correctos. |
| CF-21 | README, ADR y evidencias | Must | Todos los incrementos | Estado real y límites documentados. |

### 20.3 Orden de construcción recomendado

**Fase 0 — Validación funcional y técnica**
- Confirmar actores, responsabilidades y proceso de licencias.
- Definir los campos obligatorios del formulario.
- Validar estados, reglas de asignación y autoridad de decisión.
- Confirmar identidad externa, adjuntos y alcance offline.
- Revisar tipo y estado del entorno Power Platform.

**Entregable:** especificación aprobada y entorno preparado.

**Fase 1 — Núcleo CaseFlow**
- Crear solución, publisher y tablas `cf_requesttype` y `cf_request`.
- Crear Choices y relaciones.
- Configurar roles y equipos mínimos.
- Crear datos ficticios de prueba.

**Entregable:** núcleo de solicitudes disponible.

**Fase 2 — Back-office**
- Crear Model-driven App.
- Crear vistas de bandeja y formularios.
- Implementar transiciones controladas.
- Añadir historial de estados y asignaciones según el alcance.

**Entregable:** gestión interna funcional.

**Fase 3 — Automatización**
- Implementar asignación inicial.
- Añadir notificaciones relevantes.
- Implementar deduplicación, registro de errores y recuperación.

**Entregable:** automatizaciones verificadas con historial real.

**Fase 4 — Portal externo**
- Crear Power Pages.
- Implementar registro y consulta propia.
- Configurar autenticación, Web Roles y Table Permissions.
- Ejecutar pruebas negativas con dos contactos.

**Entregable:** proceso externo seguro.

**Fase 5 — Trabajo técnico y resolución**
- Crear Work Items, Assignments, Work Reports y Reviews.
- Crear Resolution y Communication Log.
- Completar la ruta de extremo a extremo.

**Entregable:** solicitud tramitada y resuelta.

**Fase 6 — Canvas y offline**
- Construir Canvas App para técnicos.
- Definir perfil offline y sincronización.
- Probar modo avión, reconexión, conflictos y cierre de aplicación.

**Entregable:** trabajo móvil probado.

### 20.4 Estimaciones orientativas para una demo acotada

| Actividad | 90 min | 120 min | 180 min |
|---|---:|---:|---:|
| Entender requisitos y aclarar dudas | 10 | 10 | 15 |
| Revisar entorno y diseñar cambio | 10 | 15 | 20 |
| Construcción principal | 45 | 55 | 85 |
| Automatización indispensable | 10 | 15 | 20 |
| Pruebas | 10 | 15 | 25 |
| README y demostración | 5 | 10 | 15 |
| **Total** | **90** | **120** | **180** |

Estas cifras solo son plausibles si el entorno, acceso, conectores y agentes están preparados y el requisito es pequeño. No son benchmarks ni compromisos. Power Pages, identidad externa, offline o un modelo completo no caben razonablemente en esos tiempos si deben construirse desde cero.

---

## 21. Decisiones pendientes, riesgos y ADR

### 21.1 Decisiones funcionales pendientes

| ID | Decisión | Información necesaria | Impacto |
|---|---|---|---|
| DP-01 | Campos exactos del formulario de licencia | Formulario, normativa y requisitos del proceso | Modelo `cf_licensedetails` y validaciones. |
| DP-02 | Identidad externa | Proveedor de identidad y tipo de usuarios | Configuración de Power Pages y Contact. |
| DP-03 | Asignación de funcionarios | Tipo, zona, unidad, equipo o asignación manual | `cf_assignmentrule` y ownership. |
| DP-04 | Asignación de técnicos | Selección manual o regla simple | Work Item y Assignment. |
| DP-05 | Autoridad de decisión | Quién puede aprobar o rechazar | Roles y segregación de funciones. |
| DP-06 | Solicitud de información | Si el solicitante puede completar o corregir una solicitud enviada | Portal y tablas de información adicional. |
| DP-07 | Resultado técnico | Campos mínimos y catálogo de resultados | `cf_workreport`. |
| DP-08 | Documentación | Tipos, tamaño, formatos, almacenamiento y visibilidad | `cf_documentrecord` y seguridad. |
| DP-09 | Notificaciones | Eventos, canales, plantillas y destinatarios | Flujos y Communication Log. |
| DP-10 | Offline | Operaciones, dispositivos, volumen y datos descargables | Canvas, perfil offline y pruebas. |
| DP-11 | Cierre | Cierre automático o manual; tratamiento de fallos de comunicación | Estado final y operación. |
| DP-12 | Retención y privacidad | Plazos, anonimización, archivo y eliminación | Gobierno de datos. |
| DP-13 | Volumen y concurrencia | Usuarios, solicitudes y tareas esperadas | Rendimiento, concurrencia y capacidad. |
| DP-14 | Localización | Idiomas y formatos requeridos | Etiquetas, portal y comunicaciones. |

### 21.2 Riesgos principales

| Riesgo | Probabilidad cualitativa | Impacto | Mitigación |
|---|---|---|---|
| Sobrediseño del núcleo | Media | Medio | Implementar el núcleo y activar extensiones solo con requisitos. |
| Acceso cruzado en Power Pages | Posible si la configuración es incorrecta | Crítico | Table Permissions por contacto y pruebas A/B. |
| Permisos MCP excesivos | Media si se utiliza cuenta admin | Alto | Cuenta limitada, entorno de desarrollo y aprobación humana. |
| Generación IA incorrecta | Media | Alto | Revisión de esquema, permisos, conexiones y pruebas reales. |
| Flujo duplicado | Media bajo reintentos o concurrencia | Alto | Claves únicas, reserva de operación y reconciliación. |
| Fallo de notificación | Media | Medio | Communication Log y reintento sin revertir resolución. |
| Pérdida de datos offline | Depende del escenario | Alto | Perfil mínimo, pruebas de reconexión y control de conflictos. |
| Cambios de esquema destructivos | Media | Alto | Evolución compatible, migración y plan de recuperación. |
| Entorno Developer no administrado próximo a suspensión | Depende del entorno | Alto | Revisar tipo/estado y migrar antes de la fecha anunciada. |
| Fuga de documentos | Posible si se comparten URLs sin control | Crítico | Repositorio protegido y pruebas de descarga por identidad. |
| Reutilización no autorizada | Depende de contratos | Alto | Mantener activos genéricos y respetar propiedad intelectual. |

### 21.3 Registro de decisiones de arquitectura

| ADR | Decisión | Estado | Consecuencia |
|---|---|---|---|
| ADR-001 | Dataverse como fuente central | Propuesta recomendada | Todos los canales utilizan el mismo modelo. |
| ADR-002 | Model-driven para gestión administrativa | Propuesta recomendada | Canvas no duplica el back-office sin necesidad. |
| ADR-003 | Power Pages para acceso externo | Propuesta recomendada | Requiere identidad y permisos por Contact. |
| ADR-004 | Canvas para trabajo técnico móvil/offline | Condicional | Requiere perfil de datos y pruebas de sincronización. |
| ADR-005 | Estado de negocio separado de `statecode/statuscode` | Propuesta recomendada | Dos conceptos con políticas distintas. |
| ADR-006 | Historiales y resoluciones como entidades | Propuesta recomendada | Evita sobrescritura de decisiones anteriores. |
| ADR-007 | Power Automate para efectos asíncronos | Propuesta recomendada | Reglas transaccionales quedan en servidor. |
| ADR-008 | Sin motor BPM universal | Propuesta recomendada | Menos complejidad y mantenimiento. |
| ADR-009 | Offline fuera del primer MVP | Propuesta recomendada | Se incorpora tras validar el caso móvil. |
| ADR-010 | IA/MCP solo en desarrollo | Propuesta recomendada | No hay dependencia de agentes en producción. |

### 21.4 Árbol de decisión ante un nuevo requisito

```mermaid
flowchart TD
    A[Leer requisito] --> B{¿Modificar solución existente?}
    B -->|Sí| C[Reproducir, localizar causa y corregir mínimo]
    B -->|No| D{¿El dominio es una solicitud?}
    D -->|Sí| E[Valorar CaseFlow Core]
    D -->|No| X[Diseñar modelo específico]
    E --> F{¿Requiere acceso externo?}
    F -->|Sí| G[Power Pages y seguridad]
    F -->|No| H{¿Requiere UX móvil/offline?}
    H -->|Sí| I[Canvas y perfil offline]
    H -->|No| J[Model-driven App]
    C --> T[Pruebas, evidencia y documentación]
    G --> T
    I --> T
    J --> T
    X --> T
```

---

## 22. Definición de terminado

### 22.1 Definition of Done funcional

- [ ] El flujo de negocio acordado está documentado y validado.
- [ ] Los actores y sus permisos están definidos.
- [ ] Los estados y transiciones están implementados según la matriz aprobada.
- [ ] Los campos obligatorios y reglas de negocio se validan en el nivel adecuado.
- [ ] La asignación conserva responsable actual e historial.
- [ ] El trabajo técnico conserva informes y revisiones anteriores.
- [ ] La resolución final conserva decisor, fecha, motivo y mensaje público.
- [ ] Las comunicaciones no revierten decisiones ya persistidas.
- [ ] El portal solo expone información autorizada.
- [ ] Offline, si está incluido, está probado realmente en dispositivo compatible.

### 22.2 Definition of Done técnico

- [ ] La solución y publisher están creados en el entorno correcto.
- [ ] Tablas, columnas, Choices y relaciones coinciden con el modelo aprobado.
- [ ] Ownership y security roles están configurados.
- [ ] Power Pages usa Web Roles y Table Permissions probadas.
- [ ] Flujos, conexiones y variables de entorno están documentados.
- [ ] Las claves idempotentes y los reintentos están probados.
- [ ] Los errores importantes son observables y recuperables.
- [ ] La solución se exporta/importa o despliega mediante el proceso acordado.
- [ ] Las pruebas funcionales, negativas y de regresión tienen evidencia.
- [ ] El README separa diseñado, creado, desplegado y probado.

### 22.3 Recorrido mínimo de demostración

1. Una persona autenticada registra una solicitud de licencia.
2. Dataverse crea el expediente y genera su referencia.
3. La solicitud se asigna a un funcionario.
4. El funcionario revisa y asigna una tarea técnica.
5. El técnico registra un informe.
6. El funcionario acepta o devuelve el trabajo.
7. Un aprobador registra la resolución.
8. El sistema registra el intento de comunicación.
9. La persona solicitante consulta la resolución en Power Pages.
10. Se comprueba que no puede acceder a la solicitud de otro contacto.
11. Si offline está incluido, se demuestra una operación real sin conexión y su sincronización.

La demostración debe diferenciar explícitamente las capacidades implementadas de las que solo están diseñadas para una fase futura.

---

## 23. Anexos

### Anexo A — Glosario

| Término | Definición |
|---|---|
| Request / Solicitud | Registro principal que representa una petición presentada por una persona u organización. |
| Request Type | Tipo de proceso que clasifica la solicitud y habilita reglas sencillas. |
| Applicant / Solicitante | Contacto que inicia la solicitud. |
| Owner / Propietario | Usuario o equipo responsable del registro dentro de Dataverse. |
| Assignment / Asignación | Evento que vincula una solicitud o tarea con un responsable. |
| Work Item | Unidad de trabajo técnico asociada a una solicitud. |
| Work Report | Informe versionado del trabajo técnico. |
| Review | Revisión de un informe, con aceptación o devolución. |
| Resolution | Decisión administrativa final. |
| Status History | Registro histórico de transiciones de estado. |
| Communication Log | Evidencia de una notificación o intento de comunicación. |
| Table Permission | Configuración de Power Pages que limita acceso a registros de Dataverse. |
| Ownership | Propiedad de un registro por un usuario o equipo. |
| Offline Profile | Conjunto de datos y relaciones disponibles en un dispositivo sin conexión. |
| Idempotency Key | Clave estable que permite reconocer una operación repetida. |
| MCP | Model Context Protocol; mecanismo para exponer herramientas a agentes compatibles. |
| ALM | Application Lifecycle Management; gestión de cambios, soluciones y despliegues. |

### Anexo B — Guion de demostración técnica de tres minutos

| Tiempo | Contenido | Evidencia |
|---|---|---|
| 0:00–0:30 | Proceso de negocio | Solicitud creada y resultado esperado. |
| 0:30–1:00 | Modelo de datos | Request, Request Type y relaciones principales. |
| 1:00–1:40 | Back-office | Bandeja, formulario y asignación. |
| 1:40–2:10 | Trabajo técnico | Work Item, informe y revisión. |
| 2:10–2:40 | Automatización | Ejecución real del flujo y registro de comunicación. |
| 2:40–3:00 | Calidad | Prueba negativa de seguridad y decisión de diseño. |

No se debe presentar una pantalla o integración que todavía no funcione como si estuviera implementada. Una extensión futura puede mostrarse como diagrama, identificándola claramente como propuesta.

### Anexo C — Preguntas de defensa arquitectónica

**¿Por qué empezar con Model-driven App?**

Porque la gestión administrativa es data-centric: formularios, vistas, relaciones, subgrids e historial. Canvas se reserva para una UX más especializada o móvil.

**¿Cómo se garantiza que todos los canales respeten las reglas?**

Separando validaciones de interfaz de invariantes server-side. Si una transición debe bloquearse también desde API o integración, se necesita una validación de servidor adecuada.

**¿Por qué no implementar todo con Power Automate?**

Porque un flujo disparado después de guardar no siempre puede impedir una transacción inválida. Los efectos asíncronos son adecuados para notificaciones; las invariantes transaccionales requieren otro punto de extensión.

**¿Qué ocurre si un flujo se ejecuta dos veces?**

Se utiliza una clave idempotente y una reserva única antes de ejecutar el efecto externo. Se registran intentos y resultados, sin afirmar entrega exactamente una vez.

**¿Cómo se protege el portal?**

Autenticación externa, vínculo con Contact, Web Roles y Table Permissions por relación, más pruebas negativas con dos identidades y acceso por URL/API.

**¿Cómo se aborda offline?**

Canvas mobile offline-first con un perfil limitado, UX explícita de sincronización y pruebas de conflictos, reconexión y cierre de la aplicación.

**¿Cómo se reutiliza CaseFlow en otros procesos?**

Se conserva el núcleo cuando el concepto es equivalente y se crean entidades de extensión cuando el dominio exige datos, reglas o ciclos de vida propios.

**¿Qué aporta MCP?**

Permite que un agente utilice herramientas externas para inspeccionar o modificar componentes. No sustituye la revisión, la seguridad, las pruebas ni la responsabilidad técnica.

### Anexo D — Plantilla de registro de pruebas

```text
Test ID:
Requirement ID:
Environment:
Solution version:
Date / time:
Actor / security role:
Test data (synthetic):
Preconditions:
Steps:
Expected result:
Actual result:
Evidence reference:
Status: Pass / Fail / Blocked
Defect / follow-up:
Executed by:
```

### Anexo E — Plantilla de Architecture Decision Record (ADR)

```text
ADR ID and title:
Status: Proposed / Accepted / Superseded
Context:
Business requirement:
Constraints:
Options considered:
Decision:
Consequences:
Security impact:
ALM impact:
Validation / evidence:
Owner:
Date:
```

### Anexo F — Referencias oficiales

**Arquitectura, seguridad y Dataverse**

- [Power Pages — Table permissions](https://learn.microsoft.com/en-us/power-pages/security/table-permissions)
- [Power Pages — Authentication](https://learn.microsoft.com/en-us/power-pages/security/authentication/)
- [Canvas Apps — Mobile offline overview](https://learn.microsoft.com/en-us/power-apps/mobile/canvas-mobile-offline-overview)
- [Dataverse — Optimistic concurrency](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/optimistic-concurrency)
- [Dataverse — Alternate keys](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/define-alternate-keys-entity)
- [Power Automate — Error handling guidance](https://learn.microsoft.com/en-us/power-automate/guidance/coding-guidelines/error-handling)
- [Power Platform — Solution concepts and ALM](https://learn.microsoft.com/en-us/power-platform/alm/solution-concepts-alm)

**MCP, herramientas y agentes**

- [Microsoft Learn — PAC CLI built-in MCP server](https://learn.microsoft.com/en-us/power-platform/developer/howto/use-mcp)
- [Microsoft Learn — Dataverse MCP](https://learn.microsoft.com/en-us/power-apps/maker/data-platform/data-platform-mcp)
- [Microsoft Learn — Canvas Apps authoring with AI tools](https://learn.microsoft.com/en-us/power-apps/maker/canvas-apps/create-canvas-external-tools)
- [Microsoft Learn — Power Automate plugin for external tools](https://learn.microsoft.com/en-us/power-automate/power-automate-plugin-external-tools)
- [Microsoft Learn — Power Pages plugin / code site workflow](https://learn.microsoft.com/en-us/power-pages/configure/create-code-site-using-claude-code)
- [Microsoft Power Platform Skills — GitHub](https://github.com/microsoft/power-platform-skills)
- [Claude Code — MCP documentation](https://code.claude.com/docs/en/mcp)
- [OpenAI — MCP for Codex](https://developers.openai.com/codex/mcp)

### Anexo G — Estado de verificación del documento

| Elemento | Estado en esta especificación |
|---|---|
| Proceso funcional de referencia | Documentado; pendiente de aprobación de negocio. |
| Arquitectura de canales | Recomendación consolidada; validar con responsables funcionales. |
| Modelo de datos completo | Diseñado; nombres y metadatos pendientes de validación en el entorno. |
| Campos concretos de licencia | Pendientes de formulario y requisitos reales. |
| Seguridad de Power Pages | Diseñada; no implementada ni probada en este documento. |
| Flujos Power Automate | Diseñados; no implementados ni ejecutados en este documento. |
| Offline Canvas | Diseño conceptual; requiere configuración y pruebas reales. |
| ALM | Patrón recomendado; requiere adaptarse a los entornos y gobierno disponibles. |
| MCP y agentes | Rutas documentadas; instalación, autenticación y permisos deben verificarse localmente. |
| Aplicación CaseFlow desplegada | No afirmado. |

---

## Conclusión

CaseFlow se define como un núcleo reutilizable de gestión de solicitudes con un modelo de datos relacional, estados explícitos, asignaciones trazables, trabajo técnico versionado, revisiones y resoluciones separadas. Power Pages, Model-driven App y Canvas App proporcionan experiencias diferentes sobre la misma fuente de información. Power Automate coordina operaciones asíncronas; las reglas transaccionales y de autorización se protegen en el nivel adecuado de Dataverse.

La solución no debe convertirse prematuramente en un motor universal de procesos. La primera implementación debe demostrar un recorrido completo y verificable para solicitudes de licencia. A partir de esa base se incorporarán el portal, el trabajo técnico, la resolución, la movilidad y las especializaciones que el proceso real necesite.

> **Criterio de éxito:** una solicitud puede registrarse, asignarse, tramitarse, revisarse, resolverse y comunicarse con seguridad y trazabilidad. Cada capacidad adicional debe aportar un comportamiento verificable, no solo complejidad arquitectónica.
