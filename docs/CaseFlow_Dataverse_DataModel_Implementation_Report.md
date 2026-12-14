# CaseFlow — Dataverse Data Model Implementation Report

**Fecha de ejecución:** 2026-12-14  
**Herramienta ejecutada:** `allsetic-dataverse-engine` (.NET 10, YAML + `Microsoft.PowerPlatform.Dataverse.Client 1.2.27`)  
**Definición declarativa:** [`schemas/caseflow.yaml`](schemas/caseflow.yaml)

---

## A. Entorno y solución verificados

| Propiedad | Valor real verificado en Dataverse |
| --- | --- |
| **Environment URL** | `https://org63c8a319.crm4.dynamics.com` |
| **Environment ID (referencia)** | `6c009fef-028f-e06d-a1c2-04c2ff749441` |
| **Organization ID** | `415e70d7-c1f4-f111-a5e0-000d3a3a0271` |
| **Solution Display Name** | `CaseFlow` |
| **Solution Unique Name** | `CaseFlow` |
| **Solution ID** | `0bc6ef74-5af6-f111-a2ce-6045bd8c2903` |
| **Solution Type** | Unmanaged (`IsManaged = False`) |
| **Publisher** | `Allsetic` |
| **Publisher Customization Prefix** | `al` |
| **Publisher Option Value Prefix** | `12091` |
| **Modo de autenticación usado** | `ClientSecret` (`--env allsetic`) |

---

## B. Inventario de tablas (12/12 en solución `CaseFlow`)

| # | Display Name | Logical Name | Ownership | Primary ID | Primary Name | Columnas custom | En `CaseFlow` | Estado | MetadataId |
| --- | --- | --- | --- | --- | --- | ---: | :---: | --- | --- |
| 1 | Request Type | `al_requesttype` | `OrganizationOwned` | `al_requesttypeid` | `al_name` | 15 | Sí | Reutilizada + completada (+3 cols) | `e612e200-def6-f111-a2ce-6045bd8c2903` |
| 2 | Request | `al_request` | `UserOwned` | `al_requestid` | `al_name` | 16 | Sí | Reutilizada + completada (+7 cols, +1 key) | `cb7d9119-def6-f111-a2ce-6045bd8c2903` |
| 3 | Assignment | `al_assignment` | `OrganizationOwned` | `al_assignmentid` | `al_name` | 13 | Sí | Creada | `77f6b53a-e2f7-f111-a2ce-6045bd8c2903` |
| 4 | Work Item | `al_workitem` | `UserOwned` | `al_workitemid` | `al_name` | 13 | Sí | Creada | `5f76ae40-e2f7-f111-a2ce-6045bd8c2903` |
| 5 | Work Report | `al_workreport` | `UserOwned` | `al_workreportid` | `al_name` | 12 | Sí | Creada | `054da14d-e2f7-f111-a2ce-6045bd8c2903` |
| 6 | Review | `al_review` | `OrganizationOwned` | `al_reviewid` | `al_name` | 7 | Sí | Creada | `cde1a053-e2f7-f111-a2ce-6045bd8c2903` |
| 7 | Resolution | `al_resolution` | `OrganizationOwned` | `al_resolutionid` | `al_name` | 13 | Sí | Creada | `8ffedb59-e2f7-f111-a2ce-6045bd8c2903` |
| 8 | Status History | `al_statushistory` | `OrganizationOwned` | `al_statushistoryid` | `al_name` | 13 | Sí | Creada | `67ffdb59-e2f7-f111-a2ce-6045bd8c2903` |
| 9 | Information Request | `al_informationrequest` | `UserOwned` | `al_informationrequestid` | `al_name` | 10 | Sí | Creada | `146cfa5f-e2f7-f111-a2ce-6045bd8c2903` |
| 10 | Information Response | `al_informationresponse` | `UserOwned` | `al_informationresponseid` | `al_name` | 6 | Sí | Creada | `0e6cf565-e2f7-f111-a2ce-6045bd8c2903` |
| 11 | Communication Log | `al_communicationlog` | `OrganizationOwned` | `al_communicationlogid` | `al_name` | 16 | Sí | Creada | `0c6ff565-e2f7-f111-a2ce-6045bd8c2903` |
| 12 | Assignment Rule | `al_assignmentrule` | `OrganizationOwned` | `al_assignmentruleid` | `al_name` | 11 | Sí | Creada | `27ddf46b-e2f7-f111-a2ce-6045bd8c2903` |

