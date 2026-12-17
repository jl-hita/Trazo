# Piloto A · Elevaciones laterales (familia F07)

## CIERRE v0.4 · 17-12-2026 · Verificación estadística (detalle en `VERIFICACION-ESTADISTICA-PILOTOS.md`)
**Estado final del piloto A: cerrado documentalmente; conclusiones provisionales; sin doble revisión independiente.** Las revisiones v0.3 (debajo) y el texto de 16-12 se conservan.

| Id | Conclusión anterior | Problema | Nueva conclusión | Evidencia y confianza |
|---|---|---|---|---|
| R-05 | Mancuerna ≈ polea, DL Baja | Larsen contrasta con un factor de Bayes frente a diferencia nula; **sin margen de equivalencia**; intervalos de credibilidad tan anchos como el cambio total (0,5–1 mm); sin control | **No se detectó diferencia entre mancuerna y polea (rango 0–90°, entrenados, 8 semanas); equivalencia práctica no demostrada** | DL, **Muy baja** para equivalencia |
| R-08 | Lanza: el deltoides medio no figura entre los que aumentaron más que el control | Ausencia de significación leída como dato | **Inconcluyente** para el deltoides medio con press de banca | INS |
| — | Crecimiento absoluto del deltoides lateral (v0.3: DL, Muy baja) | Sin cambio: sin grupo control; error ≈ cambio | Se mantiene | DL, Muy baja |
Se mantiene: la ausencia de estudios por porción no es ausencia de contribución de anterior y posterior.


---


## REVISIÓN v0.3 · 17-12-2026
Nuevo: texto completo de Larsen 2025 (REF-0010); búsqueda ampliada (OpenAlex; Europe PMC solo para texto); lista de cotejo (`COTEJOS-ESTUDIOS-PRIORITARIOS.md` §4). Revisión de una sola pasada; **doble revisión independiente: no disponible**.

### Cambios respecto al 16-12-2026
| Afirmación anterior | Lectura nueva (qué la motiva) | Estado actual |
|---|---|---|
| «Evidencia directa limitada de que la elevación lateral aumenta el grosor del deltoides lateral (DL, confianza Baja)» | Texto completo: **sin grupo control**; error típico ≈ 0,4–0,47 mm frente a cambios de 0,5–1 mm; los participantes ya entrenaban el deltoides (≈ 7 series/semana) y el estudio se diseñó para comparar condiciones, no para demostrar el crecimiento absoluto | **Crecimiento absoluto del deltoides lateral con elevación lateral: DL, confianza Muy baja** (compatible, no demostrado). Lo que se mantiene: no hay indicio de que no crezca |
| «Mancuerna y polea: DL, confianza Media» | Equivalencia con apoyo bayesiano (BF < 0,01 multivariante) pero: rango fijado a 0–90° (los autores señalan que pudo limitar la ventaja de la polea), tempo y altura de polea fijados, 8 semanas, entrenados, evaluador no totalmente cegado, financiación de Jaquish Biomedical y un autor con vínculo previo con Tonal | **Equivalencia relativa mancuerna ≈ polea con rango 0–90°: DL, confianza Baja** (antes Media). La rebaja se debe a precisión de medida y generalización, no a una contradicción |
| «Lanza 2024 midió el deltoides medio» | Se mantiene: el resumen cita deltoides anterior y medio; no se asocia al «lateral» del catálogo | Sin cambio |
| Anterior y posterior: insuficiente en hipertrofia | Nuevas búsquedas (OpenAlex) no localizan estudios longitudinales por porción; Larsen afirma que no hay estudios previos de grosor del deltoides lateral | **INS** (no localizado; no es ausencia de contribución) |

### Efecto sobre la extrapolación
- La equivalencia **no** se hereda a polea con mayor recorrido de aducción, a rango > 90°, a plano escapular ni a otras alturas de polea (el propio estudio propone investigarlo).
- `seated-dumbbell-lateral-raise` sigue como IR débil; `band-lateral-raise` y la variante con placa, bloqueadas (E7).

### Limitaciones que permanecen
Material suplementario no leído; no se leyeron REF-0015, REF-0016 ni REF-0019 más allá del resumen; no se ha buscado en la base de EMG por portales distintos de PubMed y OpenAlex.


