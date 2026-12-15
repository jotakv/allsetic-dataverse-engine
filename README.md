# ALLSETIC Dataverse Engine

Motor declarativo **Schema as Code** para **Microsoft Dataverse** construido con **C# (.NET 10)**, **YAML** y el SDK oficial `Microsoft.PowerPlatform.Dataverse.Client`, con **autenticación dual desacoplada** (**Service Principal / Client Secret** + **Interactive OAuth con MFA**).

---

## 1. Arquitectura general

El proyecto separa estrictamente la autenticación, la configuración por cliente/entorno y el motor de aprovisionamiento YAML:

```text
allsetic-dataverse-engine/
├── Authentication/
│   ├── IDataverseAuthenticationProvider.cs
│   ├── DataverseAuthenticationFactory.cs
│   ├── ClientSecretProvider.cs
│   └── InteractiveOAuthProvider.cs
├── Models/
│   ├── AuthenticationSettings.cs
│   ├── DataverseSettings.cs
│   └── SchemaDefinition.cs
├── Services/
│   ├── DataverseConnection.cs
│   ├── SchemaService.cs
│   ├── MetadataFactory.cs
│   ├── TableService.cs
│   ├── ColumnService.cs
│   ├── RelationshipService.cs
│   ├── RoleService.cs
│   ├── EnvironmentVariableService.cs
│   └── ProvisioningService.cs
├── environments/
│   ├── customer-a.example.json
│   └── customer-b.example.json
├── schemas/
│   └── schema.yaml
├── tests/
│   └── AllseticDataverseEngine.Tests/
├── Program.cs
├── appsettings.example.json
├── .gitignore
└── allsetic-dataverse-engine.csproj
```

Los servicios de aprovisionamiento (`SchemaService`, `MetadataFactory`, `TableService`, `ColumnService`, `RelationshipService`, `RoleService`, `EnvironmentVariableService` y `ProvisioningService`) trabajan contra `IOrganizationService` / `ServiceClient` y **desconocen qué modalidad de autenticación se ha usado**.

---

## 2. Comparativa de modalidades de autenticación

| Característica | Modalidad A: `ClientSecret` (Service Principal) | Modalidad B: `Interactive` (OAuth Interactivo) |
| --- | --- | --- |
| **Caso de uso ideal** | CI/CD, automatización, Azure App Service, entornos propios | Consultoría externa sin App Registration propia del cliente |
| **Identidad usada** | App Registration + Application User en Dataverse | Cuenta de usuario Microsoft del consultor |
| **Interacción de usuario** | Ninguna (desatendida) | Inicio de sesión Microsoft en navegador / flujo OAuth |
| **Soporte MFA / Conditional Access** | N/A (identidad de aplicación) | Sí, gestionado íntegramente por Microsoft Entra ID |
| **Almacenamiento de secretos** | Requiere `ClientSecret` (JSON local o variables de entorno) | Sin contraseñas ni `ClientSecret` |
| **Dependencia de Azure App Service** | Compatible (no obligatoria en local) | Ninguna |
| **SDK Dataverse usado** | `ServiceClient(Uri, clientId, clientSecret, true)` | `ServiceClient(ConnectionOptions)` con `AuthenticationType.OAuth` |

---

## 3. Requisitos de instalación

- **.NET 10 SDK** (`dotnet --version`)
- **Visual Studio Code** (con `C# Dev Kit` y `YAML`; en Windows 11 con Smart App Control activo, se recomienda ejecutar .NET desde **WSL 2 / Ubuntu** con la extensión `WSL` de VS Code)
- **Git**

```bash
dotnet restore
dotnet build
```

---

## 4. Configuración: Modalidad A (`ClientSecret`)

Copia [appsettings.example.json](appsettings.example.json) o [environments/customer-a.example.json](environments/customer-a.example.json) a un archivo privado (ignorado por Git):

```json
{
  "Dataverse": {
    "EnvironmentName": "Customer A Development",
    "EnvironmentUrl": "https://customera.crm4.dynamics.com",
    "Authentication": {
      "Mode": "ClientSecret",
      "TenantId": "YOUR_TENANT_ID",
      "ClientId": "YOUR_CLIENT_ID",
      "ClientSecret": "YOUR_CLIENT_SECRET"
    }
  },
  "Execution": {
    "AllowDestructiveChanges": false,
    "PublishAfterApply": true
  }
}
```

