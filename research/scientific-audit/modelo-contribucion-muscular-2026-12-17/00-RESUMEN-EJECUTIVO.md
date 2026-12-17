# 00 · Resumen ejecutivo

Fecha: 2026-12-17. Informes: [01 revisión metodológica](01-REVISION-METODOLOGICA.md) · [02 modelo propuesto](02-MODELO-PROPUESTO.md) · [03 auditoría del motor](03-AUDITORIA-MOTOR.md) · [04 muestra para segundo revisor](04-MUESTRA-PARA-SEGUNDO-REVISOR.csv).
No se ha modificado código, seed, catálogo, documentación oficial ni las PR #377, #378 y #379; no hay commits ni ramas. La revisión **no es independiente** (la hizo quien participó en la investigación).

## Las seis preguntas

**1. ¿Es lo bastante fiable la investigación para diseñar el modelo?** Sí, con reservas (veredicto **APTO CON RESERVAS**). Para decidir *qué se sabe y qué es laguna* es fiable: cifras recalculadas (909 relaciones; A=19, B=145, C=745), 197 cifras del registro comprobadas contra los resúmenes sin discrepancias reales, validadores en verde. Reservas: el criterio A no es igual en tren inferior y superior (6 de 14 A inferiores sin evidencia de tamaño); hay posibles cohortes solapadas sin declarar; casi todo se leyó en resumen; cubre el 41 % del catálogo y el 76 % de las relaciones están «sin estudios».

**2. ¿Qué modelo recomendamos?** Mantener el coeficiente como **convención de recuento de series efectivas** (0 / 0,5 / 1), tal como ya lo define `docs/exercise-muscle-contributions.md`, y añadir **un registro de evidencia separado** (participación, tamaño, procedencia) que el motor no lee. No ampliar a 0,25/0,75, no convertir A/B/C en números, no añadir confianza numérica ni modificadores técnicos, no subdividir los 20 grupos.

**3. ¿Cómo funciona el motor y qué cambiaría?** El recuento por grupo se resuelve en `TrainingStimulus.Of` y se usa en reparto de series, techos (12 por sesión, 20 por semana), selección (umbrales ≥ 0,5 y ≥ 1 en bisagra e isquios) y sustituciones; una segunda capa (funciones `Direct`/`Partial`) cubre partes del grupo sin sumar series. Con el modelo recomendado **no cambia nada de lo que se genera**: se añade un almacén de evidencia sin consumidores. Cambiar un coeficiente sí exige versión minor, golden nuevo y actualizar seed y documento; y las estadísticas realizadas leen el catálogo actual, lo que alteraría el histórico.

**4. ¿Qué decisiones necesitan al responsable?** Ver la tabla final.

**5. ¿Qué trabajo puede darse por cerrado?** La investigación documental de las 10 familias de #379 y F23 como *inventario de evidencia* (no como validación científica); la revisión metodológica interna; el diseño del modelo; la auditoría de lectura del motor.

**6. ¿Qué incertidumbres aceptamos sin investigar más?** Las 693 relaciones sin estudios directos (se registran como laguna y el valor sigue siendo una convención declarada); la ausencia de revisión independiente hasta que se haga; el acceso solo a resúmenes; las familias no investigadas (59 % del catálogo), cuyos valores siguen como convención.

## Clasificación de lo afirmado

| Categoría | Contenido |
|---|---|
| **Hechos verificados** | Cifras del expediente; coeficientes del seed (0: 189, 0,5: 69, 1: 205; ningún 0,25 ni 0,75); lugares del código que leen coeficientes; `docs/exercise-muscle-contributions.md` define coeficiente = convención de recuento, no activación; 6 A de tren inferior sin tamaño; Android y panel de administración no leen coeficientes |
| **Evidencia científica** | Lo que dicen las referencias del expediente: casi todo EMG de superficie con n pequeño; solo un caso con tamaño y activación que contradice un valor actual (deltoides anterior en `bench-press`, aunque el grupo `Deltoids` lo compensa con una función `Partial`) |
| **Inferencias** | Que cambiar un coeficiente alteraría estadísticas históricas (lectura del código, no ejecutado); que las ~9 relaciones afectadas por D1 no cambian ninguna decisión |
| **Decisiones de diseño** | Coeficiente = convención; evidencia en registro separado; sin confianza numérica; sin escala ampliada; sin subdivisión de grupos |
| **Recomendaciones** | Tabla final |
| **Preguntas pendientes** | Quién será el segundo revisor; si se revisa el recto femoral; qué se muestra al usuario |

## Decisiones

| Decisión | Recomendación | Motivo | Requiere autorización |
|---|---|---|---|
| Qué significa un coeficiente | Convención de recuento de series efectivas; no activación ni crecimiento | Es lo que usa el motor y lo único que la evidencia no contradice | Sí (responsable) |
| Ampliar la escala a 0,25/0,75 | **No** | Ninguna evidencia distingue esos escalones; tocaría umbrales y golden | Sí |
| Usar A/B/C como número | **No** | Es un estado de cierre documental, no una medida | No (ya prohibido) |
| Registro de evidencia separado (participación, tamaño, procedencia) | Sí, fuera del seed del motor | Separa afirmaciones sin cambiar la generación | Sí (para implementar) |
| Regla del criterio A | Sustituir por las dos subetiquetas; no reclasificar los expedientes | Resuelve D1 sin reescribir la investigación | Sí |
| Corregir D1 y D2 en los documentos de investigación | Anotarlos; no cambiar clasificaciones | No cambian ninguna decisión | **Sí** (no se ha hecho) |
| Segundo revisor independiente | Sí, empezando por las 19 A y la muestra de 62 relaciones | La revisión actual no es independiente | Sí (quién) |
| Revisar coeficientes en conflicto (deltoides anterior en press de banca) | Decidir primero si basta la función `Partial`; no cambiar sin ello | Cambia salida: versión minor, golden, seed y documento | Sí |
| Función nueva para el recto femoral | Estudiar solo después de la revisión independiente | Único candidato con respaldo parcial; nivel B | Sí |
| Subdividir grupos del motor (pectoral, tríceps, deltoides) | **No** | Sin evidencia de tamaño por región; coste muy alto | Sí |
| Congelar coeficientes en estadísticas realizadas | Valorar antes de cualquier cambio de coeficiente | Evita alterar el histórico | Sí |
| Mostrar evidencia al usuario | Posponer | Riesgo de parecer precisión que no existe | Sí |
| Iniciar la Fase 8 | No hay base para decirlo aquí; sigue «No iniciada técnicamente» | Fuera de alcance | Sí |

Nada de esto está ejecutado: todas las filas son propuestas pendientes de su aprobación.
