# Tipo de serie: diseño (fase 4, sin implementar)

Fecha: 2027-01-01. Estado: pendiente de decisión. No hay código asociado.

## Qué pide la comparación
Otras apps dejan marcar cada serie como calentamiento, descendente (drop) o al fallo.

## Qué hace TRAZO hoy

| Tipo | Hoy |
|---|---|
| Calentamiento | Se prescribe (número de series y pesos sugeridos). **No se registra.** |
| Descendente, rest-pause, myo-reps | Son técnicas prescritas. Sus tramos se registran (`segmentIndex` 1–10) y cuentan como +0,5 sobre la serie principal. |
| Al fallo | Se registra como RIR 0. |
| Importación | Las filas de calentamiento se descartan y se cuentan como omitidas. |

## Propuesta

1. **Al fallo: no añadir nada.** RIR 0 ya lo dice y el motor ya lo lee. Un segundo campo podría contradecirlo.
2. **Descendente: no añadir un tipo.** Existe como técnica. Si se quiere permitir una no prescrita, es una decisión aparte
   (qué pasa con la recuperación, que hoy limita el RIR a 1 cuando hay tramos).
3. **Calentamiento: registro opcional, separado de las series de trabajo.**

### Por qué separado y no una marca en la serie
Carga, récords, 1RM estimado, volumen semanal, adherencia y recuperación leen las series registradas, filtrando por
«completada» y «tramo principal». Una marca obligaría a excluir el calentamiento en cada una de esas consultas y en las que
se escriban después; olvidar una haría que una serie ligera bajara una carga o inflara el volumen.

- Tabla propia `workout_warmup_sets` (entreno, ejercicio, número, peso, repeticiones).
- Campo nuevo y opcional `warmups` en el registro de la sesión; las apps antiguas no lo envían.
- El motor no la lee: ni evidencia, ni volumen, ni récords, ni recuperación, ni calorías (que ya estiman el calentamiento
  a partir de la prescripción).
- Solo se muestra en el diario, y entra en la exportación y el borrado de la cuenta.
- La importación sigue como ahora.

## Comprobaciones si se aprueba
- Con y sin calentamientos registrados, el plan siguiente, el progreso y los récords son idénticos.
- Una app antigua sigue registrando y leyendo igual.
- Reenvío sin conexión: no se duplican.

## Decisiones que faltan
1. ¿Merece la pena registrar el calentamiento? No cambia ninguna recomendación: solo queda anotado.
2. ¿Permitir una serie descendente no prescrita?

Recomendación: no hacer ninguna de las dos por ahora. El valor para el entrenamiento es pequeño y añade pasos durante la
sesión. Si los usuarios lo piden, hacer la 1 tal como está descrita.