> **Retrocompatibilidad:** el formato plano original (`Dataverse.TenantId`, `Dataverse.ClientId`, `Dataverse.ClientSecret` sin subobjeto `Authentication`) sigue siendo totalmente compatible y se resuelve automáticamente en modo `ClientSecret`.

### Cómo obtener credenciales de App Registration
1. En **Microsoft Entra Admin Center** → **App registrations** → **New registration** (Single tenant).
2. Copia **Application (client) ID** (`ClientId`) y **Directory (tenant) ID** (`TenantId`).
3. En **Certificates & secrets** → **New client secret** → copia el campo **Value** (no *Secret ID*).
4. En **Power Platform Admin Center** → tu entorno → **Settings → Users + permissions → Application users** → **New app user**, vincula la app y asigna el rol de seguridad apropiado.

---

## 5. Configuración: Modalidad B (`Interactive` OAuth)

Copia [environments/customer-b.example.json](environments/customer-b.example.json) a `environments/customer-b.local.json`:

```json
{
  "Dataverse": {
    "EnvironmentName": "Customer B Development",
    "EnvironmentUrl": "https://customerb.crm4.dynamics.com",
    "Authentication": {
      "Mode": "Interactive",
      "ClientId": "51f81489-12ee-4a9e-aaae-a2591f45987d",
      "RedirectUri": "app://58145B91-0C36-4500-8554-080854F2AC97",
      "LoginPrompt": "Always",
      "Username": "",
      "UseTokenCache": false
    }
  },
  "Execution": {
    "AllowDestructiveChanges": false,
    "PublishAfterApply": true
  }
}
```

- `ClientId` es **totalmente configurable**: el ID de ejemplo corresponde al cliente público de desarrollo de Microsoft, pero muchos tenants corporativos bloquean apps no consentidas y requieren una App Registration de cliente público autorizada por el administrador del tenant.
- `RedirectUri`: en Windows suele usarse `app://58145B91-0C36-4500-8554-080854F2AC97` o `http://localhost`; en Linux/WSL se recomienda `http://localhost` (siempre registrado como Redirect URI de cliente público en la App Registration).
- `LoginPrompt`: `Always`, `Auto`, `Never`, `SelectAccount` o `RefreshSession`.
- `Username`: sugerencia de inicio de sesión (*login hint*) opcional; **nunca** se solicita ni almacena contraseña (no se usa ROPC).
- `UseTokenCache`: desactivado por defecto (`false`). Si se activa (`true`), guarda la caché aislada por entorno y usuario en `.token-cache/` (excluida de Git).

---

## 6. Trabajar con múltiples clientes y entornos

Guarda un archivo por cliente en `environments/`:

```text
environments/
├── customer-a.local.json   # ClientSecret
├── customer-b.local.json   # Interactive OAuth
└── allsetic.local.json     # ClientSecret
```

Prioridad de resolución al indicar `--env <nombre>` (también acepta `--environment` o `-e`):
1. `environments/<nombre>.local.json`
2. `appsettings.<nombre>.local.json`
3. Si se omite `--env` (o se pasa `--env local`): `appsettings.local.json`

---

## 7. Comandos disponibles

### Probar conexión (`WhoAmI`)
```bash
dotnet run -- connect
dotnet run -- connect --env customer-a
dotnet run -- connect --env customer-b
```

### Analizar cambios sin escribir (`plan`)
```bash
dotnet run -- plan schemas/schema.yaml
dotnet run -- plan schemas/schema.yaml --env customer-a
dotnet run -- plan schemas/schema.yaml --env customer-b
```

### Aplicar esquema en Dataverse (`apply`)
```bash
dotnet run -- apply schemas/schema.yaml
dotnet run -- apply schemas/schema.yaml --env customer-a
dotnet run -- apply schemas/schema.yaml --env customer-b
```

### Ejecutar pruebas unitarias
```bash
dotnet test tests/AllseticDataverseEngine.Tests/AllseticDataverseEngine.Tests.csproj
```

---

## 8. Compatibilidad con Azure App Service

