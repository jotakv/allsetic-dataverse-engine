# CaseFlow — Security Roles Implementation Report

**Fecha de ejecución:** 2026-12-14  
**Herramienta ejecutada:** `allsetic-dataverse-engine` (.NET 10, `RoleService` + YAML modular `imports:`)  
**Definición declarativa:** [`schemas/caseflow-security.yaml`](schemas/caseflow-security.yaml) (importa [`schemas/caseflow.yaml`](schemas/caseflow.yaml))

---

## 1. Entorno y solución verificados

| Propiedad | Valor real verificado en Dataverse |
| --- | --- |
| **Environment URL** | `https://org63c8a319.crm4.dynamics.com` |
| **Solution Display Name / Unique Name** | `CaseFlow` |
| **Solution ID** | `0bc6ef74-5af6-f111-a2ce-6045bd8c2903` (Unmanaged) |
| **Publisher / Prefix** | `Allsetic` / `al` |
| **Business Unit destino** | Root Business Unit |
| **Modo de autenticación usado** | `ClientSecret` (`--env allsetic`) |

---

## 2. Inventario de Security Roles creados (6/6 en solución `CaseFlow`)

Todos los roles se verificaron directamente mediante `role`, `RetrieveRolePrivilegesRoleRequest` y `solutioncomponent` (`componenttype = 20`).

| # | Security Role | Role ID (Dataverse) | En `CaseFlow` (`type=20`) | Total privilegios CaseFlow | Estado `plan` posterior |
| --- | --- | --- | :---: | ---: | --- |
| 1 | `CaseFlow - Officer` | `7c7c3290-e5f7-f111-a2ce-6045bd8c2903` | Sí | 37 | `[NO CHANGE]` |
| 2 | `CaseFlow - Technician` | `af7c3290-e5f7-f111-a2ce-6045bd8c2903` | Sí | 16 | `[NO CHANGE]` |
| 3 | `CaseFlow - Reviewer` | `d17c3290-e5f7-f111-a2ce-6045bd8c2903` | Sí | 12 | `[NO CHANGE]` |
| 4 | `CaseFlow - Approver` | `97273996-e5f7-f111-a2ce-6045bd8c2903` | Sí | 18 | `[NO CHANGE]` |
| 5 | `CaseFlow - Portal & Integration` | `c2273996-e5f7-f111-a2ce-6045bd8c2903` | Sí | 29 | `[NO CHANGE]` |
| 6 | `CaseFlow - Administrator` | `f7273996-e5f7-f111-a2ce-6045bd8c2903` | Sí | 69 | `[NO CHANGE]` |

*Total de privilegios concedidos y verificados en Dataverse: **181**.*

---

## 3. Matriz completa Roles × Tablas × Privilegios (`C/R/W/D/A/At/As/Sh`)

**Leyenda de profundidades:**
- `B` = `Basic` (User)
- `L` = `Local` (Business Unit)
- `D` = `Deep` (Parent: Child Business Units)
- `G` = `Global` (Organization)
- `—` = Sin privilegio (`None`)

**Reglas de ownership respetadas:**
- Tablas `OrganizationOwned` (`Org`): únicamente profundidad `G`, sin `As` (`Assign`) ni `Sh` (`Share`).
- Tablas `UserOwned` (`User`): profundidades `B`/`L`/`D`/`G` y hasta los 8 privilegios.
- Tablas históricas/auditoría (`al_statushistory`, `al_communicationlog`, `al_resolution`, `al_review`, `al_assignment`): **0 privilegios `Delete` en todos los roles** (incluido Administrator).

| Tabla (Ownership) | `Officer` | `Technician` | `Reviewer` | `Approver` | `Portal & Integration` | `Administrator` |
| --- | --- | --- | --- | --- | --- | --- |
| `al_requesttype` (`Org`) | `R:G, At:G` | `R:G` | `R:G` | `R:G` | `R:G, At:G` | `C:G, R:G, W:G, D:G, A:G, At:G` |
| `al_assignmentrule` (`Org`) | `R:G` | — | — | — | `R:G` | `C:G, R:G, W:G, D:G, A:G, At:G` |
| `al_request` (`User`) | `C:L, R:D, W:L, A:L, At:D, As:L, Sh:L` | `R:L` | `R:D` | `R:D, W:L, At:D` | `C:G, R:G, W:G, A:G, At:G, As:G` | `C:G, R:G, W:G, A:G, At:G, As:G, Sh:G` |
| `al_workitem` (`User`) | `C:L, R:D, W:L, A:L, At:D, As:L, Sh:L` | `R:L, W:B, A:B, At:L` | `R:D, W:L`* | `R:D` | `R:G, At:G` | `C:G, R:G, W:G, A:G, At:G, As:G, Sh:G` |
| `al_workreport` (`User`) | `R:D` | `C:B, R:L, W:B, A:B, At:B` | `R:D, W:L, At:D`* | `R:D` | — | `C:G, R:G, W:G, A:G, At:G, As:G, Sh:G` |
| `al_informationrequest` (`User`) | `C:L, R:D, W:L, A:L, At:D, As:L, Sh:L` | `R:L` | — | `R:D` | `R:G, W:G, At:G` | `C:G, R:G, W:G, A:G, At:G, As:G, Sh:G` |
| `al_informationresponse` (`User`) | `R:D` | `R:L` | — | `R:D` | `C:G, R:G, A:G` | `C:G, R:G, W:G, A:G, At:G, As:G, Sh:G` |
| `al_assignment` (`Org`) | `C:G, R:G, W:G, A:G, At:G` | `R:G` | `R:G` | `R:G` | `C:G, R:G, W:G, A:G` | `C:G, R:G, W:G, A:G, At:G` |
| `al_review` (`Org`) | `R:G` | `R:G` | `C:G, R:G, A:G` | `R:G` | — | `C:G, R:G, W:G, A:G, At:G` |
| `al_resolution` (`Org`) | `R:G` | — | — | `C:G, R:G, W:G, A:G, At:G` | `R:G` | `C:G, R:G, W:G, A:G, At:G` |
| `al_statushistory` (`Org`) | `C:G, R:G, A:G` | `R:G` | `R:G` | `C:G, R:G, A:G` | `C:G, R:G, A:G` | `C:G, R:G, A:G` |
| `al_communicationlog` (`Org`) | `R:G` | — | — | — | `C:G, R:G, W:G, A:G` | `C:G, R:G, W:G, A:G` |