*Total de columnas personalizadas verificadas (incluyendo Primary Name y Lookups): **145**.*

---

## C. Inventario de columnas por tabla

### 1. `al_requesttype` (15 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (100) | ApplicationRequired | Primary Name |
| `al_code` | Code | String (50) | ApplicationRequired | Alternate Key (`al_requesttype_code_key`) |
| `al_description` | Description | Memo (4000) | None | — |
| `al_isactive` | Isactive | Boolean | ApplicationRequired | Preexistente reutilizada |
| `al_portalenabled` | Portalenabled | Boolean | ApplicationRequired | Preexistente reutilizada |
| `al_requirestechnicalwork` | Requirestechnicalwork | Boolean | ApplicationRequired | Preexistente reutilizada |
| `al_requiresfinaldecision` | Requiresfinaldecision | Boolean | ApplicationRequired | Preexistente reutilizada |
| `al_allowsadditionalinfo` | Allowsadditionalinfo | Boolean | ApplicationRequired | Preexistente reutilizada |
| `al_offlineeligible` | Offlineeligible | Boolean | ApplicationRequired | Preexistente reutilizada |
| `al_defaultpriority` | Defaultpriority | Picklist | ApplicationRequired | Global Choice `al_priority` (Default: `120910001` Normal) |
| `al_defaultofficerteamid` | Default Officer Team | Lookup | None | Target: `team` |
| `al_defaultapproverteamid` | Default Approver Team | Lookup | None | Target: `team` |
| `al_sortorder` | Sortorder | Integer | None | Preexistente reutilizada |
| `al_validfrom` | Valid From | DateTime | None | `DateOnly` |
| `al_validto` | Valid To | DateTime | None | `DateOnly` |

### 2. `al_request` (16 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_requestnumber` | Request Number | String (100, Autonumber) | None | `AutoNumberFormat = CF-{SEQNUM:6}`, Alternate Key |
| `al_requesttypeid` | Request Type | Lookup | ApplicationRequired | Target: `al_requesttype` |
| `al_applicantcontactid` | Applicant Contact | Lookup | None | Target: `contact` |
| `al_applicantaccountid` | Applicant Account | Lookup | None | Target: `account` |
| `al_description` | Description | Memo (4000) | ApplicationRequired | — |
| `al_requeststatus` | Requeststatus | Picklist | ApplicationRequired | Global Choice `al_requeststatus` (Default: `120910000` Draft) |
| `al_priority` | Priority | Picklist | ApplicationRequired | Global Choice `al_priority` (Default: `120910001` Normal) |
| `al_sourcechannel` | Sourcechannel | Picklist | ApplicationRequired | Global Choice `al_channel` |
| `al_routingkey` | Routingkey | String (100) | None | — |
| `al_receivedon` | Received On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_submittedon` | Submitted On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_laststatuschangedon` | Last Status Changed On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_resolvedon` | Resolved On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_closedon` | Closed On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_externalreference` | Externalreference | String (100) | None | — |

### 3. `al_assignment` (13 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_requestid` | Request | Lookup | ApplicationRequired | Target: `al_request` |
| `al_workitemid` | Work Item | Lookup | None | Target: `al_workitem` |
| `al_assignmentrole` | Assignment Role | Picklist | None | Global Choice `al_assignmentrole` |
| `al_assigneeuserid` | Assignee User | Lookup | None | Target: `systemuser` |
| `al_assigneeteamid` | Assignee Team | Lookup | None | Target: `team` |
| `al_assignedbyuserid` | Assigned By User | Lookup | None | Target: `systemuser` |
| `al_assignedon` | Assigned On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_endedon` | Ended On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_assignmentstatus` | Assignment Status | Picklist | None | Global Choice `al_assignmentstatus` |
| `al_reason` | Reason | Memo (4000) | None | — |
| `al_assignmentkey` | Assignment Key | String (200) | None | — |
| `al_sequence` | Sequence | Integer | None | — |