---

## Texto del piloto de 16-12-2026 (conservado íntegro; léase junto con la revisión de arriba, que prevalece donde difieren)


16-12-2026 · Ejecución del piloto con el protocolo v0.2. **No asigna coeficientes ni modifica el catálogo.** Las fuentes se leyeron a nivel de resumen (PubMed/Crossref); lo que exigiría el texto completo se indica. «Revisión»: una sola persona/pasada; **no hay doble revisión independiente** (ver §8).

Etiquetas: **[H]** hecho verificado · **[EV]** lo que la evidencia citada muestra (según su resumen) · **[I]** inferencia · **[R]** recomendación metodológica.

## 1. Objetivo y ejercicios
Evaluar una atribución muscular relativamente aislada, comprobar qué se puede concluir de biomecánica, EMG e hipertrofia longitudinal, diferenciar las porciones del deltoides y probar los límites de extrapolación entre variantes.

| Ejercicio (id TRAZO) | Nivel en el mapa | Papel en el piloto | Catálogo actual (solo informativo, sin valor probatorio) |
|---|---|---|---|
| `lateral-raise` | Referencia | Ficha base | Deltoides primario; función LateralDeltoid Direct [H] |
| `cable-lateral-raise` | Independiente | Hay evidencia directa mancuerna frente a polea | Deltoides primario; unilateral [H] |
| `seated-dumbbell-lateral-raise` | Variante | Prueba de extrapolación | Deltoides primario [H] |
| `band-lateral-raise` | Variante | Prueba de extrapolación | Deltoides primario [H] |
| `single-arm-plate-loaded-lateral-raise` | Independiente | Prueba de extrapolación | Deltoides primario; unilateral [H] |

Músculos de la taxonomía: DEL-ANT, DEL-LAT, DEL-POST (regiones del músculo DEL), TRAP-SUP y MR-INF/MR-TMI como solapamientos.

## 2. Búsqueda (reproducible)
Fecha: 2026-12-16 · Base: PubMed (E-utilities), Crossref para metadatos y correcciones. Europe PMC no respondió (error 503) y no se usó.

| Búsqueda | Resultado |
|---|---|
| `("lateral raise"[tiab] OR "lateral raises"[tiab]) AND (hypertrophy OR "muscle thickness" OR "cross-sectional area")` | 0 resultados |
| `lateral raise deltoid muscle thickness ultrasound resistance training` | 1 (Larsen 2025) |
| `deltoid[tiab] AND (hypertrophy OR "muscle thickness" OR "muscle volume") AND ("resistance training" OR exercise)` | 24; relevantes: Larsen 2025, Lanza 2024 |
| `("anterior deltoid" OR "middle deltoid" OR "lateral deltoid" OR "posterior deltoid") AND ("upper-body" OR "resistance exercises") AND ("muscle activity" OR EMG)` | 48; relevante: ninguno nuevo útil |
| `(deltoid) AND (systematic review OR meta-analysis) AND (hypertrophy OR muscle activity OR electromyograph*) AND exercise` | 3; relevante: Rabello 2024 (REF-0015) |
| `Coratella[au] AND (deltoid OR shoulder press OR lateral raise)` | 9; relevantes: Coratella 2020 (REF-0016), 2022 (REF-0017), Padovan 2026 (REF-0018) |
| `deltoid[ti] AND ("moment arm" OR "musculoskeletal model" OR "muscle force") AND (abduction OR elevation)` | 16; casi todos de artroplastia inversa, excluidos |
| `("lateral raise" OR "shoulder abduction") AND (electromyograph* OR EMG) AND deltoid` | 99; muchos fuera de tema; se incluyó Hecker 2021 (REF-0019), estudio in vivo de contribución del deltoides a la fuerza |
| `rear delt OR posterior deltoid hypertrophy training study` | 18; sin estudio útil de hipertrofia del deltoides posterior |

Criterios: se incluyen estudios en humanos sanos que midan deltoides (entero o por porciones) con un ejercicio de hombro del catálogo. Se excluyen artroplastia, patología y estudios sin deltoides. **Limitación [H]:** la búsqueda no es exhaustiva (una base, un día, sin revisión de referencias); resultados negativos significan «no localizado», no «no existe».