Se distinguen tres elementos independientes:
1. **Motor local (`allsetic-dataverse-engine`)**: ejecutable desde VS Code / CLI (con `Interactive` o `ClientSecret`).
2. **Microsoft Entra ID App Registration**: identidad de aplicación para `ClientSecret` (o cliente público para `Interactive`).
3. **Azure App Service**: infraestructura opcional para servicios auxiliares o ejecución automatizada en la nube (usa siempre `ClientSecret` o Managed Identity; nunca `Interactive`).

Para despliegues en **Azure App Service** o pipelines CI/CD, puedes sobrescribir credenciales mediante variables de entorno sin almacenar secretos en JSON:

| Variable de entorno | Propósito |
| --- | --- |
| `DATAVERSE_ENVIRONMENT_URL` | URL HTTPS de Dataverse |
| `DATAVERSE_AUTH_MODE` | `ClientSecret` o `Interactive` |
| `DATAVERSE_TENANT_ID` | Tenant ID de Entra ID |
| `DATAVERSE_CLIENT_ID` | Application (client) ID |
| `DATAVERSE_CLIENT_SECRET` | Client Secret (desde Key Vault / App Settings) |

---

## 9. Limitaciones de MFA, Conditional Access y WSL

- **Admin Consent / Políticas del tenant**: un tenant de cliente puede bloquear el Client ID público de Microsoft (`51f81489-...`) y exigir una App Registration propia con consentimiento de administrador.
- **Conditional Access**: políticas que exijan dispositivos administrados (*Compliant Device / Intune*), ubicaciones de confianza o restricciones de sesión se aplican según la configuración del tenant del cliente.
- **Entornos sin navegador / WSL**: el flujo interactivo requiere acceso a un navegador del sistema o redirección `http://localhost`; en WSL puro sin integración de navegador puede requerir configurar `BROWSER` o ejecutar el login desde un entorno con navegador disponible.

---

## 10. Seguridad y gestión de secretos

- Nunca subas `appsettings.local.json`, `environments/*.local.json` ni `.token-cache/` a GitHub (todos están excluidos en [.gitignore](.gitignore)).
- Ningún secreto ni token se imprime en consola ni se incluye en mensajes de excepción.
- Antes de hacer `git commit`, verifica siempre:
  ```bash
  git status --ignored
  git diff --cached --name-only
  ```

## 11. Aprovisionamiento declarativo v1

Consulta la [auditoría inicial](AUDIT.md) y el [YAML completo](schemas/examples/full.yaml). La CLI usa SchemaService → SchemaValidator → ProvisioningService → ChangePlan. SolutionService gestiona soluciones y publicación. MetadataSteps reúne choices, relaciones y claves. ComponentXml construye el XML que UserInterface envía al SDK. RoleService resuelve privilegios desde los metadatos de cada tabla. EnvironmentVariableService gestiona definiciones (`environmentvariabledefinition`, componente 380) y valores por entorno (`environmentvariablevalue`, componente 381).

Dependencias directas de ejecución en el [proyecto](allsetic-dataverse-engine.csproj). Se mantienen Dataverse.Client 1.2.27, Configuration 11.0.1 y YamlDotNet 18.1.1. Se fijan System.Security.Cryptography.Xml y Pkcs 10.0.16 para evitar las versiones transitivas con avisos de NuGet.

### Prueba desde Visual Studio Code y PowerShell

Abre la rama del cambio. En la terminal integrada, desde la raíz, ejecuta:

```powershell
dotnet --version
dotnet restore
dotnet build -c Release
dotnet test tests/AllseticDataverseEngine.Tests/AllseticDataverseEngine.Tests.csproj -c Release
dotnet run -- validate schemas/examples/full.yaml
if (!(Test-Path appsettings.local.json)) { Copy-Item appsettings.example.json appsettings.local.json }
git check-ignore appsettings.local.json
code appsettings.local.json
```

Completa el JSON privado según §4 o §5. Usa un entorno de desarrollo aislado y un usuario con permisos para personalizar, publicar, gestionar soluciones y crear roles con los privilegios solicitados. El ejemplo presupone inglés 1033 y español 3082 habilitados. Ajusta las traducciones si procede. Comprueba el entorno antes de escribir.

```powershell
dotnet run -- connect
dotnet run -- plan schemas/examples/full.yaml
dotnet run -- diff schemas/examples/full.yaml
dotnet run -- apply schemas/examples/full.yaml
dotnet run -- diff schemas/examples/full.yaml
dotnet run -- export AllseticLab
dotnet run -- publish AllseticLab
```

