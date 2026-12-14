# Auditoría inicial · f3fb3ff

| Componente | Estado actual | Problema detectado | Acción |
|---|---|---|---|
| Raíz, Program.cs | net10.0, Configuration/Binder/Json 11.0.1, Dataverse.Client 1.2.27, YamlDotNet 18.1.1 | Sin dotnet preinstalado en el ejecutor | Instalar SDK y comprobar restore |
| Authentication, Models, Services/DataverseConnection, environments | ClientSecret, OAuth interactivo, variables y JSON local ignorado | CLI vuelca excepciones internas | Conservar proveedores y limitar errores |
| schemas, SchemaService | v1, un ejemplo | Validación en CLI, duplicados YAML | Separar validación offline |
| Solución y publisher | Solo referencia SolutionUniqueName | No comprueba prefijo ni existencia | Resolver antes de crear componentes |
| TableService | CreateEntity, propiedad de usuario, texto primario | Solo compara nombre | Revisar metadatos |
| MetadataFactory y ColumnService | String, Memo, Integer, Decimal, Money, DateTime, Boolean, File | Sin Choice ni comparación de configuración | Ampliar fábrica y diff |
| RelationshipService | 1:N y lookup con borrado restringido | Sin N:N ni comparación de extremos | Añadir mensaje y controles |
| Choices, claves, formularios, vistas, roles | Ausentes | Sin modelos ni ejecución | Añadir etapas dependientes |
| ProvisioningService | plan/apply, RetrieveAllEntities y RetrieveEntity | Lectura y escritura intercaladas, sin preflight remoto completo | Separar planificación y ejecución |
| Publicación | PublishXml de tablas tras apply | Sin comando independiente ni choices | Limitar por solución o esquema |
| tests | xUnit 2.9.3, runner 3.1.1, Test SDK 17.14.1 | Autenticación y carga básica | Añadir pruebas de motor y XML |
