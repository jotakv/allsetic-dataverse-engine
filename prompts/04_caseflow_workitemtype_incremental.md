# PROMPT 4 — CASEFLOW: INCORPORACIÓN INCREMENTAL DEL CHOICE `al_workitem.al_workitemtype`

## 1. Objetivo y fuentes de verdad

Actúa como arquitecto de Dataverse y desarrollador C# del repositorio `allsetic-dataverse-engine`. Completa la columna `workitemtype` de Work Item mediante un cambio compatible e idempotente, con catálogo funcional aprobado, tratamiento de datos existentes y evidencia de verificación.

Lee antes de modificar:

- [`docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md`](../docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md): §§10.7, 10.21, 10.22, 16, 17.4–17.5, 18.9, 19, 21 y 22; RN-26 y RN-28.
- `schemas/caseflow.yaml`, `CaseFlow_Dataverse_DataModel_Implementation_Report.md`, `Models/SchemaDefinition.cs`, servicios de Choices/columnas, `SchemaValidator`, pruebas de CaseFlow y ejemplos YAML.
- Si existen, `schemas/caseflow-ui.yaml` y los artefactos de validación del prompt 3.

La especificación §10.7 define `cf_workitemtype` como **Choice obligatorio, con categorías definidas por el proceso**. No proporciona el catálogo aprobado ni decide si es global o local. Usa `al_workitem.al_workitemtype` según el publisher del repositorio; no es una nueva tabla ni un sustituto de `workitemstatus` o `requesttype`.

El informe previo identifica esta columna como pendiente, pero verifica el estado actual. No presupongas que sigue ausente ni que sea la única diferencia funcional del modelo.

## 2. Decisiones funcionales y avance sin inventar datos

Busca primero en la conversación, documentación y decisiones aprobadas:

| Dato | Tratamiento |
|---|---|
| Catálogo | Etiquetas y significado de cada categoría, con idioma según `languageCode` (actualmente 1033). No deducirlo de ejemplos ni de estados técnicos. |
| Alcance | Global Choice si existe necesidad aprobada de compartir el catálogo entre columnas; Local Choice si pertenece solo a Work Item. Mostrarlo en formularios/vistas no exige un Choice global. |
| Obligatoriedad | Objetivo funcional `required: true` según §10.7. Una relajación requiere una decisión explícita, no se presenta como ambigüedad del documento. |
| Valor por defecto | Sin valor por defecto salvo decisión funcional explícita. Si se aprueba, debe ser una opción del catálogo. |
| Datos existentes | Regla para clasificar tareas antiguas, responsable de resolver casos ambiguos y estrategia de activación. No asignar una categoría arbitraria para rellenar nulos. |

Si falta el catálogo, pregunta de forma agrupada por etiquetas/significados aprobados y alcance global/local; solicita la regla de clasificación histórica solo si hay registros que la necesiten. No vuelvas a preguntar decisiones ya resueltas. No sugieras ejemplos como si fueran categorías oficiales.

Mientras se resuelve, continúa el inventario de solo lectura, análisis del motor, impacto en UI/validación y diseño del plan de migración. No cambies el YAML con opciones ficticias, no crees el Choice y no ejecutes la parte dependiente del cambio. Documenta qué falta y qué trabajo ya quedó preparado.

No sustituyas la columna por Text, no introduzcas un catálogo universal de procesos ni alteres retrospectivamente la semántica de expedientes cerrados (RN-26/RN-28).

## 3. Inventario y destino

Referencia del informe: `https://org63c8a319.crm4.dynamics.com`, perfil `--env allsetic`, solución no administrada `CaseFlow`, publisher `Allsetic`, prefijo `al`, option value prefix documentado `12091`. GUID de solución documentado: `0bc6ef74-5af6-f111-a2ce-6045bd8c2903`.

Comprueba antes de escribir:

