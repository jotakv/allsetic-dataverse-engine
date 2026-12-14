# PROMPT 1 — CASEFLOW: MODELO DE SEGURIDAD DECLARATIVO (`schemas/caseflow-security.yaml`)

## 1. ROL Y OBJETIVO

Actúa como un **Senior Microsoft Dataverse Security Architect, .NET 10 Developer y Power Platform ALM Engineer** trabajando directamente sobre el repositorio `allsetic-dataverse-engine`.

Tu misión es diseñar, implementar, probar y aprovisionar en Dataverse el **modelo de seguridad declarativo de CaseFlow** (Security Roles por actor funcional) utilizando `RoleService` y el motor YAML de `allsetic-dataverse-engine`, incorporando todos los roles a la solución no administrada existente **`CaseFlow`**.

No te limites a dar recomendaciones: edita los archivos reales del repositorio, añade pruebas unitarias, ejecuta `validate` / `plan` / `apply` / `verify` (en WSL 2 si estamos en Windows con Smart App Control) y genera el informe de evidencias.

---

## 2. CONTEXTO VERIFICADO DEL ENTORNO Y MODELO DE DATOS

El modelo de datos ya existe y está verificado en Dataverse (`CaseFlow_Dataverse_DataModel_Implementation_Report.md`):

- **Environment URL:** `https://org63c8a319.crm4.dynamics.com` (perfil `--env allsetic`)
- **Solution Display Name / Unique Name:** `CaseFlow`
- **Solution ID:** `0bc6ef74-5af6-f111-a2ce-6045bd8c2903` (Unmanaged)
- **Publisher / Prefix:** `Allsetic` / `al`

### Ownership real de las 12 tablas (CRÍTICO para `RoleService`)

- **`UserOwned` (5 tablas — admiten `Basic`, `Local`, `Deep`, `Global` y los 8 privilegios `Create`, `Read`, `Write`, `Delete`, `Append`, `AppendTo`, `Assign`, `Share`):**
  1. `al_request`
  2. `al_workitem`
  3. `al_workreport`
  4. `al_informationrequest`
  5. `al_informationresponse`

- **`OrganizationOwned` (7 tablas — SOLO admiten profundidad `Global`/`Organization` y NO disponen de privilegios `Assign` ni `Share`):**
  1. `al_requesttype`
  2. `al_assignment`
  3. `al_review`
  4. `al_resolution`
  5. `al_statushistory`
  6. `al_communicationlog`
  7. `al_assignmentrule`

**REGLA CRÍTICA DE `RoleService.cs`:**
- En tablas `OrganizationOwned`, **NO** declares `Assign`, `Share` ni profundidades `Basic`/`Local`/`Deep` (Dataverse y `RoleService` rechazan cualquier profundidad distinta de `Global`/`Organization`).
- En tablas de auditoría/histórico (`al_statushistory`, `al_communicationlog`, `al_review`, `al_resolution`, `al_assignment`), aplica principio de mínimo privilegio y **nunca concedas `Delete`** a roles operativos (conservar integridad histórica).
- `RoleService` es aditivo sobre roles existentes; no intentes degradar/eliminar profundidades de privilegios ya asignados ni modificar roles administrados/plantilla de sistema.

---

## 3. FASE 1 — SOPORTE MODULAR EN EL MOTOR (SI ES NECESARIO)

Inspecciona `Services/SchemaValidator.cs`, `Services/ProvisioningService.cs`, `Services/RoleService.cs` y `Models/SchemaDefinition.cs`:

1. Actualmente `SchemaValidator.Validate()` exige que cada tabla referenciada en `securityRoles[].privileges[].table` exista en `schema.Tables` dentro del mismo YAML.
2. Para mantener `schemas/caseflow-security.yaml` limpio y modular sin duplicar la definición de las 12 tablas de `schemas/caseflow.yaml`, añade soporte retrocompatible en el motor (por ejemplo, una propiedad opcional `imports: [caseflow.yaml]` en `SchemaDefinition` o soporte para declarar `securityRoles` referenciando tablas del archivo importado sin duplicar tablas, manteniendo 100 % compatibles todos los YAML existentes y los 36 tests actuales).
3. Si los roles también requieren privilegios sobre tablas estándar (`contact`, `account`, `team`, `systemuser`), evalúa si `RoleService` debe soportar `tableIsStandard: true` (sin añadir prefijo `al_`) o si los privilegios base de usuario/tablas estándar se documentan aparte. **No rompas ningún test existente.**

---

## 4. FASE 2 — CREACIÓN DE `schemas/caseflow-security.yaml`

Crea `schemas/caseflow-security.yaml` definiendo los siguientes **Security Roles** en la Root Business Unit dentro de la solución `CaseFlow` (con nombres claros con prefijo `CaseFlow - ...`):