*\*Nota arquitectónica sobre `CaseFlow - Reviewer`: actualmente dispone de `Write: Local` en `al_workitem` y `al_workreport` para poder actualizar el estado tras emitir una revisión (`Accepted` / `Returned for Correction`). Cuando se implemente el Plugin/Custom API server-side (Prompt 3), podrá evaluarse reducir estos permisos a solo lectura si la actualización de estado la ejecuta el servicio con contexto elevado.*

---

## 4. Mejoras incorporadas en el motor (`allsetic-dataverse-engine`)

1. **Soporte modular `imports:` en YAML (`Models/SchemaDefinition.cs` y `Services/SchemaService.cs`):** permite que `schemas/caseflow-security.yaml` (y futuramente `schemas/caseflow-ui.yaml`) importe `caseflow.yaml` con detección de ciclos y herencia de datos de solución, sin duplicar definiciones de tablas.
2. **Validación offline de reglas `OrganizationOwned` (`Services/SchemaValidator.cs`):** bloquea antes de conectar cualquier intento de asignar `Assign`/`Share` o profundidades `Basic`/`Local`/`Deep` sobre tablas `OrganizationOwned`.
3. **Verificación real de Security Roles (`Services/SolutionService.cs` y `Program.cs`):** el comando `verify` ahora consulta `role`, `RetrieveRolePrivilegesRoleRequest` y `solutioncomponent (componenttype = 20)` para confirmar membresía y privilegios efectivos en Dataverse.

---

## 5. Evidencias de ejecución y pruebas

1. **Pruebas unitarias (`dotnet test` en WSL 2 / .NET 10):**
   - `Passed! - Failed: 0, Passed: 40, Skipped: 0, Total: 40` (incluye los 4 nuevos tests de `CaseFlowSecurityTests`: carga con `imports:`, validación offline, cumplimiento estricto de `OrganizationOwned` y prohibición de `Delete` en tablas históricas).
2. **Validación offline:**
   - `dotnet run -- validate schemas/caseflow-security.yaml` → `Valid schema (offline)` (exit code `0`).
3. **Aprovisionamiento real (`apply`):**
   - `dotnet run -- apply schemas/caseflow-security.yaml --env allsetic` → Exit code `0`, 6/6 roles creados y confirmados en Dataverse (cada uno verificado con `RetrieveRolePrivilegesRoleRequest`) + publicación de `CaseFlow`.
4. **Idempotencia (`plan` posterior):**
   - `dotnet run -- plan schemas/caseflow-security.yaml --env allsetic` → Exit code `0`, `[NO CHANGE]` en los 6 roles y en todos los componentes importados de `caseflow.yaml`.
5. **Verificación real (`verify`):**
   - `dotnet run -- verify schemas/caseflow-security.yaml --env allsetic` → 6/6 roles con `InSolution=True` y 181/181 privilegios verificados.

---

## 6. Pendientes de seguridad fuera del alcance de Security Roles Dataverse

1. **Rol base acompañante (`Basic User` / tablas estándar):** siguiendo la buena práctica de Microsoft Dataverse ALM, los roles `CaseFlow - *` solo conceden privilegios sobre las tablas personalizadas de la solución. Todo usuario humano que utilice la Model-driven App deberá tener además un rol base mínimo (como *Basic User* o equivalente corporativo) con `Read` y `AppendTo` sobre `contact`, `account`, `team` y `systemuser` para resolver los lookups estándar.
2. **Power Pages (Web Roles y Table Permissions):** el acceso de solicitantes externos (`Contact`) a sus propios expedientes (`al_request`, `al_informationrequest`, `al_informationresponse`) deberá configurarse con *Web Roles* y *Table Permissions* filtrados por `al_applicantcontactid` / `al_respondercontactid` en Power Pages.
3. **Column Security Profiles (Field-Level Security):** si negocio exige restringir la visibilidad de columnas sensibles (p. ej. `al_resolution.al_internalnotes` o `al_communicationlog.al_errordetail`), deberá habilitarse seguridad a nivel de columna y crear perfiles específicos.
4. **Asignación de usuarios y equipos por entorno:** vincular cada rol `CaseFlow - *` a los Entra ID Security Groups / Dataverse Teams correspondientes en DEV, TEST y PROD.