### 4. `al_workitem` (13 columnas custom; `al_workitemtype` pendiente)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_requestid` | Request | Lookup | ApplicationRequired | Target: `al_request` |
| `al_description` | Description | Memo (4000) | None | — |
| `al_workitemstatus` | Work Item Status | Picklist | None | Global Choice `al_workitemstatus` |
| `al_priority` | Priority | Picklist | None | Global Choice `al_priority` |
| `al_assignedon` | Assigned On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_startedon` | Started On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_dueon` | Due On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_submittedon` | Submitted On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_completedon` | Completed On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_offlineeligible` | Offline Eligible | Boolean | None | — |
| `al_sequence` | Sequence | Integer | None | — |
| `al_requiresreview` | Requires Review | Boolean | None | — |

### 5. `al_workreport` (12 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_workitemid` | Work Item | Lookup | ApplicationRequired | Target: `al_workitem` (parte de Alternate Key) |
| `al_versionnumber` | Version Number | Integer | ApplicationRequired | Parte de Alternate Key |
| `al_reportstatus` | Report Status | Picklist | None | Global Choice `al_reportstatus` |
| `al_result` | Result | Picklist | None | Global Choice `al_workresult` |
| `al_summary` | Summary | String (250) | None | — |
| `al_findings` | Findings | Memo (4000) | None | — |
| `al_recommendation` | Recommendation | Memo (4000) | None | — |
| `al_authoruserid` | Author User | Lookup | None | Target: `systemuser` |
| `al_submittedon` | Submitted On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_supersedesreportid` | Supersedes Report | Lookup | None | Self-lookup: `al_workreport` |
| `al_clientoperationid` | Client Operation ID | String (100) | None | — |

### 6. `al_review` (7 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_workreportid` | Work Report | Lookup | ApplicationRequired | Target: `al_workreport` |
| `al_reviewdecision` | Review Decision | Picklist | None | Global Choice `al_reviewdecision` |
| `al_revieweruserid` | Reviewer User | Lookup | None | Target: `systemuser` |
| `al_comments` | Comments | Memo (4000) | None | — |
| `al_returnreason` | Return Reason | Memo (4000) | None | — |
| `al_reviewedon` | Reviewed On | DateTime | None | `DateAndTime` (`UserLocal`) |

### 7. `al_resolution` (13 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_requestid` | Request | Lookup | ApplicationRequired | Target: `al_request` |
| `al_decision` | Decision | Picklist | None | Global Choice `al_decision` |
| `al_reason` | Reason | Memo (4000) | None | — |
| `al_publicmessage` | Public Message | Memo (4000) | None | — |
| `al_internalnotes` | Internal Notes | Memo (4000) | None | — |
| `al_decidedbyuserid` | Decided By User | Lookup | None | Target: `systemuser` |
| `al_decidedon` | Decided On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_effectivefrom` | Effective From | DateTime | None | `DateOnly` |
| `al_effectiveto` | Effective To | DateTime | None | `DateOnly` |
| `al_versionnumber` | Version Number | Integer | None | — |
| `al_iscurrent` | Is Current | Boolean | None | — |
| `al_supersedesresolutionid` | Supersedes Resolution | Lookup | None | Self-lookup: `al_resolution` |

### 8. `al_statushistory` (13 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_requestid` | Request | Lookup | ApplicationRequired | Target: `al_request` |
| `al_fromstatus` | From Status | Picklist | None | Global Choice `al_requeststatus` |
| `al_tostatus` | To Status | Picklist | None | Global Choice `al_requeststatus` |
| `al_action` | Action | String (100) | None | — |
| `al_reason` | Reason | Memo (4000) | None | — |
| `al_actoruserid` | Actor User | Lookup | None | Target: `systemuser` |
| `al_actorcontactid` | Actor Contact | Lookup | None | Target: `contact` |
| `al_actorchannel` | Actor Channel | Picklist | None | Global Choice `al_channel` |
| `al_changedon` | Changed On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_correlationid` | Correlation ID | String (100) | None | — |
| `al_operationkey` | Operation Key | String (200) | None | — |
| `al_sequence` | Sequence | Integer | None | — |

### 9. `al_informationrequest` (10 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_requestid` | Request | Lookup | ApplicationRequired | Target: `al_request` |
| `al_question` | Question | Memo (4000) | None | — |
| `al_reason` | Reason | Memo (4000) | None | — |
| `al_publicinstruction` | Public Instruction | Memo (4000) | None | — |
| `al_requestedbyuserid` | Requested By User | Lookup | None | Target: `systemuser` |
| `al_requestedon` | Requested On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_dueon` | Due On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_informationstatus` | Information Status | Picklist | None | Global Choice `al_informationstatus` |
| `al_closedon` | Closed On | DateTime | None | `DateAndTime` (`UserLocal`) |

