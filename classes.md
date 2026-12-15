# Диаграмма классов приложения (lab05)

```mermaid
classDiagram
    direction TB

    class ApplicationView {
        +chooseOrganization(appType, placeOfStay) Organization
        +showSubmissionResult(response)
        +showApplication(application, history)
    }

    class ApplicationController {
        +register(phone, code, profile) Session
        +login(phone, code) Session
        +listOrganizations(appType, placeOfStay) List~Organization~
        +submitApplication(dto) HttpResponse
        +listApplications() List~Application~
        +getApplication(appId) Application
        +getHistory(appId) List~StatusHistoryEntry~
        +requestCorrection(appId, reason)
        +submitCorrection(appId, requestId, dto)
        +publishMedicalResult(appId, result)
        +issuePolicy(appId, policy)
    }

    class AuthService {
        +register(phone, code, profile) Session
        +login(phone, code) Session
        -verifySmsCode(phone, code) bool
    }

    class ApplicationService {
        +listOrganizations(appType, placeOfStay) List~Organization~
        +createApplication(dto) CreationResult
        +listApplications() List~Application~
        +getApplication(appId) Application
        +getHistory(appId) List~StatusHistoryEntry~
        +requestCorrection(appId, reason)
        +submitCorrection(appId, requestId, dto)
        +publishMedicalResult(appId, result)
        +issuePolicy(appId, policy)
        -checkOrgTypeMatchesAppType(orgType, appType) bool
    }

    class ApplicationValidator {
        +validate(dto) ValidationResult
        +validateCorrection(application, dto) ValidationResult
        +isInsuranceApplicable(citizenship, hasExistingPolicy) bool
    }

    class DeadlineService {
        +determineApplicableItem(entryDate, entryPurpose, stayDurationDays, workAuthorizationApplicationDate) DeadlineInfo
        +isMedicalResultLate(issueDate, deadline) bool
        +isPolicyIssuedBeforeWork(issuedAt, plannedWorkStartAt) bool
    }

    class DeadlineInfo {
        +String applicableItem
        +String alternative
        +Date dueDate
        +bool overdue
    }

    class CreationResult {
        +int appId
        +DeadlineInfo deadline
        +List~String~ errors
        +created(appId, deadline) CreationResult$
        +rejected(errors) CreationResult$
        +rejectedOrgType(orgId, appType) CreationResult$
    }

    class StatusHistoryService {
        +record(appId, status, initiator, comment) StatusHistoryEntry
        +listByApplication(appId) List~StatusHistoryEntry~
    }

    class UserRepository {
        <<interface>>
        +findByPhone(phone) User
        +save(user) User
        +findActiveEmployments(userId) List~Employee~
    }

    class OrganizationRepository {
        <<interface>>
        +findById(orgId) Organization
        +findAvailable(appType, placeOfStay) List~Organization~
    }

    class ApplicationRepository {
        <<interface>>
        +findById(appId) Application
        +findByApplicant(userId) List~Application~
        +findByOrganization(orgId) List~Application~
        +save(application) Application
    }

    class DocumentRepository {
        <<interface>>
        +saveAll(appId, documents) List~Document~
    }

    class User {
        -int userId
        -String phone
        -String fullName
        -String citizenship
        -DateTime createdAt
    }

    class Employee {
        -int employeeId
        -String position
        -bool isActive
        +canHandle(organization) bool
    }

    class Organization {
        -int orgId
        -OrganizationType orgType
        -String name
        -String address
        -String serviceArea
        +serves(placeOfStay) bool
    }

    class Application {
        -int appId
        -ApplicationType appType
        -ApplicationStatus currentStatus
        -String placeOfStay
        -Date entryDate
        -EntryPurpose entryPurpose
        -int stayDurationDays
        -Date workAuthorizationApplicationDate
        -bool hasExistingPolicy
        -DateTime plannedWorkStartAt
        -DateTime createdAt
        +belongsTo(userId) bool
        +requestCorrection(employee, reason) RequestForDocs
        +applyCorrection(requestId, dto)
        +publishMedicalResult(result)
        +issuePolicy(policy)
    }

    class RequestForDocs {
        -int requestId
        -String reason
        -DateTime createdAt
        -bool isResolved
        +resolve()
    }

    class Document {
        -int docId
        -String docType
        -String fileUrl
        -DateTime uploadedAt
    }

    class StatusHistoryEntry {
        -int historyId
        -ApplicationStatus status
        -InitiatorType initiatorType
        -DateTime changedAt
        -String comment
    }

    class MedicalResult {
        -int resultId
        -Date issueDate
        -bool noDrugAddiction
        -bool noInfectiousDiseasesDangerousToOthers
        -bool noHiv
        -String comments
        +isValid() bool
    }

    class InsurancePolicy {
        -int policyId
        -String policyNumber
        -PolicyType policyType
        -DateTime issuedAt
        -Date validFrom
        -Date validTo
        +coversOn(date) bool
    }

    ApplicationView ..> ApplicationController
    ApplicationController ..> AuthService
    ApplicationController ..> ApplicationService
    AuthService ..> UserRepository
    ApplicationService ..> ApplicationValidator
    ApplicationService ..> DeadlineService
    ApplicationService ..> StatusHistoryService
    ApplicationService ..> OrganizationRepository
    ApplicationService ..> ApplicationRepository
    ApplicationService ..> DocumentRepository
    ApplicationService ..> CreationResult
    DeadlineService ..> DeadlineInfo
    CreationResult "1" --> "0..1" DeadlineInfo : сведения о сроке
    OrganizationRepository ..> Organization
    ApplicationRepository ..> Application
    DocumentRepository ..> Document
    StatusHistoryService ..> StatusHistoryEntry
    UserRepository ..> User
    UserRepository ..> Employee

    User "1" <-- "0..*" Employee : учётная запись
    Organization "1" <-- "0..*" Employee : место работы
    User "1" <-- "0..*" Application : подал
    Organization "1" <-- "0..*" Application : обрабатывает
    Application "1" *-- "1..*" StatusHistoryEntry : история
    Application "1" *-- "0..*" Document : вложения
    Application "1" *-- "0..*" RequestForDocs : запросы
    Application "1" *-- "0..1" MedicalResult : заключение
    Application "1" *-- "0..1" InsurancePolicy : полис
    RequestForDocs "0..1" <-- "0..*" Document : ответ на запрос
    Employee "1" <-- "0..*" RequestForDocs : запросил
    Employee "1" <-- "0..*" MedicalResult : оформил
    Employee "1" <-- "0..*" InsurancePolicy : выдал
    User "1" <-- "0..*" Document : загрузил
    User "0..1" <-- "0..*" StatusHistoryEntry : инициировал
```

