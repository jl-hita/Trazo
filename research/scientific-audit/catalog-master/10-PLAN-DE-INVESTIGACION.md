# 10 · Plan de investigación

> Secuencia propuesta, **sin fechas ni estimaciones de duración**. Ninguna familia se declara iniciada por figurar aquí. El orden dentro de cada bloque es una propuesta revisable, no una medida de importancia científica.

## Estado de partida

**Estado de F23:** investigación provisional existente, pendiente de correcciones documentales y revisión crítica. **No es una familia nueva pendiente de investigar** y queda fuera del recuento y del orden propuesto más abajo.

- **F23** (`romanian-deadlift`, `dumbbell-romanian-deadlift`, `good-morning`) es la **primera familia investigada**, con expediente **provisional** y **revisión crítica abierta** (PR #377, no fusionada). Tiene correcciones pendientes en DOI, clasificación de evidencia, interpretación de algunos resultados, identificación de cohortes compartidas y disponibilidad de textos completos. No está cerrada ni validada.
- Las otras 38 familias nuevas están `not_started`. No se ha investigado científicamente ninguna.

## Secuencia

### Fase 0 · Consolidar el protocolo
Revisar [00](00-ALCANCE-Y-METODOLOGIA.md), el diccionario de datos y las plantillas con el equipo; someter a revisión independiente la taxonomía anatómica ([15](15-TAXONOMIA-ANATOMICA.md)) y su correspondencia con el motor; verificar las referencias de las subdivisiones; resolver las dudas metodológicas y registrar las decisiones en [08](08-REGISTRO-DECISIONES-Y-CAMBIOS.md). Criterio de salida: protocolo revisado y aceptado por la persona responsable.

### Fase 1 · Cerrar documentalmente F23
Aplicar las correcciones pendientes (DOI, clasificación de evidencia, interpretaciones, cohortes, textos completos), incorporar sus fuentes al registro [05](05-REGISTRO-FUENTES.csv) y sus conclusiones a la matriz [03](03-MATRIZ-RELACIONES-MUSCULARES.csv) y completar el cribado anatómico de sus 3 ejercicios usando la correspondencia explícita ya registrada en [16](16-CORRESPONDENCIA-F23.csv) (sin importar automáticamente conclusiones). Revisión crítica independiente. Criterio de salida: registro de la revisión crítica y decisión expresa de cierre. **Hasta entonces F23 sigue provisional.**

### Fase 2 · Investigar una familia completa
Una familia piloto distinta de F23, elegida entre las prioritarias (ver bloque siguiente), con búsqueda, cotejo, fichas, informe y matrices.

### Fase 3 · Revisión crítica de esa familia
Revisión independiente de la familia piloto: fuentes, aplicabilidad, estados de evidencia y confianza.

### Fase 4 · Lecciones antes de avanzar
Registrar errores y ajustes de método en [08](08-REGISTRO-DECISIONES-Y-CAMBIOS.md) y actualizar el protocolo. No avanzar a la siguiente familia sin esta fase.

### Fase 5 · Repetir por familias
Repetir las fases 2 a 4 con el resto del catálogo, en el orden propuesto abajo y con ajustes justificados.

### Fase 6 · Revisión transversal final
Comprobar la coherencia entre familias (mismos estudios y cohortes, misma aplicabilidad, mismas decisiones) y entre ejercicios próximos de distintas familias.

## Orden propuesto de familias nuevas (Fase 5)

38 familias nuevas pendientes de investigar (F23 no se incluye). Basado en la prioridad inicial de la clasificación (P1 a P4) y en la proximidad entre familias. Es una propuesta, no un compromiso.

| Bloque | Familias |
|---|---|
| P1 | F01 Press de pecho en banco (barra, mancuernas, máquina) (9), F03 Fondos en paralelas (2), F05 Press vertical de hombro (8), F07 Elevaciones laterales (5), F09 Deltoides posterior y escápulas (6), F18 Sentadilla bilateral (8), F19 Prensa y hack (3), F20 Zancadas y trabajo unilateral de pierna (7), F22 Peso muerto (5), F26 Curl femoral y flexión de rodilla (7) |
| P2 | F02 Flexiones (peso corporal) (3), F11 Remo horizontal con el tronco libre (5), F12 Remo con apoyo del torso (4), F13 Remo en polea y unilateral (5), F15 Dominadas (5), F16 Jalón en polea (3), F21 Extensión de rodilla (2), F24 Puentes y empuje de cadera (5), F27 Gemelos con rodilla extendida (7), F28 Gemelos con rodilla flexionada (2), F29 Aducción de cadera (2), F30 Abducción de cadera (3), F32 Extensiones de tríceps (4) |
| P3 | F04 Aperturas de pecho (4), F06 Press vertical con peso corporal (3), F08 Elevaciones frontales (2), F10 Encogimientos (2), F14 Remo invertido (2), F17 Pullover de brazos rectos (2), F25 Extensión lumbar (1), F31 Curl de bíceps (7), F33 Core: flexión de tronco y anti-extensión (7), F34 Elevaciones de piernas (4), F35 Core: anti-rotación y lateral (2), F36 Manguito rotador (1) |
| P4 | F37 Tibial anterior (1), F38 Cardio (1), F39 Cargas de agarre (1) |

Nota: F22 (peso muerto) comparte frontera con F23 y conviene abordarla poco después de cerrar F23 (F23 no figura en las tablas anteriores porque ya tiene investigación provisional). Las familias de un solo ejercicio (F25, F36 a F39) se investigan al final o se agrupan con su familia adyacente si la revisión crítica lo aprueba.

## Fuera de este plan

La revisión del campo `selectionPriority` (incluida su posible diferenciación entre hipertrofia y fuerza) es una fase **posterior e independiente**. No se desarrolla ni modifica aquí.

## Condiciones para pasar a la siguiente fase

- Validador del expediente sin errores.
- Todas las fuentes usadas en el registro 05, con nivel de lectura y estado de verificación.
- Conclusiones etiquetadas como provisionales hasta que exista una revisión crítica completada y registrada.
