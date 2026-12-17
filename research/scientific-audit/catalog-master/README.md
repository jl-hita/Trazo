# Expediente maestro de investigación científica del catálogo TRAZO

> **Infraestructura documental y de control.** Esta carpeta **no contiene resultados científicos nuevos**. El único material investigado es la familia F23, de forma provisional y con revisión crítica abierta (PR #377, no fusionada). No contiene cambios funcionales ni decisiones aprobadas, no asigna coeficientes y no forma parte de la documentación oficial del producto.

## Qué es

El sistema que permitirá investigar de forma trazable las contribuciones musculares de los ejercicios del catálogo. Parte del seed vigente de `main` (ver [11](11-AUDITORIA-INICIAL-DEL-CATALOGO.md) para el snapshot exacto) y registra qué se ha investigado y qué no.

## Archivos

| Archivo | Contenido |
|---|---|
| [00-ALCANCE-Y-METODOLOGIA.md](00-ALCANCE-Y-METODOLOGIA.md) | Protocolo científico común |
| [01-INVENTARIO-MAESTRO.csv](01-INVENTARIO-MAESTRO.csv) | Un ejercicio por fila, con los campos del seed y su estado de investigación |
| [02-TAXONOMIA-Y-FAMILIAS.md](02-TAXONOMIA-Y-FAMILIAS.md) | Taxonomía de familias, casos ambiguos y variantes que no se agrupan |
| [02-ASIGNACION-DE-FAMILIAS.csv](02-ASIGNACION-DE-FAMILIAS.csv) | Familia principal y justificación por ejercicio |
| [03-MATRIZ-RELACIONES-MUSCULARES.csv](03-MATRIZ-RELACIONES-MUSCULARES.csv) | Relaciones **declaradas por el seed** (una fila por relación) |
| [04-MATRIZ-CRIBADO-MUSCULAR.csv](04-MATRIZ-CRIBADO-MUSCULAR.csv) | Cribado de los ejercicios × 20 grupos, para detectar omisiones (**no afirma relaciones**) |
| [05-REGISTRO-FUENTES.csv](05-REGISTRO-FUENTES.csv) | Registro bibliográfico (vacío: solo cabecera) |
| [06-PLANTILLA-FICHA-EJERCICIO.md](06-PLANTILLA-FICHA-EJERCICIO.md) | Plantilla de ficha individual |
| [07-PLANTILLA-INFORME-FAMILIA.md](07-PLANTILLA-INFORME-FAMILIA.md) | Plantilla de informe de familia |
| [08-REGISTRO-DECISIONES-Y-CAMBIOS.md](08-REGISTRO-DECISIONES-Y-CAMBIOS.md) | Historial de decisiones y cambios |
| [09-PANEL-DE-COBERTURA.md](09-PANEL-DE-COBERTURA.md) | Contadores regenerados desde los CSV |
| [10-PLAN-DE-INVESTIGACION.md](10-PLAN-DE-INVESTIGACION.md) | Secuencia propuesta, sin fechas |
| [11-AUDITORIA-INICIAL-DEL-CATALOGO.md](11-AUDITORIA-INICIAL-DEL-CATALOGO.md) | Auditoría inicial y hallazgos |
| [12-DICCIONARIO-DE-DATOS.json](12-DICCIONARIO-DE-DATOS.json) | Columnas y valores permitidos |
| [SNAPSHOT.json](SNAPSHOT.json) | Commit, hash del seed y conteos de referencia |
| [validate_dossier.py](validate_dossier.py) | Validador (Python estándar, solo lectura) |
| [families/](families/) | Una carpeta por familia con su inventario inicial |

## Cómo validar

Desde esta carpeta (o desde la raíz del repositorio):

```powershell
python research/scientific-audit/catalog-master/validate_dossier.py
```

Comprueba que el inventario coincide con el seed, que las relaciones y el cribado están completos y sin duplicados, que cada ejercicio tiene una sola familia, que las referencias existen, que los valores pertenecen al diccionario y que el panel se regenera idéntico desde los CSV. Termina con código distinto de cero si hay errores. Para regenerar el panel: `python validate_dossier.py --write-panel`.

## Familias

39 familias (ver [02](02-TAXONOMIA-Y-FAMILIAS.md)). **F23** es la primera familia investigada, provisional y con revisión crítica abierta; el resto no está iniciado.

## Reglas

- No se modifica el seed ni ningún archivo fuera de esta carpeta.
- Los coeficientes del seed son parámetros del modelo, no evidencia.
- La ausencia de estudios no implica ausencia de participación muscular.
- Las conclusiones son provisionales hasta una revisión crítica independiente registrada.
- No se redistribuyen textos con restricciones de acceso o licencia.