## 1. Ответственность классов

| Классы | Ответственность |
| --- | --- |
| `ApplicationView`, `ApplicationController` | Представление показывает формы и ответы портала. Контроллер принимает запросы, передаёт их в сервисы и преобразует результаты в HTTP-ответы. Операции с заявками используют пользователя из сессии. |
| `AuthService`, `UserRepository` | Регистрация заявителя и вход по уникальному номеру телефона с проверкой SMS-кода. В учебном приложении допустим код `123456`. Роль сотрудника определяется активной записью `Employee` и типом организации. Учётные записи сотрудников привязываются к организациям при настройке приложения. |
| `ApplicationService`, `ApplicationValidator`, `DeadlineService` | Сервис заявок проверяет права, координирует работу с заявкой и задаёт границу транзакции. Валидатор проверяет поля анкеты и предоставленные вложения. Сервис сроков рассчитывает контрольную дату и проверяет даты результата. |
| `Application`, `RequestForDocs`, `MedicalResult`, `InsurancePolicy` | Заявка хранит анкету, управляет допустимыми переходами и связывает запросы доработки с результатом услуги. Запрос фиксирует, что нужно исправить. Заключение хранит три результата проверок и итог, вычисляемый методом `isValid()`. Полис хранит номер, вид, дату и время оформления, а также период покрытия. |
| `ApplicationRepository`, `OrganizationRepository`, `DocumentRepository`, `StatusHistoryService` | Репозитории загружают и сохраняют данные в БД. `ApplicationRepository` сохраняет заявку, её запросы и результат. `DocumentRepository` сохраняет вложения. `StatusHistoryService` записывает и читает события истории заявки. |