- **validate** funciona sin conexión. Comprueba estructura, tipos, duplicados, referencias y generación de XML. No sustituye la validación del servidor.
- **plan** y **diff** ejecutan la misma comparación de lectura. CREATE indica alta, EXISTS presencia con comparación parcial, NO CHANGE equivalencia en los campos comparados, WAIT indexación pendiente. REQUEST muestra permisos solicitados. PUBLISH indica la publicación prevista.
- **apply** reconstruye el plan. CONFLICT y UNSUPPORTED UPDATE bloquean el lote antes de escribir. UPDATE requiere revisar todo el plan y ejecutar `dotnet run -- apply schemas/examples/full.yaml --approve-updates`. La aprobación cubre todos los UPDATE del lote. No hay DELETE ni se deducen bajas por omisión. AllowDestructiveChanges no activa borrados.
- El orden es publisher, solución, tablas, choices, columnas, relaciones, claves, formularios, vistas, roles, variables de entorno y publicación si Execution.PublishAfterApply está activo. Los identificadores y privilegios de tablas nuevas se resuelven durante apply. Los cambios no son transaccionales. Guarda la salida de consola con `2>&1 | Tee-Object -FilePath run.log`. Si falla, revisa RUN/DONE, corrige el origen y repite diff antes de reintentar.
- **publish** usa PublishXml sobre tablas y choices presentes como componentes en la solución. Puede publicar otras ediciones pendientes de esos mismos componentes. No publica toda la organización. **export** crea un archivo local nuevo AllseticLab.export.yaml de tablas propias y campos escalares representables, en inglés. No sobrescribe archivos. No es copia de seguridad ni reconstruye relaciones, choices, claves, UI o seguridad. Se limita a la primera página y falla si hay más.
- Los comandos conectados aceptan `--env customer-a` al final. No guardes secretos en YAML.

### Ejemplos autónomos

Cada archivo incluye sus dependencias. Se pueden usar por separado en un entorno limpio. El ejemplo original exige AllseticCore existente con prefijo all. En los nuevos ejemplos, solution.publisher autoriza crear publisher y solución si faltan. Usa nombres sin prefijo y referencias con la misma capitalización.

| YAML | Alcance |
|---|---|
| [Tablas y columnas](schemas/examples/tables.yaml) | Tabla de usuario, texto primario, required de columna, String, Memo, Money. También Integer, Decimal, Boolean, File, DateTime de solo fecha. |
| [Choices](schemas/examples/choices.yaml) | Valores enteros estables, label base y labels por LCID adicional. Inserta opciones y permite actualizar etiquetas con aprobación. Choice y MultiSelectChoice referencian globalChoice. |
| [Relaciones](schemas/examples/relationships.yaml) | OneToMany genera lookup. ManyToMany exige intersectEntity y admite textos navigation1 y navigation2 de menú. |
| [Claves](schemas/examples/keys.yaml) | Simple o compuesta. String, Integer, Decimal, DateTime, Choice y lookups declarados. Límite local de 16 campos. El servidor comprueba tamaño de índice y unicidad de datos. |
| [Formularios](schemas/examples/forms.yaml) | Main, QuickCreate con quickCreate habilitado y una pestaña, QuickView de lectura. Secciones de 1–4 columnas, orden, visible, labels, hidden y required de control. La obligatoriedad de negocio se declara en columna. |
| [Vistas](schemas/examples/views.yaml) | Public y System son SavedQuery de tipo 0. Filtros AND con eq, ne, gt, ge, lt, le, like, not-like, null y not-null. Orden ascending o descending. El ejemplo completo incluye enlaces externos por lookup y $id. |
| [Roles](schemas/examples/securityRoles.yaml) | businessUnit acepta GUID y por defecto usa la raíz. Create, Read, Write, Delete, Append, AppendTo, Assign y Share en camelCase. Basic/User, Local/BusinessUnit, Deep/ParentChildBusinessUnit y Global/Organization. None exige ausencia. |
| [Variables de entorno](schemas/examples/environmentVariables.yaml) | `environmentVariables`: tipos `String`, `Number`, `Boolean` (normalizado a `yes`/`no`), `Json`, `DataSource` (`apiId` + `parameterKey`) y `Secret` (`AzureKeyVault` o `MicrosoftDataverse`). Soporta `defaultValue`, `currentValue` opcional, `isRequired`, `hint`, `valueSchema`, `includeValueInSolution` (false por defecto) y overrides por entorno en `environments/*.local.json` bajo `"EnvironmentVariables"`. |