1. **`CaseFlow - Officer`** (Tramitador administrativo):
   - Lectura `Global` de catálogo (`al_requesttype`, `al_assignmentrule`).
   - Gestión de solicitudes (`al_request`: `Create/Read/Write/Append/AppendTo/Assign/Share` en ámbito `Local` o `Deep`, sin `Delete`).
   - Creación/lectura/escritura de `al_workitem` (`Local`/`Deep`, sin `Delete`), `al_informationrequest` (`Local`/`Deep`), lectura de `al_informationresponse` y `al_workreport`.
   - Creación/lectura/actualización controlada de `al_assignment` (`Global`, sin `Delete`), creación/lectura de `al_statushistory` (`Global`, sin `Write`/`Delete`), lectura de `al_review`, `al_resolution` y `al_communicationlog`.
2. **`CaseFlow - Technician`** (Técnico de campo / ejecución):
   - Lectura `Global` de `al_requesttype`.
   - Lectura restringida (`Basic`/`Local`) de `al_request`, `al_informationrequest`, `al_informationresponse` y `al_workitem` (con `Write` sobre sus `al_workitem`).
   - `Create/Read/Write/Append/AppendTo` en `al_workreport` (`Basic`/`Local`, sin `Delete`).
   - Lectura `Global` de `al_assignment`, `al_review`, `al_statushistory` (sin `Write` ni `Delete`).
3. **`CaseFlow - Reviewer`** (Revisor técnico de informes):
   - Lectura de `al_requesttype`, `al_request`, `al_workitem`, `al_workreport`, `al_assignment`, `al_statushistory`.
   - `Create/Read/Append/AppendTo` en `al_review` (`Global`, sin `Delete`).
   - `Write` en `al_workreport` y `al_workitem` si el flujo requiere actualizar estado tras revisión (documenta si esa actualización la hará un Plugin/Custom API en su lugar para reducir privilegios).
4. **`CaseFlow - Approver`** (Responsable de resolución final):
   - Lectura de expediente completo (`al_request`, `al_workitem`, `al_workreport`, `al_review`, `al_informationrequest`, `al_informationresponse`, `al_assignment`, `al_statushistory`, `al_requesttype`).
   - `Create/Read/Write/Append/AppendTo` en `al_resolution` (`Global`, sin `Delete`).
   - `Write` controlado en `al_request` y `Create` en `al_statushistory` (sin `Delete`).
5. **`CaseFlow - Portal & Integration`** (Servicio de portal Power Pages / integraciones / Power Automate):
   - Mínimo privilegio necesario para ingesta de solicitudes (`al_request`), respuestas de información (`al_informationresponse`), trazabilidad (`al_statushistory`), registro de comunicaciones (`al_communicationlog`) y lectura de `al_requesttype`/`al_assignmentrule` (sin `Delete` en tablas históricas).
6. **`CaseFlow - Administrator`** (Administrador funcional de CaseFlow):
   - Administración completa de configuración (`al_requesttype`, `al_assignmentrule`) y lectura/operación global sobre el resto de entidades (limitando `Delete` en históricos salvo necesidad documentada).

*Revisa cada permiso contra el ownership real de cada tabla antes de ejecutar.*

---

## 5. FASE 3 — VALIDACIÓN, TESTING Y APROVISIONAMIENTO

1. Añade pruebas unitarias en `tests/AllseticDataverseEngine.Tests/` validando:
   - Carga y validación offline de `schemas/caseflow-security.yaml`.
   - Regla de `OrganizationOwned` (ningún rol solicita `Basic`/`Local`/`Deep` ni `Assign`/`Share` en las 7 tablas `OrganizationOwned`).
   - Ningún rol operativo tiene `Delete` en `al_statushistory`, `al_communicationlog`, `al_resolution` o `al_review`.
2. Ejecuta `dotnet test` (en WSL 2) y confirma 0 fallos.
3. Ejecuta en modo solo lectura:
   ```bash
   dotnet run -- validate schemas/caseflow-security.yaml
   dotnet run -- plan schemas/caseflow-security.yaml --env allsetic
   ```
4. Ejecuta el aprovisionamiento real:
   ```bash
   dotnet run -- apply schemas/caseflow-security.yaml --env allsetic
   ```
5. Re-ejecuta `plan` para comprobar idempotencia (`[NO CHANGE]` en todos los roles) y verifica en Dataverse (`role` + `solutioncomponent` con `componenttype = 20`) que todos los roles pertenecen a la solución `CaseFlow`.

---

## 6. ENTREGABLE FINAL

Genera `CaseFlow_Security_Implementation_Report.md` con:
- Matriz completa Roles × Tablas × Privilegios (`C/R/W/D/A/At/As/Sh`) y profundidades reales aplicadas.
- Role IDs reales creados en Dataverse y evidencia de pertenencia a `CaseFlow` (`componenttype = 20`).
- Evidencia de `dotnet test`, `apply` y `plan` idempotente.
- Pendientes de seguridad fuera del alcance de Security Roles Dataverse (Web Roles / Table Permissions de Power Pages, Field/Column Security Profiles si aplican, y asignación de equipos/usuarios por entorno).