`dto` при подаче содержит тип услуги, идентификатор организации, поля анкеты и приложенные файлы. При доработке он содержит исправления и новые вложения. `ValidationResult` передаёт ошибки полей и файлов, `CreationResult` — номер принятой заявки со сведениями о сроке либо причину отклонения подачи. `DeadlineInfo` хранит применимый пункт, альтернативу, контрольную дату и признак её пропуска на дату подачи. При отсутствии применимого срока пункт и контрольная дата пусты.

`ApplicationType` принимает значения `MEDICAL` и `INSURANCE`, `OrganizationType` различает медорганизацию и страховую компанию. `EntryPurpose` различает трудовую и иную цель въезда, `PolicyType` — ОМС и ДМС, `InitiatorType` — заявителя, сотрудника и систему. Валидатор требует только поля, относящиеся к выбранной услуге и применимому условию дорожной карты.

По п. 3.1 поле `MedicalResult.noInfectiousDiseasesDangerousToOthers` учитывает только инфекционные заболевания, представляющие опасность для окружающих. Значение `true` означает, что при освидетельствовании таких заболеваний не выявлено. В [ER-модели](er.md) этому полю соответствует `MEDICAL_RESULT.no_infectious_diseases`.

## 2. Связи и правила целостности

- У заявки один заявитель и одна обрабатывающая организация. У пользователя может быть несколько записей о работе в организациях. Перед обработкой заявки проверяется, что сотрудник активен и принадлежит именно её организации. Тип организации определяет допустимый результат услуги.
- Композиция с `Application` показывает объекты, принадлежащие заявке. Для медицинской заявки создаётся максимум одно заключение, для страховой — максимум один полис. Ограничение уникальности `app_id` в каждой таблице результатов сохраняется из [ER-модели](er.md).
- При первичной подаче вложений может быть ноль или больше. При ответе на запрос доработки новый файл может ссылаться только на запрос той же заявки. Инициатор события истории обязателен для действий заявителя и сотрудника, а у системного события может отсутствовать.
- При подаче, запросе доработки, повторной подаче и выдаче результата изменение заявки, связанные записи и новое событие истории сохраняются в одной транзакции. Переход проверяется по текущему состоянию заявки внутри этой транзакции, чтобы повторная выдача или параллельные действия не создали второй результат.

## 3. Сценарии приложения

