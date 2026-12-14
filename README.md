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

Los servicios de metadatos (`SchemaService`, `MetadataFactory`, `TableService`, `ColumnService`, `RelationshipService` y `ProvisioningService`) trabajan contra `IOrganizationService` / `ServiceClient` y **desconocen qué modalidad de autenticación se ha usado**.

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