### 10. `al_informationresponse` (6 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_informationrequestid` | Information Request | Lookup | ApplicationRequired | Target: `al_informationrequest` |
| `al_respondercontactid` | Responder Contact | Lookup | None | Target: `contact` |
| `al_response` | Response | Memo (4000) | None | — |
| `al_submittedon` | Submitted On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_submissionchannel` | Submission Channel | Picklist | None | Global Choice `al_channel` |

### 11. `al_communicationlog` (16 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_requestid` | Request | Lookup | ApplicationRequired | Target: `al_request` |
| `al_eventtype` | Event Type | Picklist (Local) | None | `Submitted(120910000)`, `Assigned(120910001)`, `InformationRequested(120910002)`, `Resolved(120910003)`, `Closed(120910004)` |
| `al_channel` | Channel | Picklist | None | Global Choice `al_channel` |
| `al_recipientcontactid` | Recipient Contact | Lookup | None | Target: `contact` |
| `al_recipientemail` | Recipient Email | String (200, Email) | None | `Format = Email` |
| `al_templatecode` | Template Code | String (100) | None | — |
| `al_idempotencykey` | Idempotency Key | String (200) | ApplicationRequired | Alternate Key (`al_comm_idempotency_key`) |
| `al_deliverystatus` | Delivery Status | Picklist | None | Global Choice `al_deliverystatus` |
| `al_attemptcount` | Attempt Count | Integer | None | — |
| `al_lastattempton` | Last Attempt On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_senton` | Sent On | DateTime | None | `DateAndTime` (`UserLocal`) |
| `al_externalmessageid` | External Message ID | String (200) | None | — |
| `al_errorcategory` | Error Category | Picklist (Local) | None | `Transient(120910000)`, `Functional(120910001)`, `Authorization(120910002)`, `Contract(120910003)`, `Unknown(120910004)` |
| `al_errordetail` | Error Detail | Memo (4000) | None | — |
| `al_correlationid` | Correlation ID | String (100) | None | — |

### 12. `al_assignmentrule` (11 columnas custom)
| Logical Name | Display Name | Tipo Dataverse | Required | Detalle / Target / Choice |
| --- | --- | --- | --- | --- |
| `al_name` | Name | String (150) | ApplicationRequired | Primary Name |
| `al_requesttypeid` | Request Type | Lookup | ApplicationRequired | Target: `al_requesttype` |
| `al_assignmentrole` | Assignment Role | Picklist | None | Global Choice `al_assignmentrole` |
| `al_routingkey` | Routing Key | String (100) | None | — |
| `al_targetuserid` | Target User | Lookup | None | Target: `systemuser` |
| `al_targetteamid` | Target Team | Lookup | None | Target: `team` |
| `al_sortorder` | Sort Order | Integer | None | — |
| `al_isactive` | Is Active | Boolean | None | — |
| `al_validfrom` | Valid From | DateTime | None | `DateOnly` |
| `al_validto` | Valid To | DateTime | None | `DateOnly` |
| `al_description` | Description | Memo (4000) | None | — |

---

## D. Relaciones 1:N verificadas (31/31)

Ninguna relación utiliza eliminación en cascada (`Cascade`). Todas las relaciones custom-a-custom y Contact/Account utilizan `Restrict`; los lookups a `systemuser`, `team` (nuevos) y self-lookups utilizan `RemoveLink`.

| Schema Name | Tabla padre | Tabla hija | Lookup | Delete Behavior |
| --- | --- | --- | --- | --- |
| `al_team_requesttype_defaultofficer` | `team` | `al_requesttype` | `al_defaultofficerteamid` | `Restrict` *(preexistente)* |
| `al_team_requesttype_defaultapprover` | `team` | `al_requesttype` | `al_defaultapproverteamid` | `Restrict` *(preexistente)* |
| `al_requesttype_request` | `al_requesttype` | `al_request` | `al_requesttypeid` | `Restrict` |
| `al_contact_request_applicant` | `contact` | `al_request` | `al_applicantcontactid` | `Restrict` |
| `al_account_request_applicant` | `account` | `al_request` | `al_applicantaccountid` | `Restrict` |
| `al_request_assignment` | `al_request` | `al_assignment` | `al_requestid` | `Restrict` |
| `al_workitem_assignment` | `al_workitem` | `al_assignment` | `al_workitemid` | `Restrict` |
| `al_systemuser_assignment_assignee` | `systemuser` | `al_assignment` | `al_assigneeuserid` | `RemoveLink` |
| `al_team_assignment_assignee` | `team` | `al_assignment` | `al_assigneeteamid` | `RemoveLink` |
| `al_systemuser_assignment_assignedby` | `systemuser` | `al_assignment` | `al_assignedbyuserid` | `RemoveLink` |
| `al_request_workitem` | `al_request` | `al_workitem` | `al_requestid` | `Restrict` |
| `al_workitem_workreport` | `al_workitem` | `al_workreport` | `al_workitemid` | `Restrict` |
| `al_systemuser_workreport_author` | `systemuser` | `al_workreport` | `al_authoruserid` | `RemoveLink` |
| `al_workreport_supersedes_workreport` | `al_workreport` | `al_workreport` | `al_supersedesreportid` | `RemoveLink` |
| `al_workreport_review` | `al_workreport` | `al_review` | `al_workreportid` | `Restrict` |
| `al_systemuser_review_reviewer` | `systemuser` | `al_review` | `al_revieweruserid` | `RemoveLink` |
| `al_request_resolution` | `al_request` | `al_resolution` | `al_requestid` | `Restrict` |
| `al_systemuser_resolution_decidedby` | `systemuser` | `al_resolution` | `al_decidedbyuserid` | `RemoveLink` |
| `al_resolution_supersedes_resolution` | `al_resolution` | `al_resolution` | `al_supersedesresolutionid` | `RemoveLink` |
| `al_request_statushistory` | `al_request` | `al_statushistory` | `al_requestid` | `Restrict` |
| `al_systemuser_statushistory_actor` | `systemuser` | `al_statushistory` | `al_actoruserid` | `RemoveLink` |
| `al_contact_statushistory_actor` | `contact` | `al_statushistory` | `al_actorcontactid` | `Restrict` |
| `al_request_informationrequest` | `al_request` | `al_informationrequest` | `al_requestid` | `Restrict` |
| `al_systemuser_informationrequest_requestedby` | `systemuser` | `al_informationrequest` | `al_requestedbyuserid` | `RemoveLink` |
| `al_informationrequest_informationresponse` | `al_informationrequest` | `al_informationresponse` | `al_informationrequestid` | `Restrict` |
| `al_contact_informationresponse_responder` | `contact` | `al_informationresponse` | `al_respondercontactid` | `Restrict` |
| `al_request_communicationlog` | `al_request` | `al_communicationlog` | `al_requestid` | `Restrict` |
| `al_contact_communicationlog_recipient` | `contact` | `al_communicationlog` | `al_recipientcontactid` | `Restrict` |
| `al_requesttype_assignmentrule` | `al_requesttype` | `al_assignmentrule` | `al_requesttypeid` | `Restrict` |
| `al_systemuser_assignmentrule_target` | `systemuser` | `al_assignmentrule` | `al_targetuserid` | `RemoveLink` |
| `al_team_assignmentrule_target` | `team` | `al_assignmentrule` | `al_targetteamid` | `RemoveLink` |

---

## E. Global Choices (12/12) y Local Choices (2/2)

Todos los valores numéricos fueron generados y administrados automáticamente por Dataverse con el prefijo del publisher `Allsetic` (`12091`).

| Logical Name | Tipo | En `CaseFlow` | MetadataId | Opciones (etiqueta y valor asignado por Dataverse) |
| --- | --- | :---: | --- | --- |
| `al_requeststatus` | Global | Sí | `8dc1ecf6-ddf6-f111-a2ce-6045bd8c2903` | Draft (`120910000`), Submitted (`120910001`), Assigned to Officer (`120910002`), In Review (`120910003`), More Information Required (`120910004`), Assigned to Technician (`120910005`), In Progress (`120910006`), Work Completed (`120910007`), Returned to Technician (`120910008`), Pending Final Decision (`120910009`), Approved (`120910010`), Rejected (`120910011`), Closed (`120910012`) |
| `al_priority` | Global | Sí | `a410e200-def6-f111-a2ce-6045bd8c2903` | Low (`120910000`), Normal (`120910001`), High (`120910002`), Urgent (`120910003`) |
| `al_assignmentrole` | Global | Sí | `0ddef46b-e2f7-f111-a2ce-6045bd8c2903` | Officer (`120910000`), Technician (`120910001`), Approver (`120910002`), Reviewer (`120910003`) |
| `al_assignmentstatus` | Global | Sí | `98a7f471-e2f7-f111-a2ce-6045bd8c2903` | Active (`120910000`), Completed (`120910001`), Superseded (`120910002`), Cancelled (`120910003`) |
| `al_workitemstatus` | Global | Sí | `b4a7f471-e2f7-f111-a2ce-6045bd8c2903` | Pending (`120910000`), Assigned (`120910001`), In Progress (`120910002`), Submitted (`120910003`), Returned (`120910004`), Accepted (`120910005`), Cancelled (`120910006`) |
| `al_reportstatus` | Global | Sí | `d3a7f471-e2f7-f111-a2ce-6045bd8c2903` | Draft (`120910000`), Submitted (`120910001`), Accepted (`120910002`), Superseded (`120910003`) |
| `al_workresult` | Global | Sí | `eda7f471-e2f7-f111-a2ce-6045bd8c2903` | Positive (`120910000`), Negative (`120910001`), Conditional (`120910002`), Inconclusive (`120910003`) |
| `al_reviewdecision` | Global | Sí | `01a8f471-e2f7-f111-a2ce-6045bd8c2903` | Accepted (`120910000`), Returned for Correction (`120910001`) |
| `al_decision` | Global | Sí | `1ca8f471-e2f7-f111-a2ce-6045bd8c2903` | Approved (`120910000`), Rejected (`120910001`) |
| `al_informationstatus` | Global | Sí | `32a8f471-e2f7-f111-a2ce-6045bd8c2903` | Open (`120910000`), Responded (`120910001`), Cancelled (`120910002`), Expired (`120910003`) |
| `al_deliverystatus` | Global | Sí | `49a8f471-e2f7-f111-a2ce-6045bd8c2903` | Pending (`120910000`), Processing (`120910001`), Sent (`120910002`), Failed (`120910003`), Suppressed (`120910004`) |
| `al_channel` | Global | Sí | `a910e200-def6-f111-a2ce-6045bd8c2903` | Power Pages (`120910000`), Model-driven App (`120910001`), Canvas App (`120910002`), Power Automate (`120910003`), Integration (`120910004`), Administration (`120910005`) |
| `al_communicationlog.al_eventtype` | Local Choice | Sí (en tabla) | — | Submitted (`120910000`), Assigned (`120910001`), InformationRequested (`120910002`), Resolved (`120910003`), Closed (`120910004`) |
| `al_communicationlog.al_errorcategory` | Local Choice | Sí (en tabla) | — | Transient (`120910000`), Functional (`120910001`), Authorization (`120910002`), Contract (`120910003`), Unknown (`120910004`) |

---

## F. Alternate Keys verificadas (4/4 `Active`)

| Tabla | Logical Name | Columnas | Estado real en Dataverse |
| --- | --- | --- | --- |
| `al_requesttype` | `al_requesttype_code_key` | `al_code` | **`Active`** *(preexistente reutilizada)* |
| `al_request` | `al_req_number_key` | `al_requestnumber` | **`Active`** |
| `al_workreport` | `al_wr_item_ver_key` | `al_workitemid` + `al_versionnumber` | **`Active`** |
| `al_communicationlog` | `al_comm_idempotency_key` | `al_idempotencykey` | **`Active`** |

---

## G. Componentes pendientes y reglas server-side

### Componentes intencionadamente omitidos
1. **Columna `al_workitem.al_workitemtype` (Choice):** pendiente porque la especificación funcional todavía no define sus opciones. No se han inventado categorías ni se ha sustituido por `Text`.
2. **4 tablas condicionales (no creadas):**
   - `al_workitemhistory`: evaluar primero Dataverse Auditing.
   - `al_documentrecord`: pendiente de definir almacenamiento y política documental.
   - `al_licensedetails`: faltan datos definitivos del formulario de licencias.
   - `al_automationoperation`: depende del diseño definitivo de la orquestación.

### Reglas de integridad que requieren lógica server-side posterior (Plugins / Custom APIs)
Las Alternate Keys y Lookups del modelo de datos **no garantizan por sí solos** las siguientes reglas, que deberán implementarse en el siguiente incremento:
- Exactamente uno de `al_assigneeuserid` o `al_assigneeteamid` informado en `al_assignment`.
- Exactamente uno de `al_targetuserid` o `al_targetteamid` informado en `al_assignmentrule`.
- Vinculación obligatoria a `al_workitem` para asignaciones técnicas y conservación de históricos en reasignaciones.
- Una sola resolución vigente (`al_iscurrent = true`) por `al_request`.
- Una sola asignación activa por ámbito y rol.
- Inmutabilidad de `al_workreport` una vez enviado (solo nuevas versiones).
- Control de concurrencia optimista (`RowVersion` / ETag) en transiciones críticas de estado.

---

## H. Incidencias y observaciones de la ejecución

- **Componentes preexistentes reutilizados sin sobrescritura:** al ejecutar el `plan` inicial se detectó que `al_requesttype`, `al_request`, 3 Global Choices (`al_requeststatus`, `al_priority`, `al_channel`), 5 relaciones y la Alternate Key `al_requesttype_code_key` ya existían en `CaseFlow` con `DisplayName` sin espacios en algunas columnas (`Isactive`, `Requeststatus`, etc.). Se alineó `schemas/caseflow.yaml` a esos nombres para preservar el modelo existente de forma estrictamente aditiva e idempotente.
- **Ampliación del motor C# sobre PR #1 (`e7c7dfc`):** se integraron de forma retrocompatible `Ownership`, `PrimaryNameMaxLength`/`PrimaryNameDisplayName`/`PrimaryNameRequired`, `Autonumber`, `Email`, `DateTime` (`DateOnly` / `DateAndTime`), Global Choices con valores autogenerados por Dataverse, Local Choices, `DefaultOption`, lookups a tablas estándar y self-lookups, y el comando `verify`.

---

## I. Evidencias de ejecución y pruebas

1. **Pruebas unitarias (`dotnet test` en WSL 2 / .NET 10):**
   - `Passed! - Failed: 0, Passed: 36, Skipped: 0, Total: 36` (`AuthenticationTests`, `EngineTests` y `CaseFlowEngineTests`, incluyendo validación offline de `schemas/caseflow.yaml`, `schemas/schema.yaml` y todos los ejemplos).
2. **Aprovisionamiento real (`dotnet run -- apply schemas/caseflow.yaml --env allsetic`):**
   - `Completed 137/137 operations` (exit code `0`), incluyendo creación de las 10 tablas faltantes, 9 Global Choices, columnas faltantes, 26 relaciones, activación a `Active` de las 3 nuevas Alternate Keys y publicación (`PublishXmlRequest`) de `CaseFlow`.
3. **Verificación de idempotencia (`dotnet run -- plan schemas/caseflow.yaml --env allsetic` tras `apply`):**
   - Exit code `0`: 100 % `[EXISTS]` / `[NO CHANGE]` en todas las tablas, Global Choices, columnas, relaciones y las 4 Alternate Keys (`0` conflictos, `0` creaciones pendientes).
4. **Verificación directa de metadatos (`dotnet run -- verify schemas/caseflow.yaml --env allsetic`):**
   - Exit code `0`: 12/12 tablas y 12/12 Global Choices confirmadas con `InSolution=True` dentro de `CaseFlow` (`0bc6ef74-5af6-f111-a2ce-6045bd8c2903`) y 4/4 Alternate Keys en estado `Active`.

---

## J. Próximo paso recomendado

1. **Modelo de seguridad declarativo en `schemas/caseflow-security.yaml`** (aprovechando `RoleService` ya disponible en el motor): definir los Security Roles por actor (Officer, Technician, Approver, Reviewer, Portal/Integration) respetando `OrganizationOwned` vs `UserOwned`.
2. **Formularios y vistas base** (`forms:` / `views:` en YAML) para revisión funcional de cada entidad en la Model-driven App.
3. **Validación server-side (Plugins / Custom APIs)** para las invariantes de negocio (exclusividad usuario/equipo en `al_assignment` y `al_assignmentrule`, resolución vigente única, máquina de estados de `al_request` con escritura atómica en `al_statushistory` y control de concurrencia).
4. **Definición de opciones de `al_workitemtype`** para incorporarlo en `schemas/caseflow.yaml` y aplicarlo de forma incremental.