## 3. Fuentes usadas (registro en `REGISTRO-FUENTES-CIENTIFICAS.csv`)
REF-0010 Larsen 2025 (hipertrofia, mancuerna frente a polea) · REF-0009 Lanza 2024 (hipertrofia, press de banca) · REF-0015 Rabello 2024 (SR de EMG por porción) · REF-0016 Coratella 2020 (EMG de variantes de elevación) · REF-0017 y REF-0018 (EMG de press militar) · REF-0019 Hecker 2021 (contribución del deltoides a la fuerza) · REF-0008 Varovic 2025 (longitud muscular, contexto).

## 4. Fichas por relación (resumen normalizado)

### 4.1 `lateral-raise` × DEL-LAT (deltoides medio/lateral)
| Campo | Contenido |
|---|---|
| Participación anatómica y funcional | La porción acromial del deltoides es un abductor del hombro [H, anatomía estándar] |
| Papel biomecánico | Agonista [I desde anatomía + REF-0019]. REF-0019 [EV]: el deltoides en conjunto aporta de 24 % (0°) a 75 % (120°) de la fuerza isométrica de abducción, en 12 voluntarios con bloqueo del nervio axilar. No separa porciones ni mide el ejercicio |
| EMG | REF-0016 [EV]: en culturistas (n=10) el deltoides medio mostró mayor RMS en elevación lateral neutra que con rotación externa, codo flexionado y elevación frontal. REF-0015 [EV] (SR de 33 estudios): las abducciones y abducciones horizontales dieron la mayor activación del deltoides medio y la elevación lateral con rotación interna fue el ejercicio individual más activador. Los dos resúmenes no son directamente comparables (el de REF-0016 no declara la comparación neutra frente a interna para el deltoides medio) [pendiente de texto completo] |
| Hipertrofia longitudinal | REF-0010 [EV]: elevaciones laterales (cinco series al fallo, dos veces por semana, 8 semanas) aumentaron el grosor del deltoides lateral +3,3 % a +4,6 % en personas entrenadas (n=24), medido por ecografía en su parte proximal y distal. **No hay grupo sin entrenar**, por lo que el aumento no se separa de otras causas |
| Región evaluada | Deltoides lateral, regiones proximal y distal del músculo (no porciones del deltoides) |
| Condiciones de ejecución | Elevación con mancuerna o polea, rango igualado, al fallo |
| Inferencias | Que el aumento observado se deba al ejercicio es una inferencia por ausencia de control |
| Incertidumbres | Una sola población (entrenados), un solo estudio, sin control, ecografía solo del lateral |
| **Conclusión respaldada** | Hay **evidencia directa limitada** de que la elevación lateral aumenta el grosor del deltoides lateral; EMG indica activación alta del deltoides medio; biomecánica coherente |
| Tipo de evidencia / confianza | Biomecánica: IB (REF-0019 aporta el deltoides entero). EMG: DL. Hipertrofia: **DL, confianza Baja** (estudio único sin grupo control) |

### 4.2 `lateral-raise` × DEL-ANT y DEL-POST
| Campo | Contenido |
|---|---|
| EMG | REF-0016 [EV]: la elevación lateral con rotación interna elevó el deltoides posterior (también trapecio superior y tríceps); la elevación frontal activó sobre todo deltoides anterior y pectoral. El resumen no dice qué activación muestra el deltoides anterior en la elevación lateral neutra |
| Hipertrofia | **No se ha localizado** estudio longitudinal de hipertrofia del deltoides anterior o posterior con elevación lateral |
| Conclusión respaldada | Participación EMG de las tres porciones en variantes de elevación, con diferencias según la rotación del húmero; **hipertrofia de anterior y posterior: insuficiente** |
| Tipo / confianza | EMG: DL (un estudio con n=10; REF-0015 como apoyo). Hipertrofia: **Insuficiente (no localizada)** |