1. Identidad del entorno, solución y publisher. Los GUID del informe no son portables entre entornos.
2. Metadatos de `al_workitem` y de `al_workitemtype`, si existe: tipo, alcance global/local, opciones, valores, RequiredLevel, default y pertenencia a solución.
3. Dependencias en formularios, vistas, plugins, integraciones y otras soluciones cuando estén disponibles.
4. Volumen de Work Items existentes y registros sin clasificación; distingue tareas activas e históricas. Usa recuentos/agregados sin extraer datos personales innecesarios.
5. Plan base del esquema antes de editar, para distinguir desviaciones previas del cambio solicitado.

Si la columna o el Choice ya existe y es compatible, reutilízalo. Si hay tipos, valores o semánticas incompatibles, registra el conflicto y prepara una solución compatible; no borres/recrees componentes ni conviertas local/global silenciosamente.

## 4. Implementación YAML y contrato de valores

Una vez aprobado el catálogo:

- **Global:** añade `workitemtype` en `choices:` con `displayName: Work Item Type`, `global: true` y opciones aprobadas; en la tabla `workitem`, añade `name: workitemtype`, `type: Choice`, `globalChoice: workitemtype` y `required: true`, salvo fase transitoria de migración documentada.
- **Local:** añade la columna con `type: Choice`, `options:` y la misma política de obligatoriedad. No añadas un Choice global redundante.
- Para opciones nuevas, sigue la convención del repositorio: declara `label` y omite `value`; verifica que el motor no lo sustituye por cero o un índice. Dataverse asignará los valores y deberán recuperarse tras la creación.
- Si el componente ya existe, conserva sus valores numéricos. No regeneres, reordenes con intención de renumerar ni reutilices valores para otro significado.
- Añade `defaultOption` únicamente si fue aprobado; resuélvelo contra la opción real, sin números inferidos.
- El prefijo del publisher no permite calcular valores. Registra el mapeo efectivo y conserva la identidad de opciones mediante el proceso ALM de soluciones entre entornos; no prometas los mismos valores si se crean independientemente.
- No cambies estados, relaciones, ownership, claves o columnas ajenas para hacer que el plan pase. Si el motor necesita una mejora, debe ser mínima, compatible y estar probada.

## 5. Obligatoriedad, datos existentes e integración

El objetivo funcional es que cada Work Item tenga un tipo válido. No des por hecho que `required: true` por sí solo impide escrituras inválidas desde todas las APIs; comprueba el RequiredLevel generado y coordina su validación efectiva con el prompt 3.

- Sin registros previos, crea directamente con la configuración objetivo.
- Con registros previos, prepara una secuencia revisable: introducir la columna, clasificar mediante reglas aprobadas, comprobar casos pendientes y activar obligatoriedad/validación. Puede requerir una fase temporal opcional; identifícala como transición, no como cumplimiento final.
- No uses un valor por defecto como sustituto de una clasificación histórica ni des por hecho que rellena registros existentes.
- No reescribas expedientes cerrados sin política de migración aprobada. Si quedan casos sin clasificación, decláralos y no marques el incremento como completo.
- El backfill debe ser idempotente, acotado y con recuentos antes/después, conflictos y procedimiento de recuperación. No lo ejecutes por la mera autorización para crear una columna si no está incluido en el alcance autorizado.
- Comprueba si el motor soporta cambios de RequiredLevel/default después de crear la columna. Si no, entrega el paso compatible necesario o una ampliación mínima; no prometas que `apply` lo hará automáticamente.
- Si existe UI del prompt 2, incorpora el campo en Main de Work Item y vistas pertinentes. Valida y planifica también `caseflow-ui.yaml`; no basta con editarlo después de desplegar solo el modelo. Conserva los IDs de componentes existentes.
- Si existe la capa del prompt 3, actualiza el contrato de creación/edición y tests de tipo obligatorio y valor válido. Si no existe, registra esa dependencia antes de afirmar cumplimiento por todos los canales.
- La capacidad offline no queda implementada por añadir este campo; si ya hay un perfil en uso, documenta y prueba su compatibilidad con el nuevo atributo sin ampliar el alcance móvil.

