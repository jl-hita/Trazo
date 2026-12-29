# TRAZO — Auditoría de interfaz y experiencia (29-12-2026)

**Método.** App de `main` (`8004c69`, compilación de depuración) en el emulador Pixel 10 Pro, en español, contra el
servidor simulado `tools/mock-api` (no se tocó producción). Recorrido: acceso, elección y creación de plan, pestaña Plan,
sesión, entrenamiento, Progreso, Cuenta; texto del sistema al 150 %; tema claro. Diario, Análisis, Perfil y Comunidad se
revisaron con las capturas hechas ese mismo día al construirlos. Contraste calculado sobre la paleta del código.
No se probó en un teléfono físico, ni TalkBack, ni idiomas de derecha a izquierda, ni tableta, ni pago real.

## Puntos fuertes

- **Registro del entreno.** Peso precargado, «última vez» a la vista, una fila por serie con marca de hecho, temporizador
  de descanso con aviso, «Terminar sesión» fijo y salida que conserva lo anotado.
- **Jerarquía de la pestaña Plan.** La siguiente sesión es lo primero.
- **Coherencia visual.** Mismas tarjetas, botones y espaciados; tema oscuro y claro correctos; contraste del texto
  secundario por encima de 4,5:1 (5,1:1 el caso más bajo medido).
- **Honestidad en la interfaz.** «¿Por qué este ejercicio?», aviso de que el 1RM es estimado y de que no se mide tiempo de
  entrenamiento; los hitos no castigan el descanso.
- **Comunidad privada por defecto.** Se dice qué se comparte justo donde se activa.

## Puntos débiles

### P1 — corregir ya
1. **Con texto grande la tarjeta de ejercicio se rompe.** «Cambiar ejercicio», «Ver ejercicio» y «¿Por qué este
   ejercicio?» van en una `Row` sin salto de línea (`ui/plan/SessionScreen.kt`); al 150 % el tercero queda en una columna
   de una letra de ancho y la tarjeta se estira varias pantallas. Arreglo: `FlowRow`.
2. **La pantalla puede apagarse durante el entrenamiento.** No hay `keepScreenOn` en el código.

### P2 — mejora clara
3. **Entrenamiento denso arriba.** Las preguntas de recuperación (una por músculo) y su explicación van entre el ejercicio
   y la primera serie. «Última vez» se parte en dos líneas y separa «60 kg» de «× 7».
4. **Creación de plan en una sola columna larga.** «Generar mi plan» está deshabilitado y el motivo (elegir días) queda
   fuera de la vista al bajar. Diez desplegables de prioridad muscular siempre abiertos.
5. **Botones sin jerarquía.** Plan apila cinco botones iguales; Cuenta mezcla suscripción, preferencias, seguridad,
   privacidad y legal en una columna; en un grupo, «Eliminar grupo» y «Editar nombres» se ven igual.
6. **Nombres que confunden.** «Ajustes de TRAZO» es el historial de cambios del motor y suena a ajustes de la app.
7. **Mensajes comerciales contradictorios.** «TRAZO es gratis por ahora» junto a «Invitar y ganar Premium» y «Con
   Premium, TRAZO ajusta…».
8. **Texto legal en mitad de Cuenta.** El consentimiento de mejora ocupa unas quince líneas junto a un interruptor.
9. **Progreso.** Análisis gasta media pantalla en selectores antes de enseñar un dato; el volumen se muestra en toneladas
   en el Resumen y en kg en el resto; «sem.» y «1RM est.» abreviados.
10. **Sin conexión.** Diario, Análisis, Perfil y Comunidad no guardan copia local.

### P3 — pulido
11. Sin respuesta háptica al marcar una serie; sin «deslizar para actualizar»; las cargas son un indicador sin esqueleto.
12. Sin diseño para tableta ni horizontal.
13. Con texto grande, «Serie 1» se parte en dos líneas en la tabla.

## Estado de la auditoría del 01-12 (`Trazo.Android/docs/ui-ux-audit-2026-12-01.md`)

Resuelto o mejorado: guía de primera sesión, calentamiento visible en el entreno, desplegables de reparto y descarga, tema
claro. Sigue abierto: «última vez» agrupada, wizard por pasos, prioridades plegadas, Cuenta por grupos, acciones del Plan.

## Propuesta de futuro

1. **Arreglos rápidos:** `FlowRow`, pantalla encendida durante el entreno, «última vez» agrupada («60 kg × 8, 8, 7, 7»),
   unidades unificadas, motivo junto al botón deshabilitado, renombrar «Ajustes de TRAZO».
2. **Modo entrenamiento:** un ejercicio en primer plano, teclado numérico propio con ±2,5 kg, «igual que la última vez» en
   un toque, recuperación preguntada al terminar el ejercicio, descanso en la pantalla de bloqueo.
3. **Primera vez:** creación de plan en tres pasos (Tú, Tu semana, Detalles) con opciones avanzadas plegadas y una vista
   previa de la primera semana antes de confirmar.
4. **Cuenta por apartados:** Suscripción, Preferencias, Seguridad, Privacidad, Ayuda; lo destructivo aparte y en otro color.
5. **Medir antes de rediseñar:** cinco personas en la prueba cerrada haciendo su primer plan y su primer entreno; anotar
   dónde se paran.
6. **Accesibilidad:** pasada con TalkBack, texto al 200 %, árabe, y comprobarlo en la CI con capturas.