### 4.3 Variantes de la familia
| Ejercicio | Qué cambia frente a la referencia | Evidencia directa | Herencia desde `lateral-raise` | Conclusión |
|---|---|---|---|---|
| `cable-lateral-raise` | Perfil de resistencia (polea), unilateral | REF-0010 [EV]: igual crecimiento que con mancuerna con rango igualado; apoyo bayesiano moderado a extremo a la hipótesis nula (n=24 entrenados) | No hace falta heredar: hay estudio directo | **DL, confianza Media** para la equivalencia relativa mancuerna ≈ polea con rango igualado (diseño intraindividual) |
| `seated-dumbbell-lateral-raise` | Postura (sentado: menos impulso) | Ninguna localizada | Posible herencia **IR** si la postura no altera rango ni perfil de resistencia (E2); no probado | IR, confianza Baja; ficha propia pendiente |
| `band-lateral-raise` | Perfil de resistencia ascendente | Ninguna | **Bloqueada** (E7: perfil de resistencia es condición crítica) | Insuficiente |
| `single-arm-plate-loaded-lateral-raise` | Trayectoria guiada y perfil de máquina | Ninguna | **Bloqueada** (E7) | Insuficiente |

### 4.4 Presses y deltoides (relación indirecta de la familia vecina)
| Hecho | Fuente |
|---|---|
| Press de banca 10 semanas, 13 entrenados frente a 11 controles: el pectoral mayor, el pectoral menor, el deltoides anterior y el tríceps aumentaron más que en el control; el deltoides medio no figura entre los que aumentaron más que el control (el resumen no lo afirma ni lo niega explícitamente) | REF-0009 |
| EMG en press militar: el trasnuca elevó la excitación del medio y el posterior frente al frontal; el frontal favoreció al pectoral y al deltoides anterior | REF-0017, REF-0018 |

Conclusión: hay EMG de deltoides lateral en presses pero **no** estudio de hipertrofia localizado para el deltoides lateral con presses; la función «Partial» del catálogo para presses verticales sigue siendo una inferencia (IB) sin respaldo longitudinal [EV: no localizado].

## 5. Qué muestra el piloto sobre la pregunta de partida
1. **Atribución aislada:** la elevación lateral tiene evidencia directa para el deltoides lateral (ecografía) y EMG que respalda a las tres porciones en distinto grado; sin embargo **no se puede cuantificar** la contribución de cada porción.
2. **Regiones:** el estudio de hipertrofia mide regiones proximal y distal del deltoides lateral, no cabezas. La distinción anterior/lateral/posterior por ejercicio solo existe para EMG.
3. **Biomecánica, EMG e hipertrofia concluyen distinto:** biomecánica y EMG sostienen un rol; la hipertrofia solo se apoya para el lateral y con evidencia limitada.
4. **Extrapolación:** la herencia mancuerna → polea la sostiene un estudio; las demás variantes no tienen evidencia y la herencia se bloquea o queda como IR débil.

## 6. Comparación con el catálogo actual (informativa)
El catálogo cuenta «Deltoides» como un grupo con primario; el piloto muestra que (a) la evidencia disponible permite hablar de deltoides lateral y, con menos soporte, de anterior/posterior en EMG; (b) no hay base para repartir contribuciones entre porciones. **No se propone ningún valor.**

## 7. Reglas E1–E8 aplicadas
E1 (no extrapolar por nombre/firma) evitó heredar entre `band-lateral-raise` y `lateral-raise`, aunque tienen la misma firma de auditoría. E2 y E7 funcionaron; E8 no fue necesaria. La regla E2 necesita **lista de condiciones críticas por familia**: en F07 son perfil de resistencia, rango de movimiento, rotación del húmero y unilateral/bilateral (no figuraba en el protocolo v0.1).

## 8. Revisión y doble revisión
Conclusiones de impacto elevado en este piloto: ninguna (el piloto no cambia clasificación primario/secundario). Revisión realizada: **una sola**, por el autor de la ficha; **no se simula** doble revisión. Pendiente: lectura de texto completo de REF-0010 y REF-0016 antes de pasar de «provisional» a «revisada».

## 9. Incertidumbres que quedan
- Resultado del deltoides anterior/posterior en la elevación lateral con hipertrofia.
- Lectura de REF-0015 en detalle (heterogeneidad entre estudios).
- Si el deltoides lateral crece con presses verticales.
- Efecto del rango de movimiento y de la rotación del húmero sobre la hipertrofia (solo EMG).