## 6. Pruebas y despliegue incremental

Actualiza las pruebas que excluyen deliberadamente `workitemtype`, sin debilitar las demás aserciones. Comprueba:

1. Columna Choice única en Work Item, catálogo exacto aprobado y alcance global/local correcto.
2. Nuevas opciones con valores sin asignar en YAML, default válido si existe y RequiredLevel conforme a la fase acordada.
3. Conservación de valores de un Choice preexistente, detección de conflictos y segunda ejecución sin cambios de contenido.
4. Compatibilidad con el resto del esquema/imports; UI y plugins si existen.
5. Validación efectiva y clasificación de registros existentes cuando formen parte del alcance.

Los conteos anteriores (12 tablas, 12 Global Choices, 31 relaciones, 4 keys, 145 columnas custom) son una referencia del informe. Deriva los esperados del inventario actual y del delta: una columna nueva y, solo en la variante global nueva, un Choice global adicional. No ajustes cifras a ciegas.

Ejecuta la suite del motor y validación offline con el runtime disponible, sin imponer WSL:

```powershell
dotnet run -- validate schemas/caseflow.yaml
dotnet run -- plan schemas/caseflow.yaml --env allsetic
```

Revisa el delta: solo columna/Choice previstos, o actualizaciones compatibles expresamente acordadas. Un `PUBLISH` no es una modificación inesperada del modelo. Cualquier otro cambio o `CONFLICT`/`UNSUPPORTED UPDATE` debe resolverse antes de aplicar.

Completa YAML, pruebas, plan y estrategia de datos antes de solicitar una autorización que aún falte. Respeta §§17.5/18.9: crear columnas y cambiar metadatos requiere el alcance autorizado en la sesión; no repitas una aprobación existente. Una autorización sobre el modelo no autoriza automáticamente migraciones, cambios de seguridad o producción.

Con el cambio autorizado:

```powershell
dotnet run -- apply schemas/caseflow.yaml --env allsetic
dotnet run -- plan schemas/caseflow.yaml --env allsetic
dotnet run -- verify schemas/caseflow.yaml --env allsetic
```

Usa `--approve-updates` solo si hay actualizaciones revisadas y autorizadas. Si también cambió UI, ejecuta su `validate`/`plan`/`apply` y comprobación posterior dentro del alcance autorizado. Recupera los metadatos necesarios cuando `verify` no cubra alguna propiedad.

Sin conexión o autorización, entrega artefactos locales y el plan disponible con despliegue/pruebas remotas pendientes; no inventes IDs, valores ni evidencia de ejecución.

## 7. Documentación y aceptación

Actualiza `CaseFlow_Dataverse_DataModel_Implementation_Report.md` conservando evidencia histórica y añadiendo una sección fechada para este incremento:

- Decisión de catálogo, significado de opciones, alcance global/local, obligatoriedad y default.
- Inventario actualizado, IDs y valores reales cuando se hayan verificado; pertenencia del atributo y, si procede, del Global Choice a `CaseFlow`.
- Delta aplicado, estado de datos históricos, migración ejecutada o pendiente y resultados de tests/planes.
- Cambios en UI/validación, dependencias, límites y procedimiento de recuperación sin borrado automático de la columna.

Retira la columna de pendientes de despliegue únicamente tras verificarla en Dataverse. Conserva pendientes separados de clasificación histórica, validación por servidor o UI si todavía existen.

El incremento completo exige: Choice con catálogo aprobado, valores estables, integración coherente, obligatoriedad efectiva conforme al alcance, tratamiento autorizado de datos antiguos, reejecución sin cambios y evidencia real. Distingue **implementado localmente**, **desplegado**, **datos adaptados** y **probado**; no presentes una columna creada como garantía de que todo el modelo funcional está completo.
