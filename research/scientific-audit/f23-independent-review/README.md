# Expediente científico F23 para revisión independiente

> **Material de investigación científica provisional.** No contiene cambios funcionales ni decisiones aprobadas para TRAZO. Todas las conclusiones son provisionales y **no cuentan con revisión independiente**. **No se ha asignado ningún coeficiente definitivo** ni se propone ninguno. Esta carpeta no forma parte de la documentación oficial del producto.

## Propósito
Permitir que un revisor externo reconstruya y evalúe críticamente la investigación sobre las contribuciones musculares de la familia F23 (bisagras de cadera con rodilla casi extendida), sin depender de la carpeta de trabajo original.

## Alcance de F23
Tres ejercicios del catálogo: `romanian-deadlift` (peso muerto rumano con barra, referencia), `dumbbell-romanian-deadlift` (peso muerto rumano con mancuernas, variante) y `good-morning` (buenos días con barra, independiente). Se estudian 23 músculos o agrupaciones por ejercicio: **69 relaciones**. Los demás ejercicios y familias (peso muerto convencional, sumo, puentes, extensiones lumbares, curl femoral) quedan fuera.

## Por dónde empezar
1. `f23/P1-F23-RESUMEN-EJECUTIVO.md` y `f23/P1-F23-INFORME-GENERAL.md` (conclusiones y justificación).
2. `f23/P1-F23-MATRIZ-COBERTURA.csv` (**matriz de las 69 relaciones**) y `f23/P1-F23-FICHAS-EJERCICIO-MUSCULO.md`.
3. `sources/REGISTRO-FUENTES-CIENTIFICAS.csv` (fuentes) y `f23/P1-F23-REGISTRO-BUSQUEDAS.md` (búsquedas).
4. `f23/P1-F23-HISTORIAL-DE-CAMBIOS.md` (correcciones respecto a la primera entrega).

## Estructura
- `f23/`: documentos de la investigación de F23.
- `sources/`: registro bibliográfico.
- `methodology/`: protocolo, lista de cotejo, plantillas, taxonomía muscular, mapa de familias y matriz general.
- `pilots-and-verification/`: pilotos metodológicos previos y verificaciones estadísticas (incluye la comprobación de Kinoshita 2026).
- `MANIFEST.md`: lista de archivos con ruta original, ruta de destino, tamaño y huellas SHA-256 abreviadas.

Los documentos conservan sus nombres originales y se citan entre sí por nombre de archivo, sin ruta; localícelos con la tabla siguiente.

