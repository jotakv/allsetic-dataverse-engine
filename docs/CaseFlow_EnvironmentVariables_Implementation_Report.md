# CaseFlow — Environment Variables Implementation Report

**Fecha de ejecución:** 2026-12-15  
**Herramienta ejecutada:** `allsetic-dataverse-engine` (.NET 10, `EnvironmentVariableService` + `SolutionService`)  
**Definición declarativa:** [`schemas/caseflow-envvars.yaml`](../schemas/caseflow-envvars.yaml) (módulo independiente sin `imports:`)

---

## 1. Entorno y solución verificados

| Propiedad | Valor real verificado en Dataverse |
| --- | --- |
| **Environment URL** | `https://org63c8a319.crm4.dynamics.com` |
| **Organization ID** | `415e70d7-c1f4-f111-a5e0-000d3a3a0271` |
| **Solution Display Name / Unique Name** | `CaseFlow` |
| **Solution ID** | `0bc6ef74-5af6-f111-a2ce-6045bd8c2903` (Unmanaged) |
| **Publisher / Prefix** | `Allsetic` / `al` (OptionValuePrefix `12091`) |
| **Modo de autenticación usado** | `ClientSecret` (`--env allsetic`) |

---

## 2. Hallazgos de Fase 0 (inspección previa en lectura)

Antes de redactar el YAML se inspeccionaron en modo solo lectura `environmentvariabledefinition`, `environmentvariablevalue` y `solutioncomponent` (`componenttype` `380` y `381`) sobre la solución `CaseFlow`:

1. **Convención real de `schemaname`**: las 2 variables preexistentes usan **PascalCase tras el prefijo `al_`** (`al_InternalAppBaseUrl` y `al_NotificationsEnabled`) y `displayName` con prefijo `AL `. Se adoptó exactamente esta misma convención para las 10 variables nuevas.
2. **Tipo real de `al_NotificationsEnabled`**: en Dataverse DEV preexistía con `type = 100000000` (`String`), `defaultvalue = "false"` e `isrequired = false` (no `Boolean`). Como Dataverse no permite cambiar `type` en caliente y el motor prohíbe borrar/recrear componentes, se reconcilió con su tipo real (`String`) para preservar la compatibilidad sin conflictos (`[NO CHANGE]`). Si en el futuro se decidiera migrar a tipo nativo `Boolean` (`100000002`), requerirá un procedimiento controlado de migración y actualización de flujos consumidores.
3. **Política ALM previa respetada**: los 2 registros `environmentvariablevalue` preexistentes (`6fcaa5be-8df8-f111-a2d0-6045bd8c2903` y `e9ba6ddb-8df8-f111-a2d0-6045bd8c2903`) estaban fuera de la solución (`ValueInSolution=False`), y las 10 nuevas definiciones se crearon sin `environmentvariablevalue` en solución (`includeValueInSolution: false`).

---

## 3. Inventario completo de Environment Variables (12/12 en `CaseFlow`)

Verificado en Dataverse mediante `environmentvariabledefinition`, `environmentvariablevalue` y `solutioncomponent` (`componenttype = 380` para definiciones y `381` para valores).

