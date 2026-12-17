# Ficha científica: relación ejercicio–músculo

Plantilla v0.1 (16-12-2026). Una ficha por relación `FX-<idEjercicio>-<músculo o taxId>`. Se copia y se rellena; no se editan los campos de definición. **No contiene ni admite un coeficiente de TRAZO.** Los campos no aplicables se rellenan con «No aplica» y el motivo; no se dejan vacíos.

Estados de cada conclusión admitidos: **Evidencia insuficiente · Resultado contradictorio · No evaluable · Inferencia biomecánica sin evidencia longitudinal · Evidencia indirecta que no permite extrapolar con seguridad · Conclusión provisional con evidencia**. Ninguno es obligatorio de evitar.

---

## 0. Control
| Campo | Valor |
|---|---|
| Ficha (id) | `FX-…` |
| Versión de la ficha / fecha de apertura | |
| Estado | Sin iniciar / En búsqueda / En revisión / Provisional / Con evidencia insuficiente / Con evidencia contradictoria / No evaluable / Revisada |
| Revisor 1 / fecha de revisión | |
| Revisor 2 (P1) / fecha | |
| Siguiente revisión prevista | |

## 1. Ejercicio
| Campo | Valor |
|---|---|
| ID en TRAZO | |
| Nombre (es) / variante | |
| Familia de investigación, nivel (Referencia / Variante / Independiente) | |
| Ejercicio de referencia de la familia | |
| Condiciones técnicas **relevantes** (marcar «no especificado» si el catálogo no lo guarda): profundidad/recorrido · inclinación de banco/torso · posición de cadera y rodilla · agarre y anchura · trayectoria (libre o guiada) · apoyo y estabilidad · implemento y perfil de resistencia · unilateral/bilateral · longitud muscular bajo carga · tempo/pausa | |
| Referencia del catálogo actual (solo informativo, **sin valor probatorio**): músculo listado como primario/secundario y contribución actual | |

## 2. Músculo
| Campo | Valor |
|---|---|
| Grupo actual de TRAZO | |
| Músculo o subdivisión (taxId de `TAXONOMIA-MUSCULAR-PROPUESTA.csv`) | |
| Nivel (músculo / región / grupo funcional) | |
| Motivo para evaluar esta subdivisión (o motivo para no separarla) | |

## 3. Dimensión A · Participación biomecánica
| Campo | Valor |
|---|---|
| Función en el ejercicio (acción articular) | |
| Papel: agonista / sinergista / estabilizador / antagonista / incidental / no relevante / no evaluable | |
| Análisis: momentos articulares, palancas, posición, longitud muscular, distribución de demandas | |
| Fuentes (refId) y método (modelo, cinemática, otro) | |
| Tipo de evidencia (DS / DL / IR / IB / CI / NE) | |
| Confianza (Alta / Media / Baja / Muy baja) y motivo de rebaja | |
| Conclusión de la dimensión (con límites) | |

## 4. Dimensión B · Activación electromiográfica
**Solo describe activación en las condiciones del estudio. No se interpreta como hipertrofia.**
| Campo | Valor |
|---|---|
| Estudios (refId) | |
| Músculo y región medidos | |
| Normalización (MVIC, pico dinámico, otra) | |
| Ejercicio y variante estudiados | |
| Carga, repeticiones, tempo, tipo de contracción | |
| Población | |
| Resultados relevantes (con unidades) | |
| Limitaciones metodológicas (electrodos, diafonía, profundidad del músculo…) | |
| Tipo de evidencia / Confianza | |
| Conclusión de la dimensión | |

## 5. Dimensión C · Hipertrofia
| Campo | Valor |
|---|---|
| Estudios (refId), directos o indirectos | |
| Músculo o región medidos y método (ecografía, resonancia, otro) | |
| Ejercicio y variante estudiados | |
| Duración, volumen, frecuencia | |
| Población (nivel de entrenamiento, sexo, edad) | |
| Comparador | |
| Resultado, magnitud del efecto e incertidumbre (IC) | |
| ¿Medida directa del ejercicio o extrapolación? Qué regla E1–E8 se aplicó | |
| Limitaciones | |
| Tipo de evidencia / Confianza | |
| Conclusión de la dimensión | |

