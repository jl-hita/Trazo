# TRAZO — Arquitectura y funcionamiento técnico

*Guías de TRAZO · **Guía técnica**.*

**Strength, engineered.** · ADVANCED STRENGTH TRAINING

Documento de referencia para desarrolladores. Describe el sistema tal como existe en `main` de `jl-hita/Trazo` (backend y consola de administración) y de `jl-hita/Trazo.Android` (aplicación) a **29 de diciembre de 2026**. Es autónomo: las ideas esenciales están aquí; los documentos complementarios que se citan sirven para profundizar, no para entender.

> **Cómo leer los estados.** En todo el documento se distingue entre: *implementado* (hay código), *probado* (hay pruebas automatizadas), *integrado* (está en `main`), *desplegado* (corre en producción), *publicado* (la app está en Google Play) y *activo* (el motor lo usa). Estar en `main` no significa estar desplegado ni activo. Lo que es propuesta, hoja de ruta o experimento se dice expresamente y nunca se describe como existente.

## Estado verificado de la versión que describe este documento

| Dato | Valor | Cómo se comprobó |
|---|---|---|
| Backend en `main` | `928dc8e` (fusión de la PR #484) | `git log` de `origin/main` |
| Backend desplegado | `928dc8e8e00f564f8ac6dade4ff3f01202a5b6fa` | Ejecución 52530023407 de *Deploy TRAZO* terminada con éxito el 29-12 |
| Disponibilidad | `/health/ready`: `status: ready`, `database: available`, configuración del motor `configId 1`, hashes esperados *matched* | Consulta directa a `https://trazostrength.duckdns.org/health/ready` |
| Versión del motor | `0.42.0` (`TrainingProgramGenerator.EngineVersion`) | Código |
| Android en `main` | `8004c69` (fusión de la PR #180). `versionName` `0.2.2`, `minSdk` 26, `targetSdk` 36, `compileSdk` 36 | `app/build.gradle.kts` |
| Android publicado | La ejecución de *Android Release* 52530756216 sobre `main` terminó con éxito y sube el AAB a la pista `alpha` (prueba cerrada) | Registro del workflow. **No se ha inspeccionado la consola de Google Play** para este documento: el `versionCode` publicado lo asigna CI |
| Migraciones | 76 archivos de migración; la última es `20261229180000_CommunityV1` | Directorio `Persistence/Migrations` |
| Ejercicios del catálogo semilla | 155 entradas, 153 marcadas activas. En producción se leyeron 152 activos el 29-12 (los administradores pueden editar filas) | `exercise-catalog.json`; consulta a producción |
| Pruebas del backend | En la CI de la PR #484: 5 919 pruebas en los tres fragmentos unitarios (5 906 superadas, 13 omitidas, 0 fallos), 199 sobre PostgreSQL y la rúbrica aparte | Registro de *Backend CI*, ejecución 52512831388 |
| Comunidad | Activada en producción el 29-12 desde el panel | Registro de incidencias (INC-136); no se ha vuelto a consultar el ajuste para este documento |

---

## Índice

1. [Introducción y visión general](#1-introducción-y-visión-general)
2. [Arquitectura general](#2-arquitectura-general)
3. [Dominio y modelos](#3-dominio-y-modelos)
4. [Motor de entrenamiento](#4-motor-de-entrenamiento)
5. [Modelo científico](#5-modelo-científico)
6. [Volumen y registros](#6-volumen-y-registros)
7. [Backend y API](#7-backend-y-api)
8. [Android](#8-android)
9. [Persistencia y datos](#9-persistencia-y-datos)
10. [Configuración científica y catálogo](#10-configuración-científica-y-catálogo)
11. [Seguridad y permisos](#11-seguridad-y-permisos)
12. [Pruebas y calidad](#12-pruebas-y-calidad)
13. [Despliegue y operación](#13-despliegue-y-operación)
14. [Decisiones arquitectónicas y técnicas](#14-decisiones-arquitectónicas-y-técnicas)
15. [Cómo evolucionar TRAZO](#15-cómo-evolucionar-trazo)
16. [Estado de lo no implementado](#16-estado-de-lo-no-implementado)
17. [Documentación complementaria y bibliografía](#17-documentación-complementaria-y-bibliografía)

---

## 1. Introducción y visión general

### 1.1 Qué es TRAZO

TRAZO es una aplicación Android independiente de entrenamiento de fuerza con un servidor propio. La persona indica su objetivo (hipertrofia, fuerza o forma general), su experiencia, los días y el tiempo que tiene, el material disponible y sus limitaciones; el servidor genera un plan por bloques, lo sirve semana a semana, recoge lo que la persona realmente hizo y ajusta los siguientes entrenamientos con reglas acotadas y registradas.

TRAZO no depende en tiempo de ejecución de DietoExpress. El motor de entrenamiento procede de una base de código compartida históricamente con ese proyecto y se mantiene de forma independiente (ver `docs/shared-engine-package.md`).

### 1.2 Objetivos técnicos y funcionales

- Generar planes **deterministas**: la misma entrada (perfil, semilla, bloque, catálogo, historial) produce el mismo plan.
- Distribuir el trabajo semanal por músculo con un contador de **series equivalentes** documentado y verificable.
- Recoger registros fieles de lo realizado y no reinterpretar nunca el histórico.
- Explicar las decisiones del motor solo con lo que quedó registrado en el momento de decidir.
- Proteger la configuración científica activa de cambios accidentales o no revisados.
- Funcionar con tolerancia a fallos de red en el móvil (cola de registros pendientes).

### 1.3 Principios de diseño

El principio rector del producto es **«Ciencia rigurosa, entrenamiento excelente y software tan sencillo como sea posible»**. Se traduce en reglas técnicas concretas:

1. **El servidor decide, la app presenta.** La app no calcula planes, cargas ni reglas de ajuste.
2. **Lo registrado y lo estimado se mantienen separados.** Un kilo levantado, una serie hecha y un coeficiente de contribución son tres cosas distintas y no se mezclan en una sola cifra.
3. **La ausencia no es un cero.** Una relación ejercicio–músculo no evaluada no equivale a «no contribuye».
4. **Los cambios son aditivos.** Contratos de API y migraciones solo añaden; ninguna versión nueva reinterpreta datos antiguos.
5. **Lo que no se puede demostrar no se afirma.** Las explicaciones se construyen solo con datos almacenados; un registro ilegible no se convierte en una explicación.
6. **Complejidad solo con justificación.** Cualquier cambio científico necesita evidencia, necesidad de entrenamiento y consecuencias conocidas (sección 15).

### 1.4 Componentes principales

| Componente | Tecnología | Responsabilidad |
|---|---|---|
| `Trazo.Api` | ASP.NET Core 10 | Frontera HTTP: autenticación, autorización, validación de forma, límites de uso, endpoints |
| `Trazo.Application` | C# | Casos de uso y lógica de planificación que no necesita base de datos (parseo de perfil, calendario, generación de bloques, métricas de carga, planificador de adaptación, validación de registros) |
| `Trazo.Domain` | C# | Entidades y enumeraciones |
| `Trazo.Infrastructure` | EF Core, PostgreSQL | Persistencia, servicios (entre ellos `TrainingPlanService`), migraciones, siembra del catálogo, integraciones |
| `Trazo.Training` | C#, sin E/S | Motor de entrenamiento puro: sin reloj, sin base de datos, sin HTTP |
| `admin/Trazo.Admin.Web` | Angular 21 | Consola de administración |
| `Trazo.Android` (repositorio aparte) | Kotlin, Jetpack Compose, Material 3 | Cliente móvil |
| PostgreSQL | — | Base de datos de producción y de la CI de PostgreSQL |

### 1.5 Relación entre componentes

```mermaid
flowchart LR
    A[App Android<br/>Kotlin · Compose] -- HTTPS · REST /api/v1 · JWT --> B[Trazo.Api]
    C[Consola de administración<br/>Angular 21] -- HTTPS · REST /api/v1/admin --> B
    B --> D[Trazo.Application]
    D --> E[Trazo.Training<br/>motor puro]
    B --> F[Trazo.Infrastructure<br/>EF Core]
    F --> G[(PostgreSQL)]
    B -. Google Play · FCM · SMTP .-> H[Servicios externos]
```

El servidor es la fuente de verdad de identidad, permisos, planes, progresión y derechos de suscripción. La app registra la actividad de entrenamiento y la envía; no toma decisiones del motor.

---

## 2. Arquitectura general

### 2.1 Backend: monolito modular

Una sola solución (`Trazo.sln`) con cinco proyectos de código y un proyecto de pruebas (`tests/Trazo.UnitTests`). Dependencias hacia dentro: `Api` → `Infrastructure` → `Application` → `Training`/`Domain`.

```
src/Trazo.Api/            Endpoints, Program.cs, políticas de autorización y de límites
src/Trazo.Application/    Planning/, EngineConfig/, Catalog/ — lógica sin base de datos
src/Trazo.Domain/         Planning/, Identity/, Billing/, Engine/, Growth/, Marketing/, Fiscal/, ...
src/Trazo.Infrastructure/ Persistence/ (DbContext, configuraciones, migraciones), Planning/, EngineConfig/, Seeds/
src/Trazo.Training/       Engine/ (el motor) y Calibration/ (marco de calibración y evaluación)
admin/Trazo.Admin.Web/    Angular 21
deploy/                   Scripts de despliegue, nginx, systemd, copias de seguridad
```

Las migraciones se aplican al arrancar (`db.Database.MigrateAsync()` en `DatabaseInitialization`). Por eso un servicio que arranca y responde sobre una columna nueva demuestra que su migración se aplicó.

### 2.2 Android

Una sola aplicación (`app/`), paquete `com.trazo.android`. Capas: `ui` (pantallas Compose y ViewModels), `data` (repositorios, API Retrofit, modelos, almacenes locales, sincronización), `auth`, `push`, `diagnostics`. Detalle en el capítulo 8.

### 2.3 Comunicación

- **Protocolo:** HTTPS, API REST versionada en `/api/v1`, JSON con propiedades en *camelCase* y enumeraciones serializadas como texto (`JsonStringEnumConverter`).
- **Autenticación:** portador JWT (`Authorization: Bearer`). El token de acceso dura 60 minutos; el de renovación, 30 días.
- **Cabeceras de contexto** que la app envía en cada llamada: `Accept-Language` (idioma de la app, con inglés como alternativa), `X-App-Version`, `X-Client-Capabilities` (lo que esta versión sabe presentar; hoy `techniques-1,program-muscles-1`) y `X-Time-Zone`.
- **Errores:** RFC 7807 (`application/problem+json`); el campo `title` lleva un código estable (`no_active_plan`, `session_not_found`, `invalid_log`…).
- **Una ruta inexistente** responde 404 con cuerpo vacío. La app lo interpreta como «este servidor aún no lo ofrece» y retira la función; un 404 con código de problema es un error ordinario.

### 2.4 Flujos principales de información

```mermaid
sequenceDiagram
    participant U as Persona
    participant A as App
    participant S as API
    participant M as Motor
    participant D as PostgreSQL
    U->>A: perfil (objetivo, nivel, días, material, limitaciones)
    A->>S: POST /api/v1/plans
    S->>M: genera un bloque (determinista)
    S->>D: plan, fases, mesociclo, sesiones (JSON de prescripción)
    U->>A: entrena y registra series
    A->>S: POST /plans/current/sessions/{id}/log (ClientRequestId)
    S->>D: WorkoutLog + WorkoutSetLog
    S->>M: lectura de adaptación sobre el historial
    S->>D: ajustes acotados (PlanAdaptation) en sesiones pendientes
    S-->>A: sesión actualizada + informe de adaptación
```

Los planes se generan **por bloques** de hasta cuatro semanas: sólo existe la primera parte del macrociclo; el siguiente bloque se genera cuando se llega a él, partiendo de las cargas que la persona realmente levantó. La API sirve la semana en curso y un resumen de fases, nunca sesiones de semanas futuras (una prueba lo comprueba).

---

## 3. Dominio y modelos

Los nombres que siguen son los de las clases y propiedades reales (`src/Trazo.Domain`).

### 3.1 Usuarios, cuentas y permisos

`TrazoUser`: `Id`, `Email`, `NormalizedEmail`, `DisplayName`, `EmailVerifiedAt`, `PasswordHash`, `GoogleSubject`, `Role`, `TwoFactorEnabled`, `ProtectedAuthenticatorKey`, `LastTotpStep`, `FailedLoginAttempts`, `LockoutEnd`, `LastLoginAt`, `DisabledAt`, `TimeZoneId`, `Language`, `ResearchConsent`, `HealthConsentAt`, `HealthConsentWithdrawnAt`, `CreatedAt`, `UpdatedAt`.

Entidades de apoyo: `RefreshToken` (con hash, caducidad, revocación y sustitución), `AuthChallenge`, `AuthRecoveryCode`, `EmailActionToken`.

Roles que reconoce el servidor (políticas en `Program.cs`): `user` (el predeterminado), `admin`, `superadmin`, `accountant`, `commercial`. La política de personal (`StaffPolicy`) admite `admin` y `superadmin`; la configuración global, los usuarios, los registros y las incidencias son sólo de `superadmin`; la fiscalidad admite `superadmin` y `accountant`; el marketing y los referidos admiten `superadmin` y `commercial`.

`Subscription` (Billing): `ProductId`, `Status` (`Pending`, `Trial`, `Active`, `GracePeriod`, `OnHold`, `Canceled`, `Expired`, `Revoked`), `ExpiresAt`, `AutoRenewing`, `PurchaseTokenHash` (índice único: un token pertenece a un solo usuario), `ProtectedPurchaseToken`, `IsTestPurchase`, entre otras.

### 3.2 Plan, fases, bloques, sesiones

| Entidad | Contenido principal |
|---|---|
| `TrainingPlan` | `UserId`, `Status` (`Active`, `Completed`, `Archived`), `Origin` (`Manual` o `Generated`), `Goal`, `Experience`, `ObjectiveDeclaration`, `Split`, `StartDate`, `TotalWeeks`, `SchedulingMode` (`Calendar` o `Sequence`), `SessionsPerPeriod`, `TrainingDays`, `MaxSessionMinutes`, `AvailableEquipment`, `ExcludedExerciseIds`, `Limitations`, `MusclePriorities`, `PriorityLifts`, `IncludeDeloadPhases`, `DeloadEveryTrainingWeeks`, `Readiness`, `PreparationWeeks`, `LongBreak`, `Seed`, `GenerationStrategyJson`, `EngineVersion` |
| `TrainingPlanPhase` | `SequenceNumber`, `Name`, `PhaseType`, `StartPeriod`, `EndPeriod`, `Objective` |
| `TrainingMesocycle` | Un bloque generado: `Sequence`, `PhaseType`, `IsDeload`, `StartWeek`, `Weeks`, `GenerationSnapshotJson`, `SnapshotSchemaVersion`, `EngineVersion`, `CatalogFingerprint`, `EngineConfigId`, `RegenerationsJson` |
| `PlannedSession` | `MesocycleId`, `WeekNumber` (significa *periodo*), `Date`, `SequenceIndex`, `Title`, `EstimatedDurationMinutes`, `PrescriptionJson`, `OriginalPrescriptionJson`, `PrescriptionSource`, `Status` (`Planned`, `Completed`, `Partial`, `Skipped`), `Version` |
| `PlanAdaptation` | Registro de cada decisión: `Kind`, `ExerciseIds`, `SessionsChanged`, `Explanation`, `AppliedAt`, `EvidenceAt`, `Source`, `EngineVersion`, `SchemaVersion`, `ChangesJson` |
| `PlanEngineFact` | Lo que el motor registró al elegir un ejercicio en una sesión (tabla `plan_engine_facts`, sólo se añade) |
| `PlanSessionAdjustment` | Ajustes por título de sesión |
| `LongitudinalDecision`, `MuscleWeekObservation` | Decisiones de volumen basadas en el historial y las observaciones semanales de las que salen |
| `FrequencyProposal` | Propuestas de reorganizar los días de entrenamiento |
| `PainHold` | Retención de un ejercicio por dolor |
| `PlanReviewRequest`, `PlanReviewMessage` | Revisiones de plan atendidas por personal |

La prescripción de una sesión se guarda como **JSON** en `PlannedSession.PrescriptionJson` (`{"exercises":[…]}` en *camelCase*), el formato que edita el ajustador del motor. Los campos que se añaden a ese JSON son opcionales, de modo que las prescripciones antiguas se leen igual.

Restricciones relevantes: un índice único parcial garantiza **un solo plan activo por usuario** (`ux_training_plans_one_active_per_user`); una sesión tiene como máximo un registro (`WorkoutLog.PlannedSessionId` único); la sesión de otro usuario se responde con 404, no 403.

### 3.3 Catálogo de ejercicios

`ExerciseCatalogItem` (tabla `ExerciseCatalog`): `Id`, `Source`, `NameEn`, `NameEs`, `DescriptionEs`, `InstructionsEs`, `TipsEs`, `ForceType`, `Mechanic`, `Difficulty`, `Equipment`, `BodyPart`, `Met`, **`IsUnilateral`**, `IsBodyweight`, **`LoadMode`**, **`DumbbellCount`**, `LiftSpecificity`, `MovementPattern`, `PrimaryMuscles`, `SecondaryMuscles`, `EffectiveSecondaryMuscles`, **`MuscleContributions`**, `MuscleFunctions`, `MinimumExperience`, `SuitableGoals`, `RequiredEquipment`, `SelectionPriority`, rangos de repeticiones preferidos y permitidos, `Emphasis`, `LimitationAreas`, `AllowedTechniques`, `MetadataReviewed`, `SeedVersion`, `IsActive`. `ExerciseCatalogTranslation` guarda traducciones por idioma con su estado.

- **Patrones de movimiento** (`movementPattern`) presentes en la semilla: `Squat`, `Hinge`, `HorizontalPush`, `VerticalPush`, `HorizontalPull`, `VerticalPull`, `SingleLeg`, `Core`, `Accessory`, `Cardio`.
- **Modo de carga** (`LoadMode`): `External` (el peso que se mueve; se exige), `Bodyweight` (el propio cuerpo), `BodyweightLoadable` (el cuerpo más una carga opcional), `Assisted` (el peso es la ayuda que se resta).
- **`DumbbellCount`** (nulo, 1 o 2): `2` = dos mancuernas independientes, el peso registrado es el de **cada una**; `1` = una sola mancuerna; nulo = no es de mancuernas o no está clasificado.
- **`IsUnilateral`**: el ejercicio se hace de un lado cada vez.

### 3.4 Músculos y funciones musculares

El vocabulario de grupos musculares (`TrainingMuscleGroup`) tiene veinte valores: `Chest`, `Lats`, `UpperBack`, `Deltoids`, `Biceps`, `Triceps`, `Forearms`, `Abdominals`, `Obliques`, `ErectorSpinae`, `Glutes`, `Quadriceps`, `Hamstrings`, `Calves`, `Adductors`, `Abductors`, `HipFlexors`, `Serratus`, `TibialisAnterior`, `RotatorCuff`.

Algunas partes de un grupo no se distinguen con un contador de series (las tres porciones del deltoides, la extensión y la abducción de cadera de los glúteos, las dos acciones de los isquiotibiales). Para eso existen las **funciones musculares** (`TrainingMuscleFunctions`, propiedad `MuscleFunctions` del ejercicio): responden a una pregunta de cobertura sí/no, **nunca** son un segundo volumen y nunca se suman al volumen efectivo.

### 3.5 Registros de entrenamiento

`WorkoutLog`: `UserId`, `PlanId`, `PlannedSessionId`, `LoggedAt` (cuándo se registró), `PerformedAt` y `PerformedOn` (cuándo ocurrió), `TimeZoneId`, `ClientRequestId` (idempotencia), `Outcome` (`Completed`, `Partial`, `NotCompleted`), `NonCompletionReason`, `Recovery`, `SessionRpe`, `PainReported`, `Notes`, `ExerciseFeedbackJson`, `MuscleFeedbackJson`, `LoadAnswersJson`, **`RepetitionConvention`** y la colección `Sets`.

`WorkoutSetLog`: `ExerciseId`, `SetNumber`, `SegmentIndex` (0 es la serie principal; 1–10 son los segmentos de una técnica), `WeightKg`, `Repetitions`, `Rir`, `Completed`, `SkippedReason`, `PainReported`. **Una serie guarda un peso y un número de repeticiones; nunca el lado.**

### 3.6 Modelos científicos y de configuración

`EngineContributionSet` (versión, contenido canónico, hash SHA-256, padre, base, procedencia), `EnginePriorityModel`, `EngineSelectionRule`, `EngineConfigRow` (el manifiesto: un conjunto, un modelo y una regla, `ChangeKind`, `ConfigHash`), `EngineActivation` (registro de activaciones), `EngineAuditEvent` y `EngineAuditActor` (auditoría). Capítulo 10.

### 3.7 Otras áreas del dominio

Comunidad tiene su propio dominio (`Trazo.Domain/Community`, sección 7.7). Existen además, y no se detallan aquí por no formar parte del núcleo de entrenamiento: energía y cardio (`BodyProfile`, `CardioActivity`), notificaciones push (`DeviceToken`), lista de espera, tickets de error (`ErrorTicket`, `ErrorReportOutboxItem`), comentarios, referidos y concesiones de Premium (`ReferralCode`, `PremiumGrant`…), marketing y fiscalidad (`MarketingCampaign`, `FiscalEntry`…), ajustes de la aplicación (`AppSetting`) y analítica de pantalla de pago. Las políticas de autorización de la sección 3.1 las cubren.

---

## 4. Motor de entrenamiento

`Trazo.Training` es una biblioteca **pura y determinista** (versión `0.42.0`). El código de aplicación le entrega el perfil, el catálogo y el historial; ella devuelve prescripciones. No lee reloj, base de datos ni configuración global.

Se distinguen tres tipos de regla, porque su justificación es distinta:

| Tipo | Qué es | Ejemplo |
|---|---|---|
| **Regla científica** | Se apoya en literatura o razonamiento biomecánico y se declara así | Más series semanales por músculo dan más hipertrofia con rendimientos decrecientes; el contador de series equivalentes |
| **Regla de producto** | Decisión de diseño sin umbral fisiológico medido. Las constantes son criterios internos | El tope de 12 series efectivas por músculo y sesión; equilibrar tirón y empuje; aceptar que la sesión termine antes del tiempo ofrecido |
| **Restricción técnica** | Impuesta por integridad o compatibilidad | Determinismo; un ejercicio como máximo una vez por sesión; una prescripción debe validarse estructuralmente |

### 4.1 Cómo se generan los planes

1. **Perfil** (`PlanProfileParser`): normaliza objetivo (`GeneralFitness`, `Hypertrophy`, `Strength`), experiencia (`Beginner`, `Intermediate`, `Advanced`), días, duración máxima, material, exclusiones y limitaciones.
2. **Calendario** (`PlanSchedule`): descompone el macrociclo en fases (acumulación, intensificación y descargas opcionales: `TrainingMacrocycleDraftBuilder`) y en bloques.
3. **Un bloque** (`MesocycleGenerator` → `TrainingProgramGenerator`): elige la división semanal, un ejercicio por patrón de movimiento y los accesorios que cubran el déficit semanal de cada músculo; asigna series, rango de repeticiones, RIR, descanso y regla de progresión.
4. **Validación estructural** (`TrainingPrescriptionValidator`): comprueba invariantes antes de guardar. Es explícito en que no afirma que un plan válido sea fisiológicamente óptimo.
5. **Guardado:** sesiones con su prescripción JSON, más una instantánea de generación (`GenerationSnapshotJson`, huella del catálogo, versión del motor, `EngineConfigId`).

**Dos políticas de calendario, un único motor.** El plan *Calendar* avanza por semanas naturales; el plan *Sequence* avanza por orden de sesiones (la persona entrena los días que puede). El motor planifica una **unidad** cada vez: una semana en calendario; un **ciclo** (la lista cerrada de K sesiones de la división) en secuencia. El calendario es el caso K = N de la misma maquinaria. 1 188 planes clásicos fijados por *hash* (`ClassicalPlanGoldenTests`) garantizan que la refactorización no cambió ninguno.

Divisiones admitidas: en calendario, cuerpo completo 2–4 días, torso/pierna 2 o 4, empuje/tirón/pierna 3, 5 o 6, automática 2–4; en secuencia, cuerpo completo 2–6, torso/pierna 2–6, empuje/tirón/pierna 3–6, automática 2–6 (`GET /plans/options` publica `splitSupport`).

#### Orden, levantamiento principal y principiantes (motor 0.43.0)

*Implementado, probado, fusionado y desplegado en producción el 30-12-2026 (commit d37ef1b).* Los planes ya creados no cambian. Las evaluaciones históricas reproducen las reglas anteriores con una bandera de la petición, sin reescribir sus informes.

| Regla | Conocimiento en que se apoya | Qué es decisión de producto |
|---|---|---|
| Los ejercicios a una pierna (zancada, búlgara) van **después** de los principales a dos piernas | El orden influye en la fuerza: se gana más en los ejercicios que se hacen primero; no se aprecia diferencia en hipertrofia (Nunes y cols. 2021, metaanálisis de 11 estudios) | Que lo primero deba ser el ejercicio a dos piernas, por ser el que más carga admite. Ningún estudio compara «zancada antes o después de sentadilla» |
| En **fuerza**, el levantamiento principal de cada sesión es la variante más específica disponible (sentadilla, press de banca, peso muerto, press militar), sea cual sea la semilla | Especificidad: la fuerza mejora sobre todo en el gesto y la carga entrenados (ACSM 2009); las cargas altas dan más 1RM que las ligeras (Schoenfeld y cols. 2017) | Cuáles son esos cuatro levantamientos |
| Fuerza avanzada: banca y sentadilla en **dos sesiones** semanales cuando no se ha declarado otro levantamiento | Más frecuencia se asocia a más fuerza, pero el efecto se explica sobre todo por el volumen y desaparece al igualarlo (Grgic y cols. 2018; el subgrupo de tren superior sí mostró efecto) | Se usa para repartir volumen y practicar el gesto, no porque la frecuencia por sí sola esté demostrada |
| Principiantes: la semana 1 no se aleja más del fallo que la base (sin RIR 4) | La hipertrofia mejora al acercarse al fallo, la fuerza apenas varía (Robinson y cols. 2024); la gente tiende a quedarse corta al estimar las repeticiones que le quedan, y parece acertar más con experiencia (Steele y cols. 2017) | El valor concreto de RIR |

**Progresión en forma general (mismo motor).** Antes, forma general suavizaba la primera semana y después repetía semanas iguales. Ahora usa la misma rampa de esfuerzo que hipertrofia y fuerza (la reserva baja hasta la última semana del bloque) y, por encima de principiante, suma series en la última semana sin pasar del techo semanal. En principiantes no se añade volumen. *Base:* la sobrecarga progresiva es un principio de la programación de fuerza (ACSM 2009), y para la hipertrofia conviene acercarse al fallo (Robinson y cols. 2024). *Decisión de producto:* los escalones concretos; ningún estudio compara esta rampa con semanas iguales.

**Split automático.** Depende solo del número de días (2–3: cuerpo completo; 4: torso/pierna; con 5 y 6 la aplicación envía híbrido y empuje/tirón/pierna). La aplicación ofrece solo los repartos que `splitSupport` declara compatibles (Trazo.Android#185, fusionado). Sigue decidiendo solo por el número de días, a propósito. *Base:* con el mismo volumen semanal, cuerpo completo y rutina dividida dan resultados parecidos en fuerza e hipertrofia (Ramos-Campo y cols. 2024), y entrenar tres días seguidos o alternos también (Yang y cols. 2018, 30 hombres jóvenes). *Decisión de producto:* qué reparto concreto corresponde a cada número de días.

**Ejercicios prioritarios en el asistente.** En hipertrofia la pregunta queda plegada y solo se abre si la persona la quiere (o ya había elegido algo); en fuerza sigue a la vista (Trazo.Android#186, fusionado). Es una decisión de producto: para ganar músculo no hace falta declarar un levantamiento.

**Lo que no se ha cambiado a propósito:** la preferencia por el jalón en polea frente a las dominadas en planes generales. Es decisión del propietario (29-12-2026): el jalón permite escoger la carga, progresar y calentar mejor en muchas personas. No se presenta como resultado de un estudio.

El mismo cambio incluye dos medidas que no son de entrenamiento: borrado diario de sesiones de acceso caducadas y un límite de peticiones en el catálogo público (buena práctica de seguridad, OWASP API4, consumo de recursos sin límite).

### 4.2 Cómo se seleccionan los ejercicios

Selección secuencial y por reglas (`TrainingExerciseSelection`, `TrainingSelectionRuleCatalog`, `TrainingSelectionRun`, `TrainingSelectionContract`):

- Sólo se eligen ejercicios **revisados** del catálogo (o los propios de la persona). El motor nunca deduce una propiedad de un ejercicio a partir de su nombre.
- La **prioridad curada** (`SelectionPriority`) es la base; el motor la corrige con metadatos revisados (un ejercicio básico de peso corporal o una sentadilla con peso en la mano pierde puntos para una persona entrenada; una barra gana puntos en fuerza). Los empates se rompen con un *hash* estable de la semilla del plan, no alfabéticamente.
- El grupo de rotación de cada patrón toma primero el mejor de cada familia de implemento (barra, máquina, polea, peso libre, peso corporal), de modo que tres máquinas casi idénticas no desplazan a la sentadilla con barra.
- La fuerza se construye alrededor de un **levantamiento principal** por sesión; su dosis (3, 4 o 5 series según nivel, acotada por tiempo) no sale de la contabilidad muscular.
- Los **roles de ejercicio** (`ExerciseRoles`) se deciden al llenar la sesión y se guardan; no se recalculan por posición. Ausentes en sesiones antiguas, planes propios y ejercicios añadidos por la persona.
- Un **observador de selección** (`ISelectionObserver`) recibe los hechos de cada generación. Una ejecución sin observador es idéntica byte a byte a otra sin esta funcionalidad (lo fijan pruebas). `ISelectionSteering` es un punto de dirección usado sólo en evaluación en sombra; producción no lo usa salvo que una configuración activada lo diga, y hoy ninguna lo dice.

### 4.3 Restricciones de material y limitaciones

- Las fichas de equipo se normalizan (minúsculas, guiones). Una lista vacía significa «todo disponible»; `machine` se considera intercambiable con `*-machine`.
- Las **limitaciones** son una lista de exclusión, no un diagnóstico: cada ejercicio declara las zonas (`Knee`, `Shoulder`, `LowerBack`, `Wrist`, `Elbow`) para las que se evita (`LimitationRules`). Un ejercicio sin revisar se evita ante cualquier limitación. Una zona nunca hace imposible un plan por sí sola, salvo si deja sin ejercicio sentadilla, bisagra, empuje horizontal o remo, caso en que la generación falla con una explicación (`422 plan_generation_failed`).
- Ejercicios propios de la persona y exclusiones por id se respetan.
- Equipamiento doméstico (motor 0.39.0) y el caso «nada con lo que tirar» (0.41.0) están cubiertos por reglas específicas (`docs/planning-engine.md`).

### 4.4 Cómo se distribuye el trabajo muscular

`TrainingProgramVolumeAllocator` reparte las series semanales hacia **objetivos de series efectivas por músculo**. El objetivo base de los grupos principales es:

| Objetivo | Principiante | Intermedio | Avanzado |
|---|---|---|---|
| Hipertrofia | 10 | 13 | 16 |
| Fuerza | 6 | 8 | 8 |
| Forma general | 4 | 6 | 6 |

(Puntos medios de los rangos de planificación acordados: 8–12, 10–16 y 12–20 para hipertrofia.) En fuerza y forma general el objetivo se escala por un factor de tiempo según días y minutos; en hipertrofia no se reduce en silencio por una sesión corta: el sistema informa de la dosis alcanzable frente al rango. Isquiotibiales: 75 % del objetivo central; gemelos: la mitad, salvo un ejercicio semanal en sesiones de hipertrofia largas. Los grupos pequeños (aductores, abductores, flexores de cadera, serrato, tibial anterior, manguito rotador, oblicuos) reciben volumen directo sólo si la persona los prioriza.

**Techos** (reglas de producto): nada lleva un músculo por encima de **20 series efectivas semanales** salvo objetivo explícito; un ejercicio se detiene por el techo de sus músculos *primarios* (las sinergias no congelan el levantamiento); **12 series efectivas por músculo y sesión** como máximo (`MaximumSessionSetsPerMuscle`). Mientras una sesión usa menos del 70 % del tiempo ofrecido, los levantamientos compuestos pueden recibir una serie más hasta esos techos. El tiempo ofrecido es un **límite, no una meta**: una sesión que termina antes es correcta (decisión del propietario, 29-12).

Otros componentes de la sesión: `TrainingProgramBalancer` (inclina hacia tirón junto a empuje e isquiotibiales junto a cuádriceps: preferencias de producto, no umbrales basados en evidencia), `TrainingSessionExerciseOrderer` (los grandes primero; no selecciona ni elimina), `TrainingSupersetPairing`, `TrainingWarmupRamp` y `TrainingApproachSets` (series de aproximación), `TrainingSessionTime` (duración comunicada: el modelo de asignación más lo que deja fuera, como las series de aproximación y el trabajo de un lado cada vez).

### 4.5 Cómo se calcula el volumen propuesto

Cada serie se cuenta para cada músculo con su coeficiente (capítulo 5): 1 para primario, 0,5 para secundario con trabajo dinámico y cargado, 0 para estabilizador o incidental. El volumen propuesto de un músculo en la semana es la suma de esos créditos sobre las series de la prescripción. `TrainingVolumeBreakdown` lo desglosa en: *series directas*, *crédito secundario*, *total equivalente* y las dos categorías de participación sin cifra (sección 5.3).

Un accesorio se añade sólo si un músculo está por debajo del mínimo de su rango (`NeedSlots`: déficit que justifica otro ejercicio, de 2 series), sin sobrepasar techos semanales, dosis por sesión ni tiempo.

### 4.6 Cómo se realizan los ajustes

El plan se recalcula **tras cada sesión registrada**, no al final del bloque. `AdaptationPlanner` decide y `TrainingPlanService` escribe, sobre las clases del motor. **La adaptación automática es Premium**; las omisiones y movimientos de sesión son para todos. Un plan de origen `Manual` nunca lo reescribe el motor: sólo recibe consejos de lectura.

| Señal | Lectura | Efecto |
|---|---|---|
| Repeticiones dentro del rango | `AddRepetitions` | La carga se mantiene; se sugiere +1 repetición por serie |
| Techo del rango dos veces seguidas a la misma carga | `IncreaseLoad` | A la siguiente carga conocida como disponible; si no se conoce ninguna, no se da número (`next_available`) |
| Techo del rango una vez | `ConfirmTopOfRange` | Misma carga |
| Misma carga fallada dos veces | `ReduceLoad` | A una carga inferior conocida; si no, `lower_available` sin número |
| Dolor en una serie o en la sesión | pausa | Se detiene la progresión y se avisa. **Nunca se automatiza** |
| Fatiga repetida en un ejercicio (RIR muy bajo o series saltadas por fatiga, 2 de 3 sesiones) | quitar una serie | Una serie menos en las 3 sesiones siguientes que lo contienen (enfriamiento de 14 días) |
| Tres sesiones limpias con dosis reducida | restaurar | Se devuelve una serie, nunca por encima de la original |
| Recuperación baja en 2 de las 3 últimas sesiones | +1 RIR | Las 3 sesiones siguientes piden una repetición más en reserva (14 días) |
| Menos del 80 % de las series previstas, o parada por fatiga o enfermedad | mantener | Progresión de carga en pausa 7 días |
| Tres sesiones consecutivas con estrés y dos tipos de señal | descarga | 7 días con la mitad de las series, +2 RIR, sin progresión (28 días de enfriamiento) |

Todas las cifras son valores internos de producto, no umbrales clínicos. Cada cambio se guarda en `plan_adaptations`. Lo que se lee como **evidencia** (motor 0.42.0, `SessionEvidence`): una sesión omitida por agenda (tiempo, material, motivación, otro) no es una sesión y no dice nada de recuperación ni esfuerzo; el trabajo no hecho por agenda no cuenta como estrés; la evidencia previa a una pausa de seis semanas no decide el presente; una omisión no interrumpe una progresión; una descarga no se aligera dos veces.

**Sesiones de vuelta tras un parón** (motor 0.44.0, `ReturnSessions`, `docs/return-after-break.md`). El primer entreno tras 21 días sin entrenar, o los dos primeros tras 42, son «de vuelta», cuentan todos los planes de la persona. Lo que se responde en ellos adapta las sesiones siguientes como siempre (reducciones, reserva, pausas, dolor), pero nunca añade series; no entran en el aprendizaje por bloques ni en la detección de estancamiento; y, **una vez hay un entreno normal posterior del ejercicio**, dejan de contar como carga de referencia, como cambio de carga heredado y como historial de fatiga. Mientras no lo hay, siguen siendo lo único que se sabe de la persona y se usan. El dolor nunca se descarta. Progreso y marcas los siguen mostrando. Que el rendimiento baja tras un parón es una observación habitual de los estudios de desentrenamiento; los días y el número de sesiones son **decisión de producto**.

**Aprendizaje longitudinal** (política `longitudinal-3.1`, en el bloque siguiente, nunca en el bloque en curso). Observa por músculo y semana lo prescrito y lo realizado y decide: `Decrease` (una serie menos si el último bloque con ≥3 semanas válidas tuvo ≥2 semanas de rendimiento a la baja junto con fatiga o series por debajo del rango), `Restore`, `Hold` o `Abstain` (no hay semanas válidas suficientes; el objetivo queda exactamente como estaba). Una conducta de **aumento** (una serie y como máximo dos) existe desde `longitudinal-3.0` bajo las condiciones de `engine-individualisation-spec.md`. La política tiene precedencia: dolor y seguridad; disponibilidad y restricciones; prioridades musculares; recuperación y fatiga; aprendizaje longitudinal; progresión. Un plan nuevo siempre parte de su propia línea base. Las constantes (`LongitudinalPolicy`) son criterios de producto, no umbrales fisiológicos medidos. Las pruebas demuestran cómo **reacciona** el motor ante una señal, no que esa reacción mejore la hipertrofia de nadie.

**Reorganización de frecuencia** (`frequency-1.0`): si la persona entrena de forma persistente menos días que los del plan, se crea una **propuesta** (no un cambio automático) con vista previa; aceptarla cambia los días desde el siguiente bloque. Las sesiones saltadas no se acumulan ni el volumen perdido se recupera.

**Recuperación entre sesiones** (`RecoveryAdvisor`): consejo blando (`Ready`, `Caution`, `Wait`) a partir de instantes reales de los entrenamientos y de las series efectivas por músculo; nunca impide registrar. Sus coeficientes son valores de producto «a ajustar con datos reales»; no se afirma ningún modelo fisiológico.

### 4.7 Alternativas e idoneidad

`TrainingExerciseAlternativeFinder` propone sustitutos sólo entre ejercicios revisados del catálogo, respetando objetivo, nivel y material. `TrainingAlternativeSuitability` etiqueta cada alternativa con una de cuatro categorías de presentación (`matches`, `close`, `partial`, `different`) y con dimensiones (músculos primarios, funciones directas, patrón de movimiento, capacidad de carga, material, equivalencia de hipertrofia, progresión más allá de la carga, limitaciones conocidas) cuyo estado es *kept / lost / differs / lower / available / notCompared*. Se calcula al leer, no se almacena y **no tiene puntuación global**. Una alternativa parcial nunca se presenta como equivalente; una dimensión no comparada nunca se informa como conservada.

Al sustituir un ejercicio se conserva la continuidad de carga cuando procede (`docs/planning-engine.md`, «Load continuity when an exercise is swapped»).

### 4.8 Restricciones de integridad del motor

- Determinismo: misma entrada, mismo plan; sin estado estático ni compartido entre ejecuciones.
- Sin configuración aplicable, el comportamiento histórico del catálogo se conserva byte a byte.
- Ausente no es cero; desconocido no es no participa.
- Ningún músculo se acredita dos veces por la misma serie.
- Una decisión del usuario nunca se presenta como del motor.
- Un ejercicio como máximo una vez por sesión.
- Una configuración no puede resolverse con otra distinta en silencio (sin *fallback*): si falta, las operaciones que la necesitan fallan.

### 4.9 Cómo se explica una decisión del motor

Hay tres capas, con alcance distinto:

1. **Explicaciones de decisión estructuradas (F13)**, `GET /api/v1/plans/current/sessions/{sessionId}/exercises/{exerciseId}/explanation` (`contract = explanation-api/1`). Se construyen sólo con lo almacenado: autoría (`DecisionRecord` en `plan_adaptations`: autor, clase, ámbito, motivo, sustituciones), hechos del motor en el momento de elegir (`plan_engine_facts`: una fila por sesión y ejercicio, sólo se añade, con *triggers* que rechazan UPDATE y TRUNCATE) y cambio de volumen (`VolumeChange` entre la prescripción anterior y la posterior). Nueve aspectos (`intrinsicPriority`, `programmaticNeed`, `choiceAgainstOthers`, `constraints`, `continuity`, `volumeChange`, `participation`, `uncertainty`, `authorship`), cada uno con una base (*Demonstrated*, *Partial*, *NotRecorded*, *NotApplicable*) y **códigos de hecho** (`NEED.GAP`, `DECISION.CRITERION`, `ALTERNATIVE.LOST`, `VOLUME.CHANGE`, `VOLUME.CAUSE`…). No lleva texto para la persona: las apps lo componen a partir de los códigos. Un plan manual responde con error de validación; un Premium caducado lee en sólo lectura lo ya registrado.
2. **Informe de ajustes del motor**, `GET /api/v1/plans/current/adaptations`: cada entrada tiene `kind`, `summary` (una línea con las cifras), `explanation` (el motivo del motor), ejercicios, sesiones cambiadas y la sesión que lo causó. Es texto; se localiza al español y al inglés en el servidor y la app lo muestra. La auditoría (`PlanAdaptation.Explanation`) no se localiza.
3. **Decisiones de volumen por músculo**, `GET /api/v1/plans/current/volume-decisions`: para cada decisión longitudinal, músculo, acción (`Decrease`, `Restore`, `Hold`, `Abstain`), línea base, series previas y propuestas, periodo analizado, señales y motivo en lenguaje llano. **La aplicación Android no consume esta ruta**; está disponible en el servidor y no tiene pantalla.

Lo que **no** existe: explicaciones estructuradas por código (al estilo de la capa 1) para los ajustes de volumen de la capa 2 y 3, ni su traducción a los 29 idiomas, ni un registro de «regla y umbral» desglosado por ajuste distinto del texto y las señales almacenadas. Una explicación nunca atribuye fatiga, recuperación o adaptación detectadas cuando no hay datos que lo demuestren.

---

## 5. Modelo científico

### 5.1 Qué es y qué no es

**El modelo de contribuciones musculares es una convención de contabilización fundamentada en evidencia y razonamiento biomecánico, no una medición directa de la respuesta fisiológica individual.** Cada coeficiente dice qué fracción de una serie dura de un ejercicio se cuenta como estímulo para un grupo muscular al sumar el volumen semanal efectivo. No es un porcentaje de activación, ni de amplitud de EMG, ni de crecimiento.

| Valor | Significado | Uso en el catálogo |
|---|---|---|
| 1 | Músculo primario: una serie directa | Sí |
| 0,5 | Secundario con contribución dinámica y cargada: serie indirecta | Sí |
| 0 | Se lista porque participa, pero no se cuenta: estabilizador, isométrico, incidental o sin motivo para esperar crecimiento | Sí |
| 0,25; 0,75 | Admitidos por el validador para revisiones futuras | **No se usan**: nada encontrado justifica distinguirlos |

Reglas: un primario cuenta siempre 1 (salvo el cardio, que no cuenta como volumen de hipertrofia); un secundario cuenta menos de 1; si la evidencia no separa dos niveles, se usa el menor; las series de aproximación nunca cuentan; un ejercicio sin graduar (propio o importado) cuenta 1 para sus primarios y 0,5 para los de `effectiveSecondaryMuscles`. Escala objetivo del contrato F12: de 0,0 a 1,0 en pasos de 0,1 (el conjunto sellado 1 sólo usa 0, 0,5 y 1); ver `docs/muscle-contribution-scale.md`.

### 5.2 Series equivalentes

La **serie equivalente** es la unidad de cuenta del modelo: una serie que cuenta entera para un músculo es una unidad; una que cuenta la mitad, media. `TotalEquivalent = DirectCredited + SecondaryCredited`. Los objetivos y techos del capítulo 4 se expresan en esta unidad. Una serie con *segmentos* (técnicas) cuenta 1 como principal y suma 0,5 si al menos un segmento se completó (`LoggedSets.EffectiveCount`, `SegmentsWeight = 0,5`).

### 5.3 Volumen de entrenamiento frente a estímulo hipertrófico estimado

| Magnitud | Qué es | Qué no es |
|---|---|---|
| Volumen de entrenamiento | Series (y, aparte, kilos movidos) que la persona planifica o hace | No es estímulo |
| Series equivalentes por músculo | Convención de cuenta con coeficientes | No es una medición de lo que el músculo recibe |
| Estímulo hipertrófico estimado | Lo que el modelo *supone* que esas series aportan | No es crecimiento medido; depende además de cercanía al fallo, rango de movimiento, longitud muscular, técnica, carga e individuo, que el contador de series no recoge |
| Tonelaje (`volumeKg`, `totalLoadKg`) | Peso × repeticiones sumado | No es estímulo hipertrófico |

Tres estados de una relación ejercicio–músculo además de un número: *participa pero sin magnitud estimada* y *participación desconocida* (D-129). Ambos **no suman volumen**, no son cero y se muestran aparte. La ausencia de declaración no se convierte en ninguna de ellas.

### 5.4 Evidencia utilizada

El expediente completo es `docs/muscle-contribution-evidence-dossier-2026-12.md` (28 referencias verificadas contra Crossref; resúmenes leídos en Europe PMC; ningún texto completo). Resumen de lo que apoya y de lo que no:

- **Volumen semanal y respuesta de dosis.** Hay una relación graduada entre series semanales por músculo e hipertrofia, con rendimientos decrecientes (Schoenfeld, Ogborn y Krieger 2017, meta-regresión de 15 estudios; Pelland y cols., *Sports Med* 2026, 67 estudios). Los efectos difieren entre músculos y no todos los ensayos con entrenados encuentran beneficio al subir mucho el volumen (Baz-Valle y cols. 2022; Heaselgrave y cols. 2019). Currier y cols. (2023) encuentran que muchas prescripciones promueven una hipertrofia comparable.
- **Contar las series indirectas como la mitad.** Pelland y cols. clasificaron las series de cada estudio como directas o indirectas y compararon tres esquemas (la indirecta cuenta 1, 0,5 o 0): el de **0,5** («fraccional») fue el que mejor ajustaba hipertrofia y fuerza. Esto respalda el **esquema** en promedio, en adultos mayoritariamente jóvenes y con clasificación a nivel de estudio. **No** respalda ningún valor concreto para un ejercicio concreto.
- **Relaciones con evidencia longitudinal directa** (pocas, muestras pequeñas, a menudo sin entrenar): sentadilla → cuádriceps y aductores, no isquiotibiales (Kubo 2019; Plotkin 2023); remo frente a curl para los flexores del codo, aproximadamente la mitad de crecimiento (Mannarino 2021, diez hombres); curl femoral sentado frente a tumbado (Maeo 2021); extensión de tríceps por encima de la cabeza frente a neutra (Maeo 2023); rango de movimiento en gemelos (Kassiano 2023).
- **EMG.** Sólo se cita para decir qué no puede mostrar. La amplitud de la señal no es comparable entre músculos ni ejercicios y no permite inferir hipertrofia (Vigotsky y cols. 2018). Una mayor señal en el empuje de cadera no predijo mayor hipertrofia glútea (Contreras 2015 frente a Plotkin 2023).

### 5.5 Limitaciones e incertidumbres conocidas

- Los coeficientes son **convenciones**, no estimaciones de ninguna relación concreta. La matriz de confianza del expediente es un juicio, no una estimación estadística.
- Las relaciones con evidencia directa son una minoría; para pectoral, dorsal, partes del deltoides y zona lumbar sólo hay plausibilidad biomecánica o ninguna.
- **Relaciones más débiles:** peso muerto → isquiotibiales (0,5; sin estudio), asimetría lumbar entre peso muerto y peso muerto rumano, peso muerto con barra hexagonal frente a sumo, los aductores en sentadillas a una pierna (se cuentan 0 aunque lo plausible es algún crédito). Las porciones del deltoides se cubren con funciones, no con contador.
- Fuera del modelo: longitud muscular y rango de movimiento, cercanía al fallo, regiones dentro de un músculo, antropometría y respuesta individual.
- Muestras mayoritariamente de hombres jóvenes; mujeres, mayores y personas con limitaciones están poco representadas.
- Referencias con comprobación pendiente en documentos antiguos: el estudio de Brandão (2020) sobre tríceps citado en `docs/exercise-muscle-contributions.md` **no se pudo localizar** y no se usa como evidencia; en ese mismo documento Mannarino y cols. es de 2021, no 2019.

### 5.6 Qué opina el expediente y qué no se recomienda

Conclusión del expediente: el modelo es defendible como convención explícita de contabilización con una regla de medio crédito declarada; **mantener 0 / 0,5 / 1**; no adoptar una escala graduada de 0,25; añadir (decisión pendiente del propietario) una etiqueta de confianza por relación, no un decimal; no ponderar el crédito por RIR, por longitud muscular ni por antropometría; no derivar coeficientes de EMG; no convertir el tonelaje en estímulo. Los cambios que se aprueben son decisiones posteriores y no se han hecho.

### 5.7 Criterios para incorporar o modificar un coeficiente

Un coeficiente nuevo o modificado exige: (1) la relación evaluada y su evidencia o razonamiento biomecánico registrados en el registro de evidencia (`docs/muscle-evidence-registry`), con la clase D / I / B / X y las limitaciones; (2) que la escala admita el valor y que la evidencia lo sostenga a ese nivel de precisión (si no separa dos niveles, el menor); (3) un conjunto de contribuciones **nuevo y versionado**, nunca la edición del existente; (4) comparación con la configuración vigente sobre el motor real, en sombra; (5) que cambie **sólo** coeficientes, no prioridades; (6) decisión de publicar y decisión de activar, separadas. Hoy la política de la fase vigente (`EngineConfigPolicy.F9`) rechaza cambios de coeficientes.

---

## 6. Volumen y registros

Cinco cosas distintas que nunca deben mezclarse:

| Magnitud | De dónde sale | Dónde vive | Qué significa |
|---|---|---|---|
| **Volumen planificado** | La prescripción (`PlannedSession.PrescriptionJson`) | API de plan, `TrainingVolumeBreakdown` | Series que el motor propone, por ejercicio y, con coeficientes, por músculo |
| **Volumen registrado** | `WorkoutSetLog` (`Completed`, `WeightKg`, `Repetitions`) | Historial, estadísticas | Lo que la persona anotó |
| **Volumen realizado** | Cotejo entre lo prescrito y lo registrado de una sesión | `GET …/sessions/{id}/realization` | Series prescritas, completadas, ausentes y adicionales por ejercicio |
| **Tonelaje** | Peso × repeticiones | `volumeKg` y `totalLoadKg` en el progreso | Carga movida; **no** estímulo hipertrófico |
| **Series equivalentes por músculo** | Series con sus coeficientes | `LoadMetrics`, progreso, desglose | Convención de cuenta (capítulo 5) |

### 6.1 Volumen realizado: qué existe

`SessionRealization.Of` (`Trazo.Application/Planning/SessionRealization.cs`) y la ruta `GET /api/v1/plans/current/sessions/{sessionId}/realization` devuelven para una sesión **con registro**:

```json
{
  "sessionId": "…",
  "outcome": "Completed",
  "prescribedSets": 9,
  "completedSets": 6,
  "missingSets": 4,
  "extraSets": 1,
  "exercises": [
    { "exerciseId": "squat", "prescribedSets": 4, "completedSets": 4, "status": "AsPrescribed" },
    { "exerciseId": "row", "prescribedSets": 3, "completedSets": 1, "status": "Partial" },
    { "exerciseId": "curl", "prescribedSets": 2, "completedSets": 0, "status": "NotPerformed" },
    { "exerciseId": "dip", "prescribedSets": 0, "completedSets": 1, "status": "NotInPrescription" }
  ]
}
```

Reglas: sólo cuentan las series con `Completed = true` y con la regla de conteo efectivo (los segmentos suman 0,5); una serie no completada **no** está hecha y las series previstas nunca se cuentan como hechas; las series ausentes se calculan sólo sobre lo prescrito; lo adicional se muestra aparte y **no compensa** una ausencia; no se mezclan kilos ni volumen muscular. Una sesión sin registro responde 404 (`session_not_found`). Estados: `AsPrescribed`, `Partial`, `NotPerformed`, `NotInPrescription`.

**Lo que no existe.** No hay volumen realizado **por músculo** expuesto en ninguna ruta, ni pantalla Android para el volumen realizado. El servicio `PerformedVolume` (`Trazo.Application/Planning/PerformedVolume.cs`) calcula, a partir del registro y de la configuración de cada registro, las series efectivas realizadas por músculo con la misma contabilidad de dosis; está en el código y probado, pero **no está conectado a ningún endpoint ni pantalla**. Quién lo ve (Free o Premium) y qué ventana de tiempo usa son decisiones pendientes del propietario.

### 6.2 1RM

`ProgressCalculator.EstimatedOneRepMax` aplica la fórmula de **Epley**: `peso × (1 + repeticiones / 30)`, redondeada a 0,1 kg; con una repetición es el propio peso; **sólo hasta 12 repeticiones** (por encima no da estimación). Es una estimación mostrada en el progreso (mejor estimación por ejercicio y registro de récord); no es una medición. Para sugerir cargas, `LoadEstimation` toma la mejor estimación de hasta las tres últimas sesiones con pesos 3:2:1 y exige dos sesiones con series utilizables; si queda por debajo de la carga más pesada usada, responde `lower_available` sin número.

### 6.3 Convención de la carga con mancuernas

El peso de una serie es el de **una** mancuerna (cada una de las dos, o la única). `DumbbellCount` indica cuántas lleva cada repetición. El total movido se deriva, no se almacena: `TotalLoadKg(peso, repeticiones, mancuernas, lados) = peso × repeticiones × mancuernas × lados`, con efecto desde el 29-12-2026 (`DumbbellConvention.EffectiveFrom`). Los registros anteriores se leen como se registraron.

### 6.4 Convención unilateral (repeticiones por lado)

Decidida el 29-12-2026 e implementada en backend y Android:

- En un ejercicio **unilateral** (`IsUnilateral`) las repeticiones se introducen **por lado**: 20 kg, 10 repeticiones con cada brazo se escribe como 10, no 20.
- En un ejercicio **bilateral** se introducen las repeticiones normales. Un ejercicio bilateral nunca se multiplica por lados.
- El registro lleva un marcador explícito, **`WorkoutLog.RepetitionConvention`**: `0` = no declarada (todo registro anterior y los de versiones antiguas de la app) y `1` = por lado. La petición del registro admite `repetitionConvention` con 0 o 1; cualquier otro valor se rechaza. La app lo envía como 1 cuando la sesión tiene algún ejercicio unilateral. No se usó una fecha: un usuario con la versión anterior sigue registrando de forma ambigua después de cualquier fecha.
- `totalLoadKg` de un ejercicio unilateral = `peso × repeticiones × mancuernas × 2`, **sólo** si el registro lleva el marcador 1, el ejercicio tiene `DumbbellCount` clasificado y el modo de carga es externo. Ejemplos: remo a un brazo, 20 kg × 10 por brazo, una mancuerna: 20 × 10 × 1 × 2 = 400 kg por serie; zancada caminando con dos mancuernas de 12 kg, 10 por pierna: 12 × 10 × 2 × 2 = 480 kg por serie. Mancuernas y lados son factores distintos y no se confunden.
- **Registros históricos con convención no declarada** (`RepetitionConvention = 0`): el dato puede ser por lado o total y nada lo dice; **nunca** se reinterpretan, multiplican ni recalculan y su `totalLoadKg` es nulo.
- **Casos donde el tonelaje no puede calcularse** (devuelve `null`): ejercicio unilateral con registro sin marcador; ejercicio sin `DumbbellCount` (propios, importados, sin clasificar); peso corporal, asistido o carga desconocida; series sin peso o sin repeticiones.
- No cambian `volumeKg` (peso × repeticiones registradas tal cual), el 1RM estimado ni el historial. Sólo `ProgressCalculator` lee `TotalLoadKg` (lo impone una prueba).
- Supuesto: el factor 2 asume que ambos lados se hicieron con el mismo peso y repeticiones, como prescribe el plan; los lados desiguales no se registran.
- La clasificación `IsUnilateral` de la semilla se auditó: 18 ejercicios de una sola extremidad; `cable-pallof-press`, `dead-bug` y `side-plank` se hacen por ambos lados pero no están marcados (no tienen carga externa clasificada, así que ningún total depende de ello). La bandera también alimenta la estimación de duración y la huella de selección, por lo que no se cambió.

**El tonelaje no equivale al estímulo hipertrófico.** Los kilos movidos describen trabajo mecánico externo; el estímulo depende de otras variables y el modelo de series equivalentes cuenta series, no kilos.

### 6.5 Diario, estadísticas e hitos

Vistas de sólo lectura sobre lo registrado, sin tablas nuevas y sin intervención del motor (`TrainingJournal`; `docs/training-journal.md`). Un **entrenamiento** es un registro con al menos una serie completada; un **récord** es una estimación de Epley que supera todas las anteriores de ese ejercicio; las series por músculo se resuelven con la configuración con la que se hizo cada entrenamiento (las que no se pueden resolver se declaran en `muscleWorkoutsNotCounted`). No se ofrece tiempo de entrenamiento porque los registros no tienen duración. Los hitos sólo cuentan lo que se acumula (días, semanas con actividad, récords, volumen, series, aniversarios): descansar no reinicia nada.

**Ejercicios asistidos.** El peso registrado es la ayuda recibida, así que más no es mejor: no generan 1RM estimado ni récord, y no se leen como mejora en la observación longitudinal, las recomendaciones ni el resumen de bloques. Queda una excepción abierta: el volumen total (peso × repeticiones) sigue sumando esa ayuda (INC-135).

**Historial importado.** El historial exportado de Strong o Hevy (CSV) se guarda en tablas propias (`imported_workouts`, `imported_sets`), no como registros de entrenamiento. Lo leen el Diario, las estadísticas, los hitos y el progreso; **no** lo leen los planes, la evidencia del motor, las adaptaciones, la comunidad ni los análisis. No se importan notas ni series de calentamiento; un ejercicio sin correspondencia segura con el catálogo conserva su nombre y sólo aparece en el Diario (`HistoryCsv`, `ExerciseNameMatcher`, `HistoryImportService`; `/api/v1/history-import`; `docs/history-import.md`).

**Notas por ejercicio y músculos por entrenamiento.** `GET/PUT /api/v1/exercise-notes` guarda un texto de hasta 200 caracteres por usuario y ejercicio (`exercise_notes`); entra en la exportación y el borrado de cuenta y no lo leen el motor, la comunidad ni los análisis. `GET /api/v1/plans/journal/{id}` añade `muscles`: series por músculo de ese entrenamiento, con el mismo cálculo y el mismo modelo por entrenamiento que el volumen semanal.

---

## 7. Backend y API

### 7.1 Organización y servicios

`Program.cs` configura autenticación JWT, políticas de autorización, límites de uso por grupo de rutas y serialización. Cada archivo de `Endpoints/` mapea un área (`PlansEndpoints`, `AuthenticationEndpoints`, `ExerciseCatalogEndpoints`, `AccountEndpoints`, `SubscriptionEndpoints`, `Admin*Endpoints`…). El servicio central es `TrainingPlanService` (EF Core), repartido en archivos parciales por tema (estadísticas, personalización, carga, días de entrenamiento, minutos de sesión, deshacer, escrituras, hechos del motor…); delega la lógica pura en `Trazo.Application` y `Trazo.Training`.

### 7.2 Endpoints principales

Todas las rutas del plan cuelgan de `/api/v1/plans` y exigen JWT; el grupo tiene límite de uso. Selección real:

| Ruta | Para qué |
|---|---|
| `GET /options`, `GET /programs`, `POST /programs/{id}` | Opciones del perfil (material, divisiones admitidas), programas prediseñados |
| `POST /` | Crear un plan generado |
| `POST /manual`, `PUT /current/manual` | Crear y editar un plan manual |
| `GET /current`, `/current/week`, `/current/block`, `/current/next`, `/sessions/{id}` | Plan, semana, bloque, siguiente sesión (y su estado de recuperación) |
| `POST /current/sessions/{id}/log`, `DELETE …/log` | Registrar y deshacer el último registro |
| `POST /current/sessions/{id}/skip` | Omitir una sesión a propósito |
| `GET …/exercises/{exerciseId}/alternatives`, `POST …/swap`, `POST …/exercises` | Alternativas, sustitución, añadir ejercicio |
| `GET …/exercises/{exerciseId}/explanation` | Explicación estructurada de la elección |
| `GET …/sessions/{id}/realization` | Series prescritas frente a realizadas |
| `GET /current/adaptations`, `/current/volume-decisions` | Qué ajustó el motor; decisiones de volumen por músculo |
| `GET /current/load`, `/current/blocks/summary`, `/progress`, `/current/history`, `/current/recommendations` | Carga, resúmenes, progreso, historial |
| `GET /journal`, `/journal/{workoutId}`, `/statistics?period=&anchor=`, `/achievements` | Diario de entrenamientos, estadísticas por periodo y perfil deportivo (sección 6.5); gratuitas |
| `GET/POST /current/load-recommendations…` | Propuestas de carga aceptables o descartables |
| `PUT /current/training-days`, `/current/session-minutes`, `/current/muscle-priorities`, `/current/limitations` | Personalización |
| `GET /current/frequency` y propuestas | Reorganización de frecuencia |
| `POST /current/reschedule`, `POST /current/archive`, `GET /pain-holds` | Reprogramar, archivar, retenciones por dolor |

Otras áreas: `/api/v1/auth/*` (registro, entrada, Google, 2FA, renovación, cierre), `/api/v1/exercises/*` (catálogo y detalle localizado), `/api/v1/account/*` (exportación, idioma, consentimientos, huso horario, borrado), `/api/v1/subscription/*`, `/api/v1/app/version-policy`, `/api/v1/community/*` (sección 7.7), y `/api/v1/admin/*`.

### 7.3 Contratos representativos

**Crear plan** (`POST /api/v1/plans`):

```json
{ "goal": "Hypertrophy", "experience": "Intermediate", "totalWeeks": 12, "schedulingMode": "Sequence",
  "sessionsPerPeriod": 3, "maxSessionMinutes": 75, "availableEquipment": [], "excludedExerciseIds": [], "limitations": [] }
```

**Registrar sesión** (`POST /api/v1/plans/current/sessions/{id}/log`), campos relevantes:

```json
{ "outcome": "Completed", "nonCompletionReason": "None", "recovery": "Good", "sessionRpe": 7,
  "painReported": false, "clientRequestId": "…", "repetitionConvention": 1,
  "sets": [{ "exerciseId": "single-arm-db-row", "setNumber": 1, "weightKg": 20, "repetitions": 10, "rir": 2, "completed": true }] }
```

Reglas: las series deben pertenecer a la sesión (si no, `400 invalid_log`); máximo 60 series; número de serie 1–12; una sesión se registra una sola vez (`409 session_already_logged`); un mismo `clientRequestId` con el mismo contenido devuelve el primer resultado (reintento seguro) y con contenido distinto se rechaza con `409 request_id_reused`. La respuesta incluye la sesión actualizada y el **informe de adaptación**.

**Ejercicio de una sesión** (fragmento): `exerciseId`, `name`, `order`, `sets`, `minRepetitions`, `maxRepetitions`, `targetRir`, `restSeconds`, `progressionRule`, `targetLoadKg`, `loadBasis`, `warmupSets`, `primaryMuscles`, `secondaryMuscles`, `swappedFromExerciseId`, y los campos de carga `loadMode`, `dumbbellCount` y `isUnilateral`.

**Progreso** (`GET /api/v1/plans/progress`): por ejercicio, puntos con `topWeightKg`, `repsAtTop`, `estimatedOneRepMaxKg`, `volumeKg`, `sets` y `totalLoadKg` (nulo cuando no se puede calcular).

La forma real de las respuestas la fija `tests/Trazo.UnitTests/Planning/AppContractShapeTests.cs`, que lee las respuestas reales y puede escribir los *fixtures* que usan las pruebas de la app.

### 7.4 Validación, autenticación y errores

La forma y los rangos de un registro se validan en `LogSessionValidator`; la pertenencia de los ejercicios a la sesión, en el servicio. Los errores son *problem details* con `title` estable (`no_active_plan`, `active_plan_exists`, `session_not_found`, `session_already_logged`, `session_out_of_window`, `plan_generation_failed`, `invalid_log`, `not_allowed`…) y errores de validación por campo. Los textos de error siguen `Accept-Language` (español por defecto; inglés; el resto de idiomas de la app se responden en inglés hasta que se traduzcan).

### 7.5 Compatibilidad entre versiones

Las respuestas **sólo añaden campos**; nunca se renombran ni se quitan. Los campos nuevos tienen valor por defecto en la app (`isUnilateral = false`, `repetitionConvention = null`). Una app antigua ignora lo que no conoce; un servidor antiguo ignora los campos que la app nueva envía. `X-Client-Capabilities` permite que el servidor responda sólo con lo que la versión sabe presentar. `GET /api/v1/app/version-policy` entrega a la app el código de versión Android mínimo y el recomendado (ajustes del servidor editables por un superadmin, no constantes del código); la app muestra un aviso de actualización recomendada u obliga a actualizar. Los cambios de `minSdk` o de esas versiones se avisan siempre con los valores exactos antes de hacerlos.

### 7.6 Migraciones

Sólo aditivas. Una migración nueva es compatible hacia atrás con la versión anterior del código. Ejemplo reciente: `20261229140000_WorkoutRepetitionConvention` añade `RepetitionConvention integer NOT NULL DEFAULT 0` a `workout_logs`, sin reescribir ninguna fila; el código anterior la ignora. `20261229100000_ExerciseDumbbellCount` añade `DumbbellCount` nulo. El *snapshot* del modelo se mantiene al día (`ModelSnapshotTests` lo comprueba). Las migraciones escritas a mano llevan `[DbContext]` y `[Migration]` explícitos. Un *rollback* de código no revierte el esquema (ver capítulo 13).

### 7.7 Comunidad (v1)

Grupos pequeños y privados para mantener la constancia. Detalle en `docs/community.md`.

- **Interruptor y límites:** ajustes `Community:Enabled` (apagado por defecto; activado en producción el 29-12), `Community:MaxMembers` (8; admite 2–20) y `Community:MaxGroups` (3; admite 1–10). Los cambia un superadmin.
- **Datos:** nueve tablas `community_*` (migración `20261229180000_CommunityV1`, sólo aditiva). La actividad compartida **no se almacena**: se calcula al leer a partir de `workout_logs`, y sólo desde que la persona activa el compartir en ese grupo.
- **Qué sale de la cuenta:** el alias del grupo, los días con entrenamiento registrado y los hitos. Con un segundo consentimiento (`SharingDetailSince`, migración `20261230100000_CommunityWorkoutDetail`, decisión de producto; desplegado el 30-12; sin probar en un móvil), también los músculos y los nombres de los ejercicios. Nunca pesos, repeticiones, series, notas, dolor ni datos de salud.
- **Acceso:** toda operación parte de la pertenencia del solicitante; un grupo ajeno responde igual que uno inexistente. Las invitaciones son códigos de un solo uso, caducan a los 7 días y sólo se guarda su hash.
- **Ciclo:** un administrador por grupo, ánimos (uno por actividad), retos mensuales cooperativos sin clasificación, avisos push sin nombres.
- **Moderación y baja:** denuncias con motivo cerrado, atendidas desde el panel; aviso al personal; borrado a los 12 meses (`CommunityRetentionWorker`). La baja de cuenta y la exportación cubren los datos de Comunidad.
- **Pendiente:** prueba con dos móviles reales, notificaciones push reales y enlace verificado (INC-139); validación de la edad mínima (16, declarada) y aprobación de Google de los formularios de Play.

---

## 8. Android

### 8.1 Organización

Una aplicación (`app/`), Kotlin, Jetpack Compose con Material 3, paquete `com.trazo.android`. Dependencias principales (de `app/build.gradle.kts`): Compose BOM 2025.10.00, Navigation Compose 2.9.6, Lifecycle 2.9.4, Retrofit 2.11.0 con conversor Gson, OkHttp 4.12.0, Coil 2.7.0, Coroutines 1.10.2, WorkManager 2.10.0, Play Billing 9.1.0, Credential Manager con Google ID, Firebase Messaging y el *install referrer*. `minSdk` 26, `targetSdk` y `compileSdk` 36.

| Paquete | Contenido |
|---|---|
| `ui/` | Pantallas Compose y ViewModels, por área: `plan`, `workout`, `progress`, `journal`, `community`, `share`, `catalog`, `account`, `billing`, `energy`, `manual`, `onboarding`, `referral`, `nav`, `common`, `theme` |
| `data/api` | Interfaces Retrofit (`Apis.kt`, `AppVersionApi`, `EnergyApi`, `ExportApi`, `FeedbackApi`) |
| `data/model` | Modelos de la API (`Models.kt`) |
| `data/repo` | Repositorios (`PlanRepository`, cuenta, facturación, consentimientos, idioma, versión) |
| `data/net` | `NetworkModule` (interceptores, autenticador de tokens), `ApiResult`/`ApiError` |
| `data/local` | Almacenes en disco (`JsonFileStore`), cifrado local (`LocalCipher`), idioma, tema |
| `data/sync` | `PendingLogSync` (WorkManager) |
| `auth/` | Entrada, almacén seguro de tokens (`SecureTokenStore`), renovación de sesión, Google, TOTP |
| `push/`, `diagnostics/` | FCM y notificador; informe de errores y seguridad |

`AppContainer` construye las dependencias a mano (sin marco de inyección). La navegación vive en `ui/nav/AppRoot.kt` con cuatro pestañas: Plan, Progreso, Comunidad y Cuenta (el catálogo de ejercicios dejó de ser pestaña y se abre desde Plan y Cuenta), y rutas para sesión, entrenamiento, plan manual, bloque, historial, ajustes, programas, días de entrenamiento, *onboarding*, Premium y borrado de cuenta.

### 8.2 Estados y errores

Las llamadas devuelven `ApiResult`; un fallo es un `ApiError` con `kind` (`Network`, `Unauthorized`, `SubscriptionRequired`, `NotFound`, `Conflict`, `Validation`, `Server`, `Unknown`), el `code` estable que el servidor pone en el `title` del problema, los errores por campo y una referencia de incidente (`traceId`) que se enseña a la persona y coincide con el registro del servidor. La interfaz traduce el código a texto en el idioma de la persona. Un 404 sin código significa «el servidor no lo ofrece aún» (la app retira la función) frente a un error ordinario.

El `TokenAuthenticator` renueva el token de acceso (60 min) cuando el servidor responde 401 y reintenta una vez; una sesión rechazada termina, una que no pudo renovarse ahora (sin red, límite de uso, servidor caído) se conserva.

### 8.3 Persistencia local y trabajo sin conexión

No hay base de datos local (no se usa Room). Se guardan archivos JSON (`JsonFileStore`): escritura mediante archivo temporal para que un fallo no deje un archivo a medias; cifrados con una clave del *Keystore* cuando hay `LocalCipher`; un archivo ilegible se trata como inexistente y se aparta si contiene datos que no existen en otro sitio. Almacenes: catálogo en caché, plan pendiente, **cola de registros pendientes** (`PendingLogQueue`, un registro por sesión), **borrador de entrenamiento** (`WorkoutDraftStore`). `PendingLogSync` entrega la cola con WorkManager cuando hay conexión, con reintento exponencial; el `clientRequestId` del registro hace segura la repetición. Si la persona retira el consentimiento de datos de salud, los registros pendientes se envían sin sus marcas de dolor, molestias y enfermedad.

### 8.4 Pantalla de entrenamiento y convenciones de registro

`WorkoutScreen`/`WorkoutViewModel` construyen el `LogSessionRequest` (`WorkoutViewModel.buildLogRequest`). Las columnas dependen del modo de carga del ejercicio. Para un ejercicio con `dumbbellCount` la columna de peso lleva un icono «i» con la explicación de la convención de mancuernas; para un ejercicio unilateral (`isUnilateral`) la cabecera de repeticiones dice «por lado» (`workout_reps_per_side`) y la petición lleva `repetitionConvention = 1` si la sesión incluye alguno. Un servidor antiguo que no envía `isUnilateral` se lee como bilateral.

### 8.5 Funciones de explicación

`ExplanationModel` (puro, cinco estados; un código desconocido degrada a una línea etiquetada, nunca se oculta), `ExplanationSheet`, `SessionViewModel.explain` (plan manual: sin llamada; 404 sin código: se retira el enlace). Idoneidad de alternativas en la ventana de sustitución (`AlternativeSuitabilityText`) y partes del volumen (`VolumeBreakdown`: última semana; listas desalineadas se ignoran; el secundario se deriva de total − directo, una sola vez). La pantalla de ajustes del plan (`/adaptations`) enseña el informe de ajustes. **No existe pantalla para volumen realizado ni para `volume-decisions`.**

### 8.5 bis Progreso y Comunidad

**Progreso** (`ui/journal`) tiene cuatro secciones: Resumen, Diario (calendario y detalle de cada entrenamiento, junto al anterior de cada ejercicio), Análisis (periodos comparados con el equivalente anterior y resúmenes de semana, mes y año) y Perfil (totales e hitos). Las tarjetas para compartir (`ui/share`) se componen en el móvil y la persona elige qué aparece; no se envía nada hasta que elige una aplicación. **Comunidad** (`ui/community`, `data/community`) sólo presenta lo que calcula el servidor; los enlaces `/invite/…` abren la app. Diario, análisis, perfil y Comunidad piden los datos al servidor y **no tienen copia local**: sin conexión no se muestran.

### 8.6 Internacionalización

29 conjuntos de recursos de cadenas: inglés (por defecto), español, catalán, gallego, euskera, portugués, francés, italiano, alemán, neerlandés, danés, noruego bokmål, sueco, finés, polaco, checo, eslovaco, esloveno, croata, bosnio, serbio (latino), macedonio, ruso, griego, turco, árabe, japonés, coreano y chino. La app envía su idioma en `Accept-Language` con inglés de reserva; los textos del servidor sólo están traducidos al español y al inglés, el resto de idiomas los recibe en inglés. Los nombres de ejercicio se localizan por separado (`ExerciseLocalization`). Una revisión por hablantes nativos de los 28 idiomas distintos del español **está pendiente**.

### 8.7 Compatibilidad de versiones

`GET /api/v1/app/version-policy` entrega un código de versión mínimo y otro recomendado. `AppVersionRepository` usa el mínimo para el aviso obligatorio. El aviso que se puede descartar lo decide Google Play (*In-App Updates*, `StoreUpdates`): sale cuando Play ofrece a esa persona una versión más nueva, una vez por versión. El código recomendado del servidor sólo lo leen las versiones de la app anteriores a este cambio. La app declara sus capacidades en `X-Client-Capabilities`. Todos los campos nuevos de modelo tienen valor por defecto para tolerar un servidor anterior. Las pruebas de contrato (`app/src/test/resources/contract/`) usan respuestas reales del servidor.

---

## 9. Persistencia y datos

### 9.1 PostgreSQL y EF Core

Producción y la CI de PostgreSQL usan PostgreSQL; las pruebas unitarias y de API se ejecutan en SQLite en memoria y la CI las repite sobre PostgreSQL (`TRAZO_TEST_POSTGRES`). Las listas se guardan como texto JSON para que el mismo mapeo funcione en ambos. Para ello existen restricciones que **sólo** PostgreSQL aplica (disparadores de sólo anexado, índices parciales); su comportamiento se comprueba en el *job* de PostgreSQL.

### 9.2 Entidades y relaciones

`TrainingPlan` 1—N `TrainingPlanPhase`; `TrainingPlan` 1—N `TrainingMesocycle` 1—N `PlannedSession`; `PlannedSession` 1—0..1 `WorkoutLog` 1—N `WorkoutSetLog`; `WorkoutLog` 1—N `PlanAdaptation` (los ajustes que provocó); `PlannedSession` 1—N `PlanEngineFact` (una por ejercicio). Los datos personales se eliminan en cascada con la cuenta y se incluyen en la exportación (`GET /api/v1/account/export`); pruebas de guarda comprueban que borrado y exportación cubren cada tabla personal.

### 9.3 Integridad

Índices únicos: un plan activo por usuario; una sesión → un registro; un hash de token de compra → un usuario. Disparadores PostgreSQL rechazan UPDATE/DELETE/TRUNCATE sobre las tablas selladas de configuración y el registro de activaciones, y UPDATE/TRUNCATE sobre `plan_engine_facts`. La capa de aplicación (`TrazoDbContext`) también rechaza cambios en filas selladas.

### 9.4 Compatibilidad histórica y semántica de los registros

- **Un registro no se reinterpreta.** Cada entrenamiento y cada bloque se leen con la configuración bajo la que se hicieron (el bloque guarda `EngineConfigId`, versión del motor y huella del catálogo); activar una configuración posterior no recalcula estadísticas anteriores.
- **Instantáneas, no referencias vivas.** Los nombres y versiones del catálogo en una prescripción son instantáneas; ediciones posteriores del catálogo no reescriben el historial.
- **Dos instantes por registro.** `LoggedAt` (cuándo se registró) y `PerformedAt`/`PerformedOn` (cuándo ocurrió, en el huso de la persona); un entrenamiento se puede registrar para un día anterior.
- **Convenciones con marcador.** `RepetitionConvention` (0 sin declarar, 1 por lado) y la regla de mancuernas con vigencia desde `DumbbellConvention.EffectiveFrom` separan lo registrado con un significado conocido de lo ambiguo.
- **Deshacer.** `DELETE …/log` elimina el último registro (sólo si no hay uno posterior ni un bloque generado después) y revierte los cambios que hizo sobre sesiones pendientes mientras sigan como los dejó.

### 9.5 Tratamiento de las configuraciones científicas

Se guardan como filas **inmutables** en tablas propias con su hash SHA-256 (capítulo 10). El motor lee el contenido sellado, no las columnas vivas del catálogo, para los ejercicios que la configuración conoce.

---

## 10. Configuración científica y catálogo

### 10.1 Qué se configura

Tres cosas que pueden cambiar por separado: el **conjunto de contribuciones** (cuánto cuenta cada ejercicio para cada músculo), el **modelo de prioridades** (cómo se ordenan los ejercicios, con su especificidad de levantamiento) y la **regla de selección**. Un **manifiesto** (`configId`) nombra exactamente uno de cada y un **registro de activaciones** dice cuál está en vigor.

| Tabla | Contenido | Inmutable |
|---|---|---|
| `engine_contribution_sets` | Coeficientes por ejercicio y grupo, en JSON canónico, con SHA-256 | Sí |
| `engine_priority_models` | Prioridad heredada y especificidad de cada ejercicio | Sí |
| `engine_selection_rules` | Parámetros de la regla (la regla `0` describe el código del motor) | Sí |
| `engine_configs` | Manifiesto: conjunto, modelo, regla, versión mínima del motor, padre, clase de cambio, hash | Sí |
| `engine_activations` | Registro de activaciones: manifiesto, ámbito, quién y por qué; una línea `Shadow` nunca surte efecto | Sí (sólo se anexa) |
| `engine_audit_events`, `engine_audit_actors` | Auditoría de operaciones de configuración | Sólo se anexa |

La configuración vigente en producción es la **`configId 1`** (conjunto 1, modelo 0, regla 0): lo que el motor consumía la primera vez que arrancó esta versión, **capturado** de la tabla del catálogo y no tecleado. Se rechaza (no se repara) un catálogo vacío, un id repetido, un coeficiente negativo o no representable.

### 10.2 Versionado, validación y hash

El contenido se escribe en forma canónica (`EngineCanonical`: cuatro decimales, orden ordinal) y se calcula su **SHA-256**. Un **hash** es la huella del contenido: el mismo contenido da siempre el mismo hash, sea cual sea el orden o la grafía de los números, y cualquier cambio —por mínimo que sea— lo cambia. Sirve para comprobar que lo que corre es exactamente lo revisado. `EngineConfigValidator` valida con reglas V-C (contribuciones), V-P (prioridades) y V-E (manifiesto), cerrado ante fallos. **Un manifiesto cambia exactamente una de las tres cosas** (`changeKind`: `legacy`, `selection`, `priorities`, `coefficients` o, desde el 28-12-2026, `catalog_addition`); prioridades y coeficientes nunca se activan en el mismo paso.

### 10.3 Protección de la configuración activa

- Filas selladas: la aplicación se niega a modificarlas y PostgreSQL lo impide con disparadores. Una corrección es una versión nueva; una reversión es una línea nueva del registro de activaciones.
- **Publicar no es activar.** Publicar escribe filas inmutables y no cambia ningún comportamiento; activar añade una línea al registro. La política de la fase vigente (`EngineConfigPolicy.F9`) rechaza cambios de coeficientes.
- `IEngineFieldGuard` informa a los escritores de qué ejercicios están sellados: el sembrador del catálogo no reescribe las tres columnas que el motor lee; la consola responde 409 si una edición las toca; la importación de biblioteca conserva los valores almacenados.
- `/health/ready` informa de la configuración válida y de que los hashes esperados coinciden. La verificación funcional del despliegue (`EngineFunctionalCheck`) comprueba que ambos proveedores cubren todo ejercicio activo; es una barrera y no debe relajarse para que pase.
- Operaciones sensibles de configuración (publicar, activar, revertir) exigen superadmin, segundo factor y una prueba de identidad reciente; todas quedan en el registro de auditoría.
- **Sin *fallback* silencioso:** si no hay configuración aplicable las operaciones que la necesitan fallan; el motor nunca continúa con las columnas vivas.

### 10.4 Cómo se incorporan ejercicios

1. Se añade la ficha completa a la semilla del catálogo (`Seeds/exercise-catalog.json`), con metadatos **revisados** (patrón, músculos, contribuciones, nivel, material, rangos de repeticiones, limitaciones, técnicas permitidas, modo de carga y, si procede, `dumbbellCount` y `isUnilateral`).
2. Un ejercicio nuevo es **desconocido** para toda configuración sellada y el despliegue lo rechaza (la verificación funcional lo detecta). Cubrirlo exige un conjunto y un modelo nuevos. `catalog_addition` es la excepción acotada para esto: *sólo añade* ejercicios que ningún contenido anterior conoce, cada uno declarado completo, y no puede cambiar nada de lo que ya existe.
3. Cuatro pasos separados: **preparar** (una declaración revisada `Seeds/engine-addition-<id>.json`), **validar** (no escribe nada), **publicar** (selladas en una transacción, con los hashes revisados del padre; exige superadmin, segundo factor y prueba reciente) y **activar o revertir** (una línea del registro).
4. Un ejercicio **inactivo** (`IsActive = false`) existe en el catálogo y en el contenido sellado pero el motor no lo propone ni la verificación funcional exige cubrirlo.

### 10.5 D-35

D-35 es el par de ejercicios *pullover* y *extensión de tríceps sobre la cabeza sentado con mancuerna*. **Permanece inactivo por decisión expresa del propietario**: no se ha publicado, sellado ni activado ninguna configuración para ellos y ninguno se propone en un plan. No existe ninguna operación pendiente de ejecución automática; cualquier activación futura sería una acción explícita del propietario por el procedimiento de `docs/catalog-addition.md`.

### 10.6 Proceso de validación de cambios científicos

Evidencia registrada (`docs/muscle-evidence-registry`) → propuesta versionada → comparación con la configuración vigente sobre el motor real, en sombra (`ShadowComparison`) → revisión → publicar → decisión aparte de activar. El marco de calibración de `Trazo.Training/Calibration` y los documentos de `docs/decimal-contributions` son trabajo de investigación de las fases F5–F12: propuestas y evaluaciones **no activadas**.

---

## 11. Seguridad y permisos

### 11.1 Autenticación

- Correo y contraseña (`PasswordHasher<TrazoUser>` de ASP.NET Core) y entrada con Google (Credential Manager en la app, comprobación del token en el servidor, con *nonce*).
- Token de acceso JWT de 60 minutos (con `sub`, correo, nombre, rol y `jti`); token de renovación de 30 días almacenado **con hash**, con rotación (`ReplacedByTokenHash`) y revocación; cierre de una sesión o de todas.
- **Autenticación en dos factores TOTP** opcional, con códigos de recuperación (`AuthRecoveryCode`), clave protegida (`ProtectedAuthenticatorKey`, *Data Protection*) y *anti-replay* por paso (`LastTotpStep`).
- Bloqueo: cinco fallos de entrada (o de segundo factor) bloquean la cuenta 15 minutos.
- El rol se vuelve a comprobar contra la base de datos al validar un token: un cambio de rol surte efecto aunque el token siga vivo.
- Verificación de correo y restablecimiento por enlaces con *token* de un solo uso (`EmailActionToken`, con hash).

### 11.2 Autorización

Políticas: `SuperadminPolicy` (configuración global, usuarios, registros, incidencias, motor), `StaffPolicy` (`admin` y `superadmin`: revisiones de plan), `FiscalPolicy` (`superadmin`, `accountant`), `MarketingPolicy` y `ReferralEndpoints.ManagementPolicy` (`superadmin`, `commercial`). Todo dato del plan se resuelve **dentro** del plan activo del usuario: la sesión de otro se responde con 404 (nunca 403, para no revelar existencia).

**Premium.** La suscripción se verifica con Google Play Billing en el servidor (`purchases.subscriptionsv2.get`); el cuerpo de las notificaciones RTDN no se confía y el servidor consulta de nuevo. La exigencia de suscripción es un **interruptor de configuración** (`Billing:Enforced`) apagado por defecto; con él activo, algunas operaciones del plan generado (creación, adaptación automática, explicaciones) piden acceso y devuelven `402 subscription_required`; la creación y edición de planes manuales es gratuita. El estado de ese interruptor en producción es un ajuste operativo que no se documenta aquí.

### 11.3 Administración y protección de operaciones sensibles

La consola Angular usa la misma API bajo `/api/v1/admin`. Las acciones destructivas o de configuración (borrado de cuenta de otro usuario, motor) piden confirmación explícita y, en configuración del motor, reautenticación (`Reauthenticator`: contraseña o token de Google, más código de segundo factor si lo tiene activo). El último superadmin activo no se puede borrar.

### 11.4 Límites de uso y entrada

Límites por grupo de rutas, en ventanas fijas de un minuto (políticas `plans`, `account`, `analytics`, `session`, `diagnostics`, `feedback`, suscripción, push, lista de espera, referidos y otras). Cada límite se lee de los ajustes en tiempo de ejecución; este documento no fija sus valores porque son configurables. Los errores devuelven una referencia de incidente que correlaciona la respuesta con el registro del servidor. HSTS y cabeceras reenviadas se configuran en el host.

### 11.5 Auditoría

`engine_audit_events` (operaciones de configuración del motor con actor, prueba de identidad y resultado), `FiscalAudit`, `PlanAdaptation` (cada decisión que cambia un plan, con autor), `plan_engine_facts` (hechos de selección), registros de aplicación en la consola y `ErrorTicket` para excepciones inesperadas y caídas de Android. Los tickets de error agrupan; las versiones de release suben su *mapping* de R8 para desofuscar trazas.

### 11.6 Protección de datos

- Consentimientos: investigación (`ResearchConsent`) y datos de salud (`HealthConsentAt`/`Withdrawn`); los datos de dolor, molestias y enfermedad sólo se guardan con el consentimiento de salud.
- Exportación (`GET /account/export`) y borrado: desde la app con reautenticación, desde una página web pública sin la app (`/account/delete`, con correo de confirmación) y por un superadmin. Pruebas de guarda impiden olvidar una tabla personal.
- Los tokens de compra se guardan con hash (y protegidos). Las copias de seguridad están cifradas (age) hacia Google Drive.
- Las páginas de privacidad y condiciones incluyen Comunidad desde la PR #484; su revisión como texto definitivo está **pendiente** y es un requisito para la versión 1.0.

---

## 12. Pruebas y calidad

Se distinguen tres cosas que **no son equivalentes**: pruebas automatizadas, simulaciones y validaciones en dispositivo físico.

### 12.1 Pruebas automatizadas

- **Backend** (`tests/Trazo.UnitTests`, xUnit): 5 919 pruebas en los fragmentos unitarios de la última CI (13 omitidas), 199 repetidas sobre PostgreSQL y la rúbrica aparte. Incluyen pruebas de unidad del motor, de integración con un *host* ASP.NET por prueba y base SQLite, y pruebas sobre PostgreSQL. Invariantes fijados: determinismo, igualdad byte a byte sin configuración, «ausente no es cero», sin doble crédito, decisiones del usuario no atribuidas al motor, cobertura de borrado y exportación, `deploy.yml` sólo con `workflow_dispatch`. `AppContractShapeTests` fija la forma de las respuestas que usa la app; `ModelSnapshotTests` el *snapshot* de EF; `DumbbellConventionTests` y `RepetitionConventionApiTests`, la convención de cargas y unilateral. Una ejecución local completa dura unos 56 minutos, por lo que se usan filtros dirigidos (`--filter`) y la CI.
- **Android** (`app/src/test`, 68 archivos de pruebas, JUnit): repositorios, modelos, almacenes (cifrado, colas), contrato con respuestas reales, cálculo de carga, internacionalización. **Pruebas instrumentadas** (`app/src/androidTest`, 8 archivos) de pantallas Compose, que la CI ejecuta en un emulador.
- **Integración backend–Android:** las respuestas reales del servidor se guardan como *fixtures* (`alternatives.json`, `explanation.json`, `progress.json`) que prueban el lector de la app.

### 12.2 CI

| Flujo | Qué hace |
|---|---|
| `Backend CI` | Se ejecuta en cada PR y en cada *push* a `main`. Trabajos: `test` en fragmentos (`heavy-1`, `heavy-2`, `rest`; `rest` es el complemento de los demás para que una clase nueva se ejecute siempre), rúbrica de adaptación en seis partes (`scorecard (0..5)`) con su veredicto, `test (postgres)`, `nginx` y `deploy-scripts`. En `main` no se repiten las pruebas si el árbol de código es exactamente el que una PR ya aprobó (`find-tested-tree.sh`) |
| `Admin Web CI` | Compilación y pruebas de la consola Angular |
| `Android CI` | `lintDebug`, `testDebugUnitTest`, `assembleDebug`, `bundleRelease` y, en trabajo aparte, las pruebas instrumentadas en emulador |
| `Android Release` | Tras un *push* a `main` y con `Android CI` verde, firma y sube el AAB a la pista indicada (por defecto `alpha`, prueba cerrada) y envía el *mapping* de R8 |
| `Deploy TRAZO` | Sólo manual (sección 13) |

Una prueba conocida de comportamiento intermitente (`AdminOverviewApiTests`, «database is locked» de SQLite) se resuelve relanzando el trabajo fallido.

### 12.3 Validación científica del motor

- **Rúbrica de generación y adaptación** (`docs/engine-scorecard.md`): criterios fijados antes de medir; ejecuta planes enteros de personas simuladas. Resultado vigente (motor 0.42.0): la rúbrica de generación pasa 11 de sus 13 criterios; los dos que no alcanzan su objetivo (G10, proporciones; G11, tiempo usado) están **aceptados por decisión del propietario el 29-12-2026 como métricas descriptivas**, no como defectos ni trabajo pendiente. La propia rúbrica advierte: una puntuación alta **no es validación científica**; dice que el motor se comporta como se diseñó, no que la gente crezca más, se haga más fuerte o siga entrenando.
- **Simulaciones**: la «respuesta» del usuario simulado es una entrada de cada escenario. Demuestran cómo reacciona el motor, no que esa reacción mejore a nadie.
- **Comparación en sombra** (`ShadowComparison`): evalúa una configuración candidata sin afectar a nadie.
- **Validación en dispositivo físico:** los registros del proyecto anotan una ronda manual en un móvil el 29-11-2026 (entrenamiento y plan) cuyos hallazgos se corrigieron después; este documento no ha podido volver a comprobarlo, y el plan de pruebas en dispositivo (`docs/device-test-plan-xiaomi.md`) declara que en él no se ha ejecutado nada todavía. Esa validación **no se ha repetido** sobre las versiones posteriores: las funciones recientes (sustitución con idoneidad, explicaciones, ayuda de mancuernas, columna «por lado») se probaron con pruebas instrumentadas en emulador, no en un dispositivo físico. Está pendiente una validación en dispositivo de esa versión.

### 12.4 Criterios de aceptación

Un cambio se integra cuando: la CI completa está en verde; los cambios de contrato son aditivos y están cubiertos por una prueba de forma; una migración es compatible hacia atrás; un cambio de motor no altera los *golden tests* de planes clásicos salvo decisión explícita y documentada; un cambio de configuración científica cumple el proceso de la sección 10.6; y la documentación afectada se actualiza.

---

## 13. Despliegue y operación

### 13.1 Infraestructura real

Un servidor doméstico (`weirdfish`) con Linux, `nginx` como proxy inverso con TLS, el servicio `trazo.service` (systemd), PostgreSQL y un *runner* de GitHub Actions autoalojado que sólo usa el despliegue. Dirección pública: `https://trazostrength.duckdns.org`. Las versiones desplegadas se instalan como directorios `/opt/trazo/releases/<sha>` con el enlace simbólico `/opt/trazo/current`. Se conservan las cinco últimas.

### 13.2 CI/CD y proceso de despliegue

`deploy.yml` tiene **exclusivamente** el disparador `workflow_dispatch`: fusionar una PR no despliega nada (una prueba impide que otro flujo lo inicie). Pasos: se elige la confirmación (40 caracteres hexadecimales, `main` o un ancestro de `main`) y se ejecuta *Deploy TRAZO* sobre `main`. Antes de tocar nada, `verify-deploy-request.sh` (leído desde la punta de `main`, no del commit pedido) comprueba el formato del id, que sea `main` o ancestro, que `Backend CI` terminó con éxito **para ese commit como *push* a `main`**, que no sea la versión ya activa (salvo `redeploy`) y que el host no tenga ya ese directorio. Después: se comprueba que el espacio de trabajo es exactamente ese commit, runtime de ASP.NET Core 10, restauración, auditoría de vulnerabilidades .NET (las altas o críticas detienen), compilación, publicación, compilación de la consola con `npm audit`, el **ayudante atómico** `trazo-deploy` (bloqueo, diario, comprobación de preparación, identidad y hashes del motor, humo funcional y **reversión automática**), y comprobación de rutas públicas. Un solo despliegue a la vez (`concurrency: trazo-production`).

### 13.3 Configuración y migraciones

Configuración por variables de entorno y por ajustes en base de datos (`app_settings`; prioridad: base de datos > entorno > valor por defecto). Los secretos nunca se versionan. El **asistente de primer arranque** deja la configuración no necesaria para arrancar (Google, correo, notificaciones, Play) en la consola. Las migraciones se ejecutan al arrancar el servicio.

### 13.4 Preparación y comprobaciones posteriores

`GET /health/ready` devuelve el estado, la disponibilidad de la base de datos y la identidad de la configuración del motor y de sus hashes. Tras un despliegue se comprueba: la versión enlazada en `/opt/trazo/current`, `/health/ready`, la presencia de las rutas nuevas (una ruta autenticada responde 401 sin sesión, no 404) y los campos nuevos de la API. Una ejecución verde prueba que el ayudante terminó y su humo pasó; no verifica funcionalmente cada característica.

### 13.5 Reversión

Código: el ayudante ya revierte automáticamente si falla; manualmente, `sudo ln -sfn /opt/trazo/releases/<sha-anterior> /opt/trazo/current && sudo systemctl restart trazo`, o *Deploy TRAZO* sobre el commit anterior validado. **Una reversión revierte el código, no el esquema**: por eso las migraciones deben ser compatibles hacia atrás. Copias de seguridad diarias cifradas hacia Drive, con ensayo de restauración.

### 13.6 Backend desplegado y Android publicado

Android se publica a la pista de prueba cerrada **al fusionar en `main`**, de forma automática. Por tanto, una versión de la app que depende de un cambio del servidor **sólo se fusiona después de que el backend esté desplegado y operativo**; la inversa (backend primero) es siempre segura porque los cambios del contrato son aditivos. Se publica siempre a prueba cerrada hasta el lanzamiento; no hay pista interna.

---

## 14. Decisiones arquitectónicas y técnicas

| Decisión | Por qué |
|---|---|
| **Backend y Android separados; el servidor decide** | La lógica del motor, sus tablas y parámetros viven sólo en el servidor (no se pueden copiar de la app), se corrige sin publicar una app nueva y una sola implementación evita reglas duplicadas |
| **Planes por bloques** | Permite que cada bloque parta de lo realmente levantado y que la adaptación sea real; el macrociclo completo nunca existe en la base de datos |
| **Motor puro y determinista** | Reproducibilidad, pruebas de propiedades y comparación entre versiones |
| **Modelo de contribuciones como convención declarada** | La evidencia no permite estimar un coeficiente por ejercicio y músculo; se prefiere una escala corta (0 / 0,5 / 1) y la admisión explícita de la incertidumbre antes que una falsa precisión |
| **Participación sin magnitud ≠ cero** | Evita convertir ignorancia en un dato; el estado se mantiene visible |
| **Separar lo registrado de lo estimado** | Un kilo levantado, una serie hecha y un coeficiente son magnitudes distintas; mezclarlas produciría cifras que parecen medidas y no lo son |
| **Convención unilateral con marcador explícito** | Los registros históricos son ambiguos; una fecha no distingue a quien usa una versión antigua; un marcador por registro es la solución más simple y segura |
| **Histórico sin reinterpretar** | Cualquier reescritura de datos pasados es irreversible y puede alterar el sentido de lo que la persona hizo |
| **Configuración inmutable, versionada y hasheada** | Se puede demostrar qué se ejecutó y revertir sin reescribir; separa publicar de activar |
| **Un cambio por manifiesto** | Atribuir un efecto a una causa |
| **Cambios de API sólo aditivos** | Coexistencia de versiones de la app y reversión sin migración inversa |
| **Despliegue manual** | Un incidente (INC-128) mostró que desplegar al fusionar convertía cada fusión en un despliegue |
| **Las explicaciones no inventan** | Sólo se explica lo registrado al decidir; lo demás se declara *no registrado* |

---

## 15. Cómo evolucionar TRAZO

**Regla esencial: cualquier modificación científica debe justificarse por evidencia, necesidad de entrenamiento y consecuencias conocidas. No se introduce complejidad por sí misma.** Si falta alguno de los tres, no se hace; si dos soluciones cumplen, se elige la más simple.

| Cambio | Criterio |
|---|---|
| **Añadir un ejercicio** | Ficha completa y revisada en la semilla; cubrirlo con `catalog_addition` (sección 10.4); pruebas de semilla y de metadatos; no activarlo sin la decisión del propietario; cuidar `isUnilateral`, `loadMode` y `dumbbellCount` porque afectan al registro y al tonelaje |
| **Cambiar contribuciones musculares** | Sección 5.7: evidencia y clase D/I/B/X, un conjunto nuevo y versionado, comparación en sombra, un manifiesto con un único tipo de cambio, publicar y activar por separado. No cambiar un valor «por criterio» |
| **Modificar el motor** | Actualizar `EngineVersion`; mantener el determinismo; los *golden tests* clásicos no cambian sin decisión documentada; cada constante nueva se declara como regla de producto o científica; añadir la prueba que fija el comportamiento y, si es una regla de ajuste, el escenario de la rúbrica |
| **Añadir una funcionalidad** | Primero si el servidor ya tiene los datos; después contrato aditivo con prueba de forma; la app lee con valores por defecto; no fusionar la app antes de desplegar el servidor |
| **Cambiar un contrato** | Sólo añadir; nunca renombrar ni quitar; documentar el campo; capacidad en `X-Client-Capabilities` si la app antigua debe comportarse distinto |
| **Migrar datos** | Aditiva y con valor por defecto; sin reescribir filas históricas; compatible con la versión anterior del código; marcador explícito si cambia un significado |
| **Introducir un cambio científico** | Registro de evidencia → propuesta versionada → sombra → revisión → publicar → decisión de activar → medir. Quien lo apruebe conoce las consecuencias sobre los planes ya generados y sobre las estadísticas |

---

## 16. Estado de lo no implementado

Para que nadie lo dé por existente. **No existe** (aunque haya diseño, servicio sin conexión a ruta o propuesta):

- Volumen realizado **por músculo** expuesto en API o pantalla; pantalla Android del volumen realizado (sólo existe la comparación de series por ejercicio, en API).
- Pantalla Android de `GET /current/volume-decisions`.
- Explicaciones estructuradas por código de los ajustes de volumen del motor, y su traducción a los 29 idiomas. Las explicaciones de ajuste existen como texto (español e inglés).
- Etiquetas de confianza por relación de contribución (propuesta del expediente, pendiente de decisión).
- Activación de D-35 o de cualquier configuración distinta de `configId 1`; cambios de coeficientes; escalas graduadas de 0,25.
- Aviso a no Premium del tipo «con Premium habríamos ajustado esto»; superseries generadas por el motor; filtro de material por ejercicio como función del usuario; pago de afiliación; dominio propio.
- Validación en dispositivo físico de las funciones posteriores al 29-11-2026 (incluidos Progreso y Comunidad); revisión por nativos de los idiomas; revisión del texto legal (las páginas de privacidad y condiciones ya cubren Comunidad); revisión de seguridad del cierre de la prueba cerrada.
- Fuera de Comunidad v1: perfiles públicos, búsqueda, seguidores, comentarios, chat y clasificaciones.
- Caché sin conexión de diario, estadísticas y Comunidad.
- Paquete de motor compartido con DietoExpress (ver `docs/shared-engine-package.md`).

---

## 17. Documentación complementaria y bibliografía

### 17.1 Documentos del repositorio

| Documento | Para qué |
|---|---|
| `docs/planning-engine.md` | Registro histórico y detallado del motor, versión a versión |
| `docs/documentacion-final/04-engine-code-map.md` | Mapa de componentes del motor y qué no tocar por accidente |
| `docs/muscle-contribution-evidence-dossier-2026-12.md` | Expediente científico (referencias verificadas, matriz de confianza) |
| `docs/muscle-contribution-scale.md`, `docs/exercise-muscle-contributions.md` | Escala de contribuciones y tabla de coeficientes del catálogo |
| `docs/engine-configuration.md`, `docs/catalog-addition.md`, `docs/engine-governance.md` | Configuración científica, hashes, incorporación de ejercicios y gobernanza |
| `docs/dumbbell-load-convention.md` | Convención de mancuernas y unilateral |
| `docs/training-journal.md` | Diario, estadísticas e hitos |
| `docs/community.md` | Comunidad: modelo, API, privacidad y moderación |
| `docs/documentacion-final/auditoria-ux-2026-12-29.md` | Auditoría de interfaz y experiencia de la app |
| `docs/f13-explainability-contract.md`, `docs/premium-decision-explanations.md` | Contrato de explicaciones |
| `docs/engine-scorecard.md`, `docs/engine-validation-2026-12-29.md` | Rúbrica y validación |
| `docs/ci-and-deployment.md`, `docs/deployment-runbook.md`, `docs/backups.md` | CI, despliegue, copias |
| `docs/subscriptions.md`, `docs/account-deletion.md`, `docs/authentication.md` | Suscripciones, privacidad y autenticación |
| `docs/roadmap-2026-12-29.md` | Hoja de ruta vigente |
| Repositorio `jl-hita/Trazo.Android`: `README.md`, `docs/` | Aplicación Android, configuración y publicación |

### 17.2 Referencias científicas citadas

Las del expediente muscular (28) se verificaron contra Crossref y se leyeron sus resúmenes en Europe PMC; el expediente las enumera con su tipo de estudio y limitaciones. Las añadidas con el motor 0.43.0 (orden, frecuencia, cargas, estimación del fallo, ACSM) se comprobaron el 30-12-2026 mediante búsqueda de sus registros y resúmenes, sin leer los textos completos.

- Schoenfeld BJ, Ogborn D, Krieger JW. *J Sports Sci* 2017. DOI 10.1080/02640414.2016.1210197.
- Pelland JC, Remmert JF, Robinson ZP, Hinson SR, Zourdos MC. *Sports Med* 2026 (en línea 2025). DOI 10.1007/s40279-025-02344-w.
- Baz-Valle E, Balsalobre-Fernández C, Alix-Fages C, Santos-Concejero J. *J Hum Kinet* 2022. DOI 10.2478/hukin-2022-0017.
- Schoenfeld BJ, Contreras B, Krieger J, Grgic J, et al. *Med Sci Sports Exerc* 2019. DOI 10.1249/MSS.0000000000001764.
- Heaselgrave SR, Blacker J, Smeuninx B, McKendry J, Breen L. *Int J Sports Physiol Perform* 2019. DOI 10.1123/ijspp.2018-0427.
- Currier BS, et al. *Br J Sports Med* 2023. DOI 10.1136/bjsports-2023-106807.
- Refalo MC, Helms ER, Trexler ET, Hamilton DL, Fyfe JJ. *Sports Med* 2023. DOI 10.1007/s40279-022-01784-y.
- Grgic J, Schoenfeld BJ, Orazem J, Sabol F. *J Sport Health Sci* 2022. DOI 10.1016/j.jshs.2021.01.007.
- Ramos-Campo DJ, et al. *J Strength Cond Res* 2024 (rutina dividida frente a cuerpo completo). DOI 10.1519/jsc.0000000000004774.
- Yang Y, Bay PB, Wang YR, et al. *Front Physiol* 2018 (días seguidos o alternos). DOI 10.3389/fphys.2018.00725.
- Nunes JP, Grgic J, Cunha PM, et al. *Eur J Sport Sci* 2021 (orden de ejercicios). DOI 10.1080/17461391.2020.1733672.
- Grgic J, Schoenfeld BJ, Davies TB, Lazinica B, Krieger JW, Pedisic Z. *Sports Med* 2018 (frecuencia y fuerza). DOI 10.1007/s40279-018-0872-x.
- Schoenfeld BJ, Grgic J, Ogborn D, Krieger JW. *J Strength Cond Res* 2017 (cargas altas y bajas). DOI 10.1519/JSC.0000000000002200.
- Steele J, Endres A, Fisher J, Gentil P, Giessing J. *PeerJ* 2017 (estimación de repeticiones hasta el fallo). DOI 10.7717/peerj.4105.
- American College of Sports Medicine (Ratamess NA y cols.). *Med Sci Sports Exerc* 2009. DOI 10.1249/MSS.0b013e3181915670. ACSM publicó una actualización en 2026, **no revisada para este documento**.
- Robinson ZP, Pelland JC, Remmert JF, Refalo MC, Jukic I, Steele J, Zourdos MC. *Sports Med* 2024. DOI 10.1007/s40279-024-02069-2.
- Vigotsky AD, Halperin I, Lehman GJ, Trajano GS, Vieira TM. *Front Physiol* 2018. DOI 10.3389/fphys.2017.00985.
- Kubo K, Ikebukuro T, Yata H. *Eur J Appl Physiol* 2019. DOI 10.1007/s00421-019-04181-y.
- Plotkin DL, Rodas MA, Vigotsky AD, et al. *Front Physiol* 2023. DOI 10.3389/fphys.2023.1279170.
- Contreras B, Vigotsky AD, Schoenfeld BJ, Beardsley C, Cronin J. *J Appl Biomech* 2015. DOI 10.1123/jab.2014-0301.
- Mannarino P, Matta T, Lima J, Simão R, Freitas de Salles B. *J Strength Cond Res* 2021. DOI 10.1519/jsc.0000000000003234.
- Maeo S, et al. *Med Sci Sports Exerc* 2021. DOI 10.1249/MSS.0000000000002523 (isquiotibiales); *Eur J Sport Sci* 2023. DOI 10.1080/17461391.2022.2100279 (tríceps).
- Kassiano W, et al. *J Strength Cond Res* 2023. DOI 10.1519/jsc.0000000000004460.
- Pedrosa GF, et al. *Eur J Sport Sci* 2022. DOI 10.1080/17461391.2021.1927199.
- Bloomquist K, et al. *Eur J Appl Physiol* 2013. DOI 10.1007/s00421-013-2642-7.
- Gentil P, et al. *Appl Physiol Nutr Metab* 2013. DOI 10.1139/apnm-2012-0176; Barbalho M, et al. *Eur J Transl Myol* 2018. DOI 10.4081/ejtm.2018.7827.

Las constantes del motor (objetivos de series, techos, umbrales de adaptación) **no** proceden de estas referencias: son criterios de producto que siguen los rangos de planificación acordados y la orientación pública de Renaissance Periodization (2017–2018) y se declaran así en la rúbrica.
