# Revisión documental de 62 relaciones ejercicio-músculo

## Qué se le pide

Comprobar, relación por relación, si lo que el expediente afirma sobre un ejercicio y un músculo está respaldado por las fuentes que cita. **Es una revisión documental**: no es una validación profesional, clínica ni científica del modelo de TRAZO, y su resultado no se presentará como tal.

## Qué es la muestra

- 62 relaciones elegidas de forma **dirigida**, no aleatoria: se escogieron para buscar errores y discrepancias, no para representar al conjunto. No se le indica cómo se eligieron ni cuántas hay de cada tipo, a propósito.
- Las relaciones están en orden aleatorio y con identificadores nuevos (`REL-001` a `REL-062`).
- El expediente original lo redactó una persona que también participó en la investigación previa. Por eso se busca una lectura ajena.

## Qué contiene este paquete

| Archivo | Para qué |
|---|---|
| `01-GUIA-NEUTRAL.md` | Definiciones y criterios de lectura |
| `02-MUESTRA-CIEGA.csv` | Las 62 relaciones, con la afirmación del expediente y las limitaciones documentadas |
| `03-DOSSIER-BIBLIOGRAFICO.csv` | 88 referencias con identificadores, enlaces, tipo de estudio, disponibilidad real del texto y lo extraído del resumen |
| `04-FORMULARIO-EVALUACION.csv` | Una fila por relación, para sus respuestas |
| `04b-DECLARACION-DEL-REVISOR.csv` | Datos del revisor y de su acceso a las fuentes (opcional) |

Los CSV usan `;` como separador y UTF-8 con BOM (ábralos como UTF-8 si su programa no lo detecta).

## Cómo trabajar

1. Lea la guía.
2. Para cada fila de `02`, localice sus referencias en `03` (columna `relacionesQueLaCitan` y, en `02`, la lista `referencias`) y abra la fuente por DOI o PubMed.
3. Compare la fuente con la afirmación. **No tome como hecho el texto de la afirmación ni los extractos del dossier**: son lo que se quiere comprobar.
4. Rellene `04`. Puede dejar en blanco cualquier campo que no pueda evaluar.

## Límites del material que debe conocer

- Casi todas las referencias del dossier **se leyeron solo en resumen** (columna `disponibilidadDelTexto`). Los extractos son lo que un investigador sacó de ese resumen, no una cita literal.
- Algunas relaciones no citan ninguna fuente porque el expediente registra que no se localizaron estudios con una búsqueda acotada.
- El paquete no incluye las clasificaciones originales ni conclusiones de revisiones anteriores.