## 6. Referencias
Una fila por referencia, que debe existir en `REGISTRO-FUENTES-CIENTIFICAS.csv`.

| refId | Autores, año, título, revista | DOI | PMID | Estado de publicación (corrección / retractación / expresión de preocupación) | Texto leído (completo / resumen / metadatos) | Nivel de verificación (V1–V3) | Calidad metodológica | Directa / Indirecta |
|---|---|---|---|---|---|---|---|---|
| | | | | | | | | |

## 7. Inferencias realizadas
Cada inferencia en una línea: de qué ejercicio o músculo se parte, a cuál se aplica, qué regla (E1–E8) la permite, qué diferencias técnicas quedan sin resolver y por qué no se considera segura o sí.

## 8. Conclusión provisional
- **Estado de la conclusión** (uno de los admitidos arriba):
- **Qué se puede afirmar** (por dimensión, con confianza):
- **Qué no se puede afirmar:**
- **Incertidumbres y contradicciones:**
- **Información que haría cambiar la conclusión:**
- **Observaciones para una decisión posterior** (no es un coeficiente; se redacta como información, p. ej. «participación biomecánica clara, sin evidencia longitudinal»):

## 9. Historial de la ficha
| Fecha | Versión | Cambio | Revisor | Motivo (nueva evidencia, corrección, retractación…) |
|---|---|---|---|---|
| | | | | |

---

### Instrucciones de uso
1. Empezar **sin mirar** el valor actual del catálogo; compararlo al final solo para registrar discrepancias.
2. Rellenar cada dimensión de forma independiente. Una dimensión puede quedar «No evaluable» sin que la ficha esté incompleta.
3. Registrar solo conclusiones que la fuente leída demuestra. Si solo se leyó el resumen, indicarlo y bajar la confianza.
4. No añadir ningún número que sea una propuesta de coeficiente.
5. Al cerrar, actualizar la fila correspondiente de `MATRIZ-COBERTURA-INVESTIGACION.csv`.

---

## Adenda v0.2 (16-12-2026) · cambios de la ficha tras el piloto
Estos cambios **sustituyen** a los campos de evidencia y confianza anteriores cuando haya conflicto; el resto de la ficha sigue vigente.
1. **Evidencia y confianza son campos independientes.** Tipo de evidencia: DS · DL · IR · IB · EC · INS · NE. Confianza: Alta · Media · Baja · Muy baja. Se asignan por **conclusión**, no por músculo en general (protocolo §5).
2. **Separar siempre** para cada relación ejercicio–músculo: participación anatómica y funcional · papel biomecánico · EMG · hipertrofia longitudinal · región evaluada · condiciones de ejecución · inferencias · incertidumbres · conclusión respaldada.
3. **Campos nuevos:** población del estudio (entrenados o no, sexo, edad); identidad del ejercicio en el estudio frente al del catálogo; profundidad, rango y perfil de resistencia; nivel de lectura de la fuente (texto completo / resumen / metadatos); estado de doble revisión («realizada» con revisor y fecha, «pendiente» o «no realizada: no hay revisor independiente»).
4. **Extrapolación:** anotar qué condiciones críticas coinciden y cuáles no, y las excepciones por ejercicio.
5. **No se rellena** ningún campo con el valor actual del catálogo como si fuera evidencia, ni se propone coeficiente.

---

## Adenda v0.3 (17-12-2026)
Cada fuente citada en una ficha lleva sus **cuatro estados separados**: verificación bibliográfica (V1–V3), acceso al contenido (1–4), evaluación metodológica (resultado de `LISTA-COTEJO-CALIDAD-ESTUDIOS.md`) y revisión independiente (`PROCEDIMIENTO-DOBLE-REVISION.md`). V1 no significa que la conclusión esté validada. Las conclusiones de impacto elevado se marcan `impactoElevado = Sí` y permanecen **provisionales** hasta completar la segunda revisión. Si una conclusión se corrige, la ficha conserva la anterior, la evidencia nueva y el estado actual.
