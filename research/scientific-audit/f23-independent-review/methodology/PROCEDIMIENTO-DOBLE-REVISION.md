# Procedimiento de doble revisión

**Versión 0.1** · 17-12-2026 · Procedimiento del protocolo (v0.3). **Estado: definido; sin revisor independiente disponible; ninguna segunda revisión realizada.** No se citan nombres, credenciales ni revisores. Las conclusiones de impacto elevado permanecen **provisionales** hasta completar este procedimiento.

## 1. Qué conclusiones requieren segunda revisión
Una conclusión se marca «impacto elevado» (IE) si cumple **al menos una**:
1. Atribuye contribución indirecta a un músculo en un ejercicio multiarticular (p. ej. aductores o isquios en sentadilla o prensa).
2. Establece diferencias relevantes entre variantes (p. ej. mancuerna frente a polea; máquina frente a barra libre).
3. Propone cambiar un músculo entre primario y secundario o entre «participa» y «no participa».
4. Podría afectar a la prescripción semanal de grandes grupos musculares (cuádriceps, glúteos, espalda, pecho).
5. Declara **ausencia** de hipertrofia o de estímulo en un músculo (resultado nulo).
6. Hereda una conclusión entre ejercicios (extrapolación IR) que afecta a más de un ejercicio del catálogo.
La ficha lleva `impactoElevado = Sí/No` con el criterio que lo motivó. Si hay duda, se marca Sí.

## 2. Condiciones de independencia
El segundo revisor debe: (a) no haber redactado ni editado la ficha; (b) no haber recibido la conclusión del primero antes de redactar la suya; (c) declarar conflictos de interés relevantes con los autores o patrocinadores de las fuentes; (d) tener formación suficiente para evaluar diseño de estudios de entrenamiento (criterio del responsable del proyecto). **Una relectura del mismo investigador, de otro modelo de lenguaje con el mismo material de entrada o de la misma sesión no es doble revisión**; puede registrarse como «autocomprobación» pero no cambia el estado.

## 3. Qué recibe el segundo revisor
Paquete de revisión (sin la conclusión del primero en la fase A):
1. Pregunta exacta (ejercicio del catálogo, músculo o región, dimensión: participación, EMG o hipertrofia).
2. Cadenas de búsqueda, bases y fechas (protocolo §6.2).
3. Lista de fuentes con identificadores (DOI, PMID), enlace legal al texto y nivel de lectura.
4. Cotejo de calidad de cada fuente (`LISTA-COTEJO-CALIDAD-ESTUDIOS.md`) **solo como lista de ítems vacía** en la fase A.
5. Condiciones críticas de la familia (protocolo §7.1).
6. Instrucciones de este procedimiento.
Fase B (después de su conclusión independiente): la ficha completa del primer revisor.

## 4. Pasos del segundo revisor
**Fase A · independiente**
1. **Fuentes:** comprobar que cada referencia existe y que sus datos coinciden con el registro (título, autores, año, DOI, PMID, estado editorial). Anotar discrepancias.
2. **Resultados:** para cada estudio decisivo leer métodos, resultados y tablas, no solo el resumen, y extraer por su cuenta los datos que apoyan o contradicen la pregunta.
3. **Condiciones de ejecución:** comparar ejercicio, profundidad o recorrido, implemento, carga y población con el ejercicio del catálogo.
4. **Cotejo:** rellenar la lista de calidad por su cuenta.
5. **Extrapolación:** decidir si alguna herencia es admisible según E1–E10.
6. **Búsqueda:** repetir al menos una búsqueda en otra base y buscar evidencia contraria o nula.
7. **Conclusión propia:** redactar tipo de evidencia, confianza y conclusión respaldada, **sin ver** la del primero. Registrar fecha, tiempo dedicado y material realmente leído.
**Fase B · contraste**
8. Recibir la ficha del primer revisor y comparar campo a campo.

## 5. Discrepancias
| Tipo | Ejemplo | Resolución |
|---|---|---|
| **Factual** | Un dato del estudio se leyó distinto | Se contrasta con el texto original; prevalece el texto; se corrige la ficha |
| **De clasificación** | DL frente a IR, confianza Media frente a Baja | Cada uno argumenta por escrito con ítems del cotejo; si persiste, vale la **menos favorable** para la afirmación |
| **De alcance** | ¿Se puede heredar a otra variante? | Mientras no haya acuerdo, no se hereda |
| **De fuente** | Una referencia se considera inválida | Se excluye mientras se resuelve; se registra el motivo |
La resolución se registra en la ficha como «discrepancia: tema, posición de cada revisor, resolución, fecha».

## 6. Si no hay acuerdo
1. La conclusión queda **«en disputa»**, con ambas posiciones registradas.
2. Se aplica la **más conservadora** (menor confianza; sin herencia; «insuficiente» si hay disputa sobre si hay evidencia).
3. Se escala a la persona responsable del proyecto, que puede (a) pedir un tercer revisor, (b) pedir más búsqueda o texto completo, o (c) aceptar el estado «en disputa». **No puede cerrarse por votación automática ni por mayor número de citas.**
4. Una conclusión «en disputa» no se usa como base de ninguna decisión de producto.

## 7. Si no hay segundo revisor independiente
- El estado de revisión independiente es **«No disponible»**.
- La conclusión permanece **«provisional, pendiente de doble revisión»**; no se rotula «revisada».
- Puede documentarse una autocomprobación (diferente de la primera pasada: otro día, rehacer el cotejo sin ver el anterior) con el nombre de **autocomprobación**; **no** cambia el estado.
- Las decisiones futuras de producto no deben apoyarse en conclusiones IE provisionales sin dejarlo expreso.

## 8. Registro del resultado
Campos de la ficha y de la matriz:
`impactoElevado`, `criterioImpacto`, `estadoRevisionIndependiente` (**Pendiente · Realizada sin discrepancias · Realizada con discrepancias · No disponible**), `revisor2` (identificador acordado, sin datos personales si no se desea), `fechaRevision2`, `materialLeidoRevisor2`, `conclusionRevisor2` (previa al contraste), `discrepancias`, `resolucion`.
Estado de la conclusión: **Provisional** → **Revisada** (solo si «Realizada sin discrepancias» o discrepancias resueltas) → **En disputa**.

## 9. Estado actual
| Conclusión de impacto elevado | Estado de la revisión independiente |
|---|---|
| Aductores en sentadilla y prensa | No disponible |
| Glúteo mayor en prensa | No disponible |
| Recto femoral e isquios en sentadilla y prensa (resultados nulos o parciales) | No disponible |
| Equivalencia mancuerna ≈ polea (extrapolación a otras variantes) | No disponible |
Ninguna se da por revisada.