| Прецедент | Поведение классов |
| --- | --- |
| **UC1, UC2, UC8** — регистрация и вход | `AuthService` проверяет код и регистрирует заявителя либо открывает сессию существующего пользователя. Сведения об активной работе в организации определяют доступ сотрудника к её заявкам. |
| **UC3, UC9** — подача заявления на освидетельствование | `ApplicationView` запрашивает список медорганизаций и передаёт выбранный `orgId` вместе с анкетой в `ApplicationController.submitApplication(dto)`. `ApplicationService.createApplication(dto)` вызывает `validate(dto)`, `determineApplicableItem(...)`, `findById(orgId)` и `checkOrgTypeMatchesAppType(...)`. При успехе он вызывает `save(application)`, `saveAll(appId, documents)` и `record(...)`. Эти классы и вызовы соответствуют [классовой последовательности](class_sequence.md). |
| **UC5, UC11** — заявка на полис | Тот же маршрут подачи проверяет гражданство, отсутствие полиса и территорию обслуживания страховщика. Список компаний фильтруется по месту пребывания. При прямой подаче выбранная организация проверяется повторно. |
| **UC12, UC13** — запрос и выполнение доработки | Сотрудник указывает причину запроса, и заявка переходит из «Подано» в «На доработке». Заявитель может исправить анкету, приложить файлы или выполнить оба действия. Сервис проверяет исправленную анкету и заново определяет применимость и сроки. После успешной проверки запрос помечается выполненным, заявка возвращается в «Подано». При следующем возврате создаётся новый запрос. |
| **UC4, UC7** — выдача и получение заключения | Сотрудник медорганизации публикует `MedicalResult`. Приложение проверяет дату выдачи и фиксирует факт пропуска срока в записи истории, если он был. Заявитель видит заключение в своей заявке. Отрицательное заключение тоже является результатом услуги. |
| **UC10, UC14** — выдача и получение полиса | Сотрудник страховщика оформляет `InsurancePolicy`. Сервис проверяет момент оформления и покрытие на дату начала работы, затем сохраняет результат. Заявитель получает номер, вид и срок действия полиса. |
| **UC6** — статусы и история | Заявитель видит свои заявки, в том числе оказанные услуги, и историю выбранной заявки. Сотрудник видит заявки своей организации. История содержит статус, дату, тип инициатора и комментарий. |

Внутренние значения статусов — `SUBMITTED` («Подано»), `NEEDS_CORRECTION` («На доработке») и `COMPLETED` («Завершено»). Выдача заключения или полиса переводит заявку из `SUBMITTED` в `COMPLETED`. Пока открыт запрос доработки, выдача результата блокируется.

## 4. Условия, сроки и ошибки

| Пункт | Проверка в приложении |
| --- | --- |
| **3.1** | Для трудовой цели `workAuthorizationApplicationDate` — дата подачи заявления на оформление патента или разрешения на работу. Если дата указана, она становится контрольной. При отсутствии обращения контрольная дата равна дате въезда плюс 30 календарных дней. |
| **3.2** | При иной цели и пребывании более 90 суток контрольная дата равна дате въезда плюс 90 календарных дней. При иной цели и пребывании до 90 суток включительно контрольной даты нет. |
| **3.3** | Пункт применяется при отсутствии полиса к гражданам Азербайджана, Таджикистана, Узбекистана, Молдовы, Украины, Киргизии, Казахстана и Армении. При неприменимости пункта портал объясняет причину, и заявка на полис по этому пункту не создаётся. Метод `isPolicyIssuedBeforeWork` сравнивает дату и время оформления полиса и начала работы в часовом поясе места работы (`issuedAt < plannedWorkStartAt`). При совпадении дат полис можно оформить до начала работы в тот же день. Если время неизвестно, его нужно уточнить. Метод `coversOn` отдельно проверяет, что календарная дата начала работы входит в период от `validFrom` до `validTo` включительно. При нарушении этих условий сотрудник получает ошибки, и выдача не завершается. |

`Application.workAuthorizationApplicationDate` соответствует `APPLICATION.patent_application_date` в [ER-модели](er.md). В [классовой последовательности](class_sequence.md) та же дата передаётся в `determineApplicableItem` под именем `patentApplicationDate`.

При подаче заявки на освидетельствование пропуск контрольной даты приводит к предупреждению. Портал всё равно сохраняет заявку и возвращает её номер. При публикации заключения срок получения результата проверяется отдельно по дате выдачи. Так сохраняются исходы [системной последовательности](system_sequence.md) и отдельный контроль результата из [ER-модели](er.md).

Ошибки заполнения и предоставленных вложений дают ответ `400` со списком исправлений. Несуществующая организация, несовпадение её типа с услугой или неподходящая территория страховщика дают `422` с причиной. В этих случаях заявка не сохраняется. Ответ `201` содержит номер новой заявки и, для медосвидетельствования, контрольную дату, предупреждение о её пропуске или отметку об отсутствии срока.