## Archivos
| Carpeta | Archivo | Contenido | Utilidad para el revisor |
|---|---|---|---|
| `f23/` | `P1-F23-RESUMEN-EJECUTIVO.md` | Resumen de una página de lo investigado, cambios, calidad por ejercicio, límites y decisiones posibles | Punto de entrada rápido |
| `f23/` | `P1-F23-INFORME-GENERAL.md` | Informe completo: alcance, auditoría del trabajo previo, resultados de las 69 relaciones, suficiencia, control de calidad | Documento principal con conclusiones y justificación |
| `f23/` | `P1-F23-HISTORIAL-DE-CAMBIOS.md` | Correcciones (C-01 a C-31) y confirmaciones (K-01 a K-10) frente a la primera entrega y en la ronda de cierre | Ver qué se corrigió y por qué |
| `f23/` | `P1-F23-COMPARACION-VARIANTES.md` | Comparación entre rumano con barra, rumano con mancuernas y buenos días, con etiqueta de certeza | Evaluar las extrapolaciones entre variantes |
| `f23/` | `P1-F23-MATRIZ-COBERTURA.csv` | Matriz de 69 relaciones ejercicio-músculo: estados, escenario, confianza, referencias, extrapolación | Datos estructurados para comprobar cada conclusión |
| `f23/` | `P1-F23-FICHAS-EJERCICIO-MUSCULO.md` | Fichas científicas por ejercicio y músculo con evidencia, limitaciones y referencias completas | Detalle y trazabilidad de cada relación |
| `f23/` | `P1-F23-REGISTRO-BUSQUEDAS.md` | Cadenas de búsqueda exactas, bases, fechas, resultados, criterios de selección y apéndice de cierre | Reproducir y juzgar la cobertura de la búsqueda |
| `f23/` | `P1-F23-COTEJOS-ESTUDIOS-PRIORITARIOS.md` | Cotejo metodológico de 11 estudios prioritarios (fortalezas, debilidades, aplicabilidad) | Evaluar la calidad de los estudios clave |
| `f23/` | `P1-F23-COTEJOS-PLANTILLA.csv` | Cotejo ítem por ítem de esos estudios en formato de plantilla | Comprobar cada ítem de calidad |
| `f23/` | `P1-F23-DECISIONES-Y-EXCLUSIONES.md` | Decisiones metodológicas, exclusiones de frontera de familia y estudios excluidos | Valorar los criterios aplicados |
| `f23/` | `P1-F23-LIMITACIONES-Y-PENDIENTES.md` | Limitaciones de búsqueda, acceso y evidencia; contradicciones; pendientes | Conocer lo que no se pudo comprobar |
| `f23/` | `P1-F23-CIERRE-FINAL.md` | Cierre de F23: estado A/B/C de las 69 relaciones, tratamiento de R-IND-01 a R-IND-04, limitaciones y declaraciones | Documento de cierre de la familia |
| `f23/` | `P1-F23-REVISION-CRITICA-FINAL.md` | Revisión crítica final de la ronda de cierre: categorías de evidencia, ANT, cohortes, acceso, búsquedas y control cruzado | Entender qué cambió en la ronda de cierre y qué sigue abierto |
| `f23/` | `P1-F23-REVISION-69-RELACIONES.csv` | Revisión individual de las 69 relaciones: estado anterior y final, cinco categorías de evidencia separadas, directividad, consistencia, cohortes y conclusión respaldada | Comprobar cada relación sin leer toda la ficha |
| `f23/` | `P1-F23-CORRESPONDENCIAS-ANATOMICAS.csv` | Correspondencia de las estructuras de F23 con los 20 grupos del motor (exacta, agregada, pendiente o ninguna), con justificación y consecuencia | Revisar las decisiones anatómicas y de producto pendientes |
| `/` (raíz) | `validate_f23.py` y `test_validate_f23.py` | Validador de coherencia del expediente y pruebas negativas sobre copias temporales (solo biblioteca estándar) | Reejecutar las comprobaciones |
| `sources/` | `REGISTRO-FUENTES-CIENTIFICAS.csv` | Registro de 92 referencias: DOI, PMID, nivel de acceso, estado de verificación, resultados extraídos, limitaciones | Verificar cada fuente citada y su nivel de lectura |
| `methodology/` | `PROTOCOLO-INVESTIGACION-CONTRIBUCIONES-MUSCULARES.md` | Protocolo científico (v0.5; §17: criterio de finalización A/B/C): reglas estadísticas, niveles de evidencia, extrapolación E1–E8 | Marco metodológico aplicado |
| `methodology/` | `LISTA-COTEJO-CALIDAD-ESTUDIOS.md` | Lista de cotejo de calidad de estudios (38 ítems) | Criterios de evaluación |
| `methodology/` | `PLANTILLA-COTEJO-ESTUDIO.csv` | Plantilla del cotejo | Estructura de los cotejos |
| `methodology/` | `ESTRATEGIA-BUSQUEDA-BIBLIOGRAFICA.md` | Estrategia de búsqueda definida en el protocolo | Contraste con la búsqueda real |
| `methodology/` | `FICHA-CIENTIFICA-EJERCICIO-MUSCULO.md` | Plantilla de ficha ejercicio-músculo | Estructura de las fichas |
| `methodology/` | `PROCEDIMIENTO-DOBLE-REVISION.md` | Procedimiento de revisión independiente | Guía para el segundo revisor |
| `methodology/` | `PRIORIZACION-INVESTIGACION.md` | Priorización de familias de ejercicios | Contexto del alcance de F23 |
| `methodology/` | `DECISIONES-PENDIENTES-INVESTIGACION.md` | Decisiones metodológicas pendientes de fases previas | Contexto |
| `methodology/` | `TAXONOMIA-MUSCULAR-PROPUESTA.csv` | Taxonomía muscular de referencia (taxId) | Significado de los identificadores de músculo |
| `methodology/` | `MAPA-FAMILIAS-EJERCICIOS-INVESTIGACION.csv` | Mapa de 153 ejercicios en familias; F23 con estado actual | Verificar la pertenencia a F23 y las exclusiones de frontera |
| `methodology/` | `MATRIZ-COBERTURA-INVESTIGACION.csv` | Matriz general de cobertura por familia (F23 actualizada) | Contexto y valores actuales del catálogo como referencia, no evidencia |
| `methodology/` | `F01-PREPARACION.md` | Alcance, ejercicios y planificación de F01; investigación no iniciada | Preparar la autorización de la siguiente familia |
| `pilots-and-verification/` | `PILOTO-ELEVACIONES-LATERALES.md` | Piloto metodológico previo (elevaciones laterales) | Ejemplo de aplicación del protocolo |
| `pilots-and-verification/` | `PILOTO-ADUCCION.md` | Piloto metodológico previo (aducción) | Antecedente del aductor mayor |
| `pilots-and-verification/` | `PILOTO-SENTADILLA-PRENSA.md` | Piloto metodológico previo (sentadilla y prensa) | Antecedente de Kinoshita 2026 |
| `pilots-and-verification/` | `RESULTADO-PILOTO-Y-VALIDACION-METODOLOGIA.md` | Resultado de los pilotos y validación de la metodología | Antecedentes metodológicos |
| `pilots-and-verification/` | `COTEJOS-ESTUDIOS-PRIORITARIOS.md` | Cotejos de los estudios de los pilotos | Antecedentes |
| `pilots-and-verification/` | `VERIFICACION-ESTADISTICA-PILOTOS.md` | Verificación estadística de los pilotos; Anexo A: comparaciones múltiples en Kinoshita 2026 | Comprobar la cuestión de Kinoshita |
| `pilots-and-verification/` | `VERIFICACION-AUDITORIA-CATALOGO-2026-12-16.md` | Verificación de la auditoría del catálogo | Contexto |

