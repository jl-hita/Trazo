# Roadmap: mejoras de registro y consulta (1-1-2027)

Origen: comparación del 1-1-2027 entre TRAZO y las versiones gratuitas de Strong (6.3.1) y Hevy para Android, con cuentas de prueba. Las funciones de pago de ambas no se han probado.

El orden es el aprobado. Cada fase se integra y publica por separado. Ninguna cambia la versión mínima o recomendada de Android sin aviso previo con los valores exactos.

## Fase 1. Historial desde el ejercicio

**Objetivo:** ver, desde la ficha de un ejercicio y desde el entrenamiento en curso, lo que la persona ha hecho antes con él.

- Alcance: pestañas o secciones en la ficha con resumen (mejor serie, 1RM estimado), historial por fecha y gráfica. Reutiliza los datos de `/api/v1/plans/progress` y del Diario; incluye lo importado y emparejado.
- Aceptación: a un toque desde la ficha y desde el entreno; estado vacío claro; funciona con ejercicios por tiempo, asistidos y con mancuernas (convención de una mancuerna).
- Por decidir: si sigue el mismo acceso (gratuito o Premium) que Progreso. Propuesta: el mismo que Progreso, sin cambiarlo.

## Fase 2. Nota por ejercicio

**Objetivo:** anotar ajustes propios ("agarre más ancho", "banco en la 3") y verlos la próxima vez que toque el ejercicio.

- Alcance: una nota fija por persona y ejercicio, editable durante el entreno y desde la ficha. Incluida en la exportación y en el borrado de cuenta. Cola sin conexión.
- Límites: el motor no la lee; no se comparte con la comunidad ni entra en análisis.
- Por decidir antes de implementar: puede contener datos de salud. Propuesta: texto corto, aviso de no escribir datos de salud, como en los comentarios de la app, y revisar la política de privacidad.

## Fase 3. Músculos trabajados en cada entrenamiento

**Objetivo:** mostrar en el detalle de un entrenamiento qué músculos se trabajaron.

- Alcance: cálculo en el servidor con el mismo criterio que el volumen semanal (1 por serie en cada músculo principal, 0,5 repartido entre partes), presentado en series, no en porcentajes. Incluye entrenos importados emparejados.
- Aceptación: la suma de los entrenos de una semana coincide con el volumen semanal de Progreso.

## Fase 4. Tipo de serie al registrar

**Objetivo:** marcar con un toque calentamiento, descendente o al fallo.

- Primero diseño, sin código: qué lee el motor de cada tipo, cómo convive con las técnicas prescritas y con las apps antiguas, y si la importación debe conservar los calentamientos que hoy descarta.
- Condiciones: contrato aditivo; el calentamiento no cuenta como evidencia ni como volumen; pruebas del motor antes y después.
- Requiere tu aprobación del diseño antes de implementar.

## Fase 5. Demostraciones animadas

**Situación:** las de Strong y Hevy son renders 3D con anatomía. Las ilustraciones propias retiradas en noviembre de 2026 eran figuras planas de perfil; esa técnica queda descartada. No hay presupuesto para licenciar material.

- Única vía sin coste a valorar: modelo humano 3D de licencia libre (CC0), animado y renderizado con Blender. **No está comprobado que alcance la calidad necesaria.**
- Piloto de tres ejercicios (sentadilla, press de banca y dominada). Se comparan lado a lado con la referencia y decides. Si no convencen, se cierra la fase y no se publica nada.
- Límites: no copiar, calcar ni usar como entrada las animaciones de terceros; la licencia de RepDB prohíbe además derivar material generativo de sus imágenes. Anotar origen y licencia en `provenance.json`.
- Antes de empezar: autorizar la descarga de Blender y del modelo.
- Alternativa mientras tanto: alternar con fundido las dos imágenes (inicio y final) en los ejercicios que ya las tienen, si su licencia lo permite.

## Fuera de alcance

Ofertas con cuenta atrás y entrenamientos visibles para todos por defecto.