### Límites y verificación

- La validación remota sigue pendiente. En un sandbox comprueba en Soluciones cada alta y su pertenencia, abre los formularios y vistas, verifica etiquetas, estado Active y privilegios efectivos. Repite apply y confirma que no hay altas duplicadas. Las pruebas locales usan dobles del SDK.
- Solo tablas y campos declarados, bajo el prefijo indicado. Sin migraciones de tipo, reducción de longitud, cambios de propiedad, adopción automática de componentes existentes en otras soluciones ni N:N autorreferencial. Las comparaciones no cubren todos los atributos del SDK.
- Las claves esperan hasta cinco minutos por índice. Ante Failed revisa el trabajo asíncrono y los duplicados. Un timeout deja el índice pendiente de comprobación posterior.
- Formulario identificado por tabla, tipo y nombre visible. Se compara el orden de campos y se conserva el diseño existente. Sin controles File o multiselección, asignación a aplicaciones ni edición de formularios existentes. Vistas por tabla y nombre visible. Cambiar ese nombre puede crear otro componente. Sin vistas personales ni especiales. La normalización XML del servidor puede producir diferencias. Revisa antes de reemplazar FetchXML y LayoutXML de vistas personalizadas. Se bloquean las administradas y predeterminadas.
- Roles de plantilla, administrados o heredados bloqueados. Solo se agregan privilegios ausentes. Para ampliar uno existente se exige existingId, rol raíz en la solución y aprobación. No se sustituyen niveles existentes ni se revocan permisos. En BU secundaria el alta es local, fuera de la solución. Si una ejecución falla después del alta, recupera el GUID registrado antes de reanudar.
- Variables de entorno: las definiciones (`environmentvariabledefinition`, componente 380) se asocian a la solución no administrada; los valores actuales (`environmentvariablevalue`, componente 381) se crean fuera de la solución por defecto (`includeValueInSolution: false`) para no arrastrar valores de DEV al exportar soluciones. Omitir `currentValue` (y override local) deja intacto cualquier valor existente; no hay `DELETE`. Cambiar `type` o `secretStore`, o modificar una definición o valor administrado (`ismanaged == true`), produce `CONFLICT`. Los secretos de tipo `MicrosoftDataverse` no se permiten en texto plano en YAML (solo vía sección `"EnvironmentVariables"` en `environments/*.local.json` / `appsettings.local.json`), los de `AzureKeyVault` exigen una ruta válida de recurso Key Vault y ningún valor `Secret` se imprime en consola ni excepciones. Las variables de entorno son registros de tabla y no pasan por `PublishXml`.
- Hoja de ruta: pruebas de integración repetibles en sandbox, exportación completa, comparación semántica de FormXML y FetchXML, cambios de nivel con revisión individual y soporte de tablas estándar.

Referencias de Microsoft: [FormXML](https://learn.microsoft.com/en-us/power-apps/developer/model-driven-apps/form-xml-schema), [SystemForm](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/reference/entities/systemform), [SavedQuery](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/reference/entities/savedquery), [N:N](https://learn.microsoft.com/en-us/dotnet/api/microsoft.xrm.sdk.messages.createmanytomanyrequest), [opciones](https://learn.microsoft.com/en-us/dotnet/api/microsoft.xrm.sdk.messages.updateoptionvaluerequest), [índices](https://learn.microsoft.com/en-us/dotnet/api/microsoft.xrm.sdk.entitykeyindexstatus), [roles](https://learn.microsoft.com/en-us/dotnet/api/microsoft.crm.sdk.messages.addprivilegesrolerequest), [publicación](https://learn.microsoft.com/en-us/dotnet/api/microsoft.crm.sdk.messages.publishxmlrequest), [variables de entorno](https://learn.microsoft.com/en-us/power-apps/maker/data-platform/environmentvariables), [EnvironmentVariableDefinition](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/reference/entities/environmentvariabledefinition), [EnvironmentVariableValue](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/reference/entities/environmentvariablevalue).