| # | Display Name | SchemaName | Type | DefaultValue (Dataverse) | IsRequired | Estado | Definition ID (Dataverse) | En `CaseFlow` (`380`) | Valor actual (`381`) | Estado `plan` posterior |
| ---: | --- | --- | --- | --- | :---: | --- | --- | :---: | --- | --- |
| 1 | `AL Internal App Base Url` | `al_InternalAppBaseUrl` | `String` (`100000000`) | `https://make.powerapps.com` *(solo en DEV; omitido en YAML)* | No | Preexistente reutilizada | `6bcaa5be-8df8-f111-a2d0-6045bd8c2903` | Sí | `6fcaa5be-8df8-f111-a2d0-6045bd8c2903` (`ValueInSolution=False`) | `[NO CHANGE]` |
| 2 | `AL Notifications Enabled` | `al_NotificationsEnabled` | `String` (`100000000`) | `false` | No | Preexistente reutilizada | `e5ba6ddb-8df8-f111-a2d0-6045bd8c2903` | Sí | `e9ba6ddb-8df8-f111-a2d0-6045bd8c2903` (`ValueInSolution=False`) | `[NO CHANGE]` |
| 3 | `AL Portal Base Url` | `al_PortalBaseUrl` | `String` (`100000000`) | `(null)` | No | Creada | `155c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 4 | `AL Environment Code` | `al_EnvironmentCode` | `String` (`100000000`) | `DEV` | Sí | Creada | `1b5c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 5 | `AL Notification Sender Email` | `al_NotificationSenderEmail` | `String` (`100000000`) | `(null)` | No | Creada | `205c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 6 | `AL Support Notification Email` | `al_SupportNotificationEmail` | `String` (`100000000`) | `(null)` | No | Creada | `3b5c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 7 | `AL Test Notification Override Email` | `al_TestNotificationOverrideEmail` | `String` (`100000000`) | `(null)` | No | Creada | `405c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 8 | `AL Notification Max Retries` | `al_NotificationMaxRetries` | `Number` (`100000001`) | `3` | Sí | Creada | `455c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 9 | `AL Notification Retry Delay Minutes` | `al_NotificationRetryDelayMinutes` | `Number` (`100000001`) | `5` | Sí | Creada | `4a5c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 10 | `AL Auto Assignment Enabled` | `al_AutoAssignmentEnabled` | `Boolean` (`100000002`) | `yes` | Sí | Creada | `4f5c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 11 | `AL Default Fallback Officer Team Id` | `al_DefaultFallbackOfficerTeamId` | `String` (`100000000`) | `(null)` | No | Creada | `545c170f-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |
| 12 | `AL Auto Close On Resolution Notification` | `al_AutoCloseOnResolutionNotification` | `Boolean` (`100000002`) | `no` | Sí | Creada | `45432a15-92f8-f111-a2d0-6045bd8c2903` | Sí | `(none)` | `[NO CHANGE]` |

---

## 4. Evidencia de ejecución y estado por fase

| Etapa | Estado | Evidencia real |
| --- | --- | --- |
| **Implementado localmente** | Completado | [`schemas/caseflow-envvars.yaml`](../schemas/caseflow-envvars.yaml), [`tests/AllseticDataverseEngine.Tests/CaseFlowEnvVarsTests.cs`](../tests/AllseticDataverseEngine.Tests/CaseFlowEnvVarsTests.cs). |
| **Compilación y tests** | Completado | `dotnet build -c Release --no-restore`: `0 Warning(s), 0 Error(s)`. `dotnet test -c Release --no-restore`: **60/60 Passed** (`0 Failed`, `0 Skipped`). |
| **Validación offline (`validate`)** | Completado | `dotnet run -c Release --no-build -- validate schemas/caseflow-envvars.yaml` → `Valid schema (offline)`. |
| **Plan previo (`plan`)** | Completado | `[EXISTS] CaseFlow`, `2 × [NO CHANGE]` (existentes), `10 × [CREATE]` (faltantes), `0` conflictos, `0` updates. |
| **Desplegado en DEV (`apply`)** | Completado | `Completed 11/11 operations` (10 definiciones creadas en `CaseFlow` + paso `PUBLISH` sin impacto XML). |
| **Idempotencia (`plan` posterior)** | Completado | `12/12 [NO CHANGE]` en la segunda ejecución de `plan schemas/caseflow-envvars.yaml --env allsetic`. |
| **Verificación remota (`verify`)** | Completado | `12/12` definiciones verificadas con `InSolution=True` (`componenttype = 380`); `0` valores en solución (`componenttype = 381`). |
| **Valores por entorno (`environmentvariablevalue`)** | Pendiente de datos de entorno | Definiciones portables listas; los valores concretos de URLs, correos y GUIDs de equipos se configurarán por entorno (ver §5). |

---

## 5. Valores pendientes de configurar por entorno (`DEV` / `TEST` / `UAT` / `PROD`)

Los siguientes valores dependen de cada entorno y **no deben hardcodearse en el YAML versionado ni empaquetarse en la solución** (`includeValueInSolution: false`). En ejecución local pueden inyectarse mediante la sección `"EnvironmentVariables"` en `environments/<env>.local.json` (excluido de Git) o mediante despliegue ALM/Deployment Settings en pipelines:

| SchemaName | DEV | TEST | UAT | PROD | Notas ALM |
| --- | --- | --- | --- | --- | --- |
| `al_InternalAppBaseUrl` | `https://make.powerapps.com` *(actualizar a URL real de la Model-driven App al crearla)* | URL MDA TEST | URL MDA UAT | URL MDA PROD | URL específica del entorno y App ID. |
| `al_NotificationsEnabled` | `false` *(activo en DEV)* | `true` (con override email) | `true` (con override email) | `true` | Tipo actual `String` (`"true"`/`"false"`). |
| `al_PortalBaseUrl` | Pendiente (URL Power Pages DEV) | URL Power Pages TEST | URL Power Pages UAT | URL Power Pages PROD | §17.3 `cf_portalbaseurl`. |
| `al_EnvironmentCode` | `DEV` (default) | `TEST` | `UAT` | `PROD` | Obligatoria (`isRequired: true`). |
| `al_NotificationSenderEmail` | Pendiente (buzón técnico DEV) | Buzón técnico TEST | Buzón técnico UAT | Buzón oficial PROD | Requiere permiso *Send As* / *Send on Behalf* en la Connection Reference. |
| `al_SupportNotificationEmail` | Pendiente (buzón soporte DEV) | Buzón soporte TEST | Buzón soporte UAT | Buzón soporte PROD | Destino de alertas desde bloques `CATCH` (§12.6). |
| `al_TestNotificationOverrideEmail` | Pendiente (buzón de pruebas DEV) | Buzón de pruebas TEST | Buzón de pruebas UAT | *(vacío / sin override)* | Evita correos accidentales a solicitantes reales en no-PROD (§15.7). |
| `al_NotificationMaxRetries` | `3` (default) | `3` | `3` | Revisar según SLA | Ajustable sin modificar los flujos. |
| `al_NotificationRetryDelayMinutes` | `5` (default) | `5` | `5` | Revisar según SLA | Intervalo base entre reintentos transitorios. |
| `al_AutoAssignmentEnabled` | `yes` (default) | `yes` | `yes` | Según DP-03 | En `"no"` deriva a bandeja manual. |
| `al_DefaultFallbackOfficerTeamId` | Pendiente (GUID Team DEV) | GUID Team TEST | GUID Team UAT | GUID Team PROD | Los GUID de `team` difieren entre entornos (§17.4). |
| `al_AutoCloseOnResolutionNotification` | `no` (default conservador) | `no` | Según DP-11 | Según DP-11 | Mantener en `"no"` hasta cerrar política de cierre `DP-11`. |

---

## 6. Exclusiones explícitas fuera de este incremento

Conforme a §21.1 de la especificación funcional, no se crearon variables especulativas para alcances no aprobados:

- **`DP-02` (Identidad externa / Power Pages)**: parámetros de proveedor de identidad pendientes de definición.
- **`DP-08` (Repositorio documental / SharePoint)**: variables `DataSource` (`apiId`/`parameterKey`) pospuestas hasta definir almacenamiento y `al_documentrecord`.
- **`DP-10` / `ADR-009` (Offline / Canvas móvil)**: fuera del MVP inicial.
- **`DP-12` (Retención y privacidad)**: plazos de purga/anonimización pendientes de política organizativa.
- **Secretos de integraciones externas (`Secret` / Key Vault)**: sin proveedor/integración externa aprobada en este incremento.
- **Connection References** (`al_outlook_notifications`, `al_dataverse_core`, etc.): corresponden a la tabla `connectionreference`, no a `environmentvariabledefinition`.