## Leyendas de estados
Estados de evidencia: Evidencia directa consistente / limitada, indirecta razonable, contradictoria, insuficiente, No investigado. «Escenario de cierre» 1 a 5 (ver el informe general). «Evidencia insuficiente» significa que se buscó y no hay estudios que permitan concluir; **no significa ausencia de contribución**. Los estados no son coeficientes.

## Limitaciones de acceso
- **Esta carpeta no contiene artículos científicos, PDF ni suplementos de terceros.** No se ha redistribuido ningún texto completo: de cada fuente solo figuran referencia, DOI, PMID o enlace y estado de acceso, además de resultados resumidos con palabras propias.
- En `sources/REGISTRO-FUENTES-CIENTIFICAS.csv`, la columna `accesoContenido` indica si la fuente se leyó a texto completo (6 registros), parcial (5) o solo en resumen o metadatos (80), y `fuenteAccesoLegal` indica de dónde se leyó. Varios textos están disponibles en acceso abierto y no se han leído; otros están tras restricciones de pago y no se han podido consultar (por ejemplo Marchiori 2021, REF-0085, solo metadatos).
- La búsqueda no es exhaustiva ni una revisión sistemática; las limitaciones concretas están en `f23/P1-F23-LIMITACIONES-Y-PENDIENTES.md` y en `f23/P1-F23-REGISTRO-BUSQUEDAS.md`.

## Nota sobre las copias
Los archivos son copias fieles de los originales. Única modificación: en las columnas de revisor de `REGISTRO-FUENTES-CIENTIFICAS.csv` y `MATRIZ-COBERTURA-INVESTIGACION.csv` se ha normalizado la denominación del autor de la primera revisión a «Revisor 1»; el recuento de sustituciones consta en `MANIFEST.md`. Las huellas SHA-256 abreviadas del original y de la copia permiten comprobarlo. Los valores del catálogo actual que aparecen en las matrices son referencia informativa, no evidencia.

## Estado tras la ronda de cierre (17-12-2026)
Todas las conclusiones siguen siendo **provisionales** y **ninguna cuenta con revisión independiente humana**. No se han modificado catálogo, motor, seed, base de datos, Android ni documentación oficial, y no se propone ningún coeficiente. Para reejecutar las comprobaciones: `python validate_f23.py` y `python test_validate_f23.py` desde esta carpeta.

Cierre definitivo de F23 (17-12-2026): ver `f23/P1-F23-CIERRE-FINAL.md`. Sigue sin haber revisión independiente humana ni coeficientes; F01 está preparada (`methodology/F01-PREPARACION.md`) y no iniciada.
