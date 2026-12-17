# Expediente maestro de investigación científica del catálogo TRAZO

> **Infraestructura documental y de control, en revisión.** Esta carpeta **no contiene resultados científicos nuevos**. El único material investigado es la familia F23, de forma provisional y con revisión crítica abierta (PR #377, no fusionada). No contiene cambios funcionales ni decisiones aprobadas, no asigna coeficientes y no forma parte de la documentación oficial del producto. La taxonomía anatómica y las clasificaciones son **propuestas pendientes de revisión independiente**.

## Qué es

El sistema que permitirá investigar de forma trazable las contribuciones musculares de los ejercicios del catálogo, **al nivel anatómico que la evidencia soporte** y sin quedar limitado por los 20 grupos del motor. Parte del seed vigente de `main` (ver [11](11-AUDITORIA-INICIAL-DEL-CATALOGO.md) para el snapshot exacto) y registra qué se ha investigado y qué no.

## Tres dimensiones independientes

| Dimensión | Qué clasifica | Archivos |
|---|---|---|
| Ejercicios | 153 ejercicios del seed en 39 familias de investigación | 01, 02 |
| Estructuras anatómicas | Taxonomía de investigación (músculos, cabezas, porciones, regiones de medición y agrupaciones) | 13, 15, 17, 18 |
| Grupos del motor | 20 grupos del producto (parámetros del motor, no estructuras anatómicas) | 14 (correspondencia), 03, 04 |

## Archivos

| Archivo | Contenido |
|---|---|
| [00-ALCANCE-Y-METODOLOGIA.md](00-ALCANCE-Y-METODOLOGIA.md) | Protocolo científico común, incluida la granularidad anatómica |
| [01-INVENTARIO-MAESTRO.csv](01-INVENTARIO-MAESTRO.csv) | Un ejercicio por fila, con los campos del seed y su estado de investigación |
| [02-TAXONOMIA-Y-FAMILIAS.md](02-TAXONOMIA-Y-FAMILIAS.md) | Taxonomía de familias de ejercicios, casos ambiguos y variantes que no se agrupan |
| [02-ASIGNACION-DE-FAMILIAS.csv](02-ASIGNACION-DE-FAMILIAS.csv) | Familia principal y justificación por ejercicio |
| [03-MATRIZ-RELACIONES-MUSCULARES.csv](03-MATRIZ-RELACIONES-MUSCULARES.csv) | Relaciones científicas: las 463 declaradas por el seed y las que se identifiquen, con estado de evidencia por dominio |
| [04-MATRIZ-CRIBADO-MUSCULAR.csv](04-MATRIZ-CRIBADO-MUSCULAR.csv) | Cribado de los ejercicios × 20 grupos del motor (3.060 combinaciones; se conserva por continuidad) |
| [04-MATRIZ-CRIBADO-ANATOMICO.csv](04-MATRIZ-CRIBADO-ANATOMICO.csv) | Cribado de los ejercicios × estructuras cribables (13.005 combinaciones; **no afirma relaciones**; 522 combinaciones nacen de candidatas de anclaje y están pendientes de revisión) |
| [05-REGISTRO-FUENTES.csv](05-REGISTRO-FUENTES.csv) | Registro bibliográfico (vacío: solo cabecera) |
| [06-PLANTILLA-FICHA-EJERCICIO.md](06-PLANTILLA-FICHA-EJERCICIO.md) | Plantilla de ficha individual |
| [07-PLANTILLA-INFORME-FAMILIA.md](07-PLANTILLA-INFORME-FAMILIA.md) | Plantilla de informe de familia |
| [08-REGISTRO-DECISIONES-Y-CAMBIOS.md](08-REGISTRO-DECISIONES-Y-CAMBIOS.md) | Historial de decisiones y cambios |
| [09-PANEL-DE-COBERTURA.md](09-PANEL-DE-COBERTURA.md) | Contadores regenerados desde los CSV |
| [10-PLAN-DE-INVESTIGACION.md](10-PLAN-DE-INVESTIGACION.md) | Secuencia propuesta, sin fechas |
| [11-AUDITORIA-INICIAL-DEL-CATALOGO.md](11-AUDITORIA-INICIAL-DEL-CATALOGO.md) | Auditoría inicial y hallazgos |
| [12-DICCIONARIO-DE-DATOS.json](12-DICCIONARIO-DE-DATOS.json) | Columnas y valores permitidos |
| [13-TAXONOMIA-ANATOMICA.csv](13-TAXONOMIA-ANATOMICA.csv) | Taxonomía anatómica de investigación (propuesta) |
| [14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv](14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv) | Correspondencia con los 20 grupos del motor (solo investigación) |
| [15-TAXONOMIA-ANATOMICA.md](15-TAXONOMIA-ANATOMICA.md) | Criterios, jerarquía y limitaciones de la taxonomía anatómica |
| [16-CORRESPONDENCIA-F23.csv](16-CORRESPONDENCIA-F23.csv) | Correspondencia explícita de las 23 estructuras de F23 con la taxonomía (sin importar resultados) |
| [17-REFERENCIAS-ANATOMICAS.csv](17-REFERENCIAS-ANATOMICAS.csv) | Referencias anatómicas comprobadas (resumen o metadatos) que respaldan subdivisiones concretas |
| [18-SUBDIVISIONES-DISCUTIDAS.csv](18-SUBDIVISIONES-DISCUTIDAS.csv) | Subdivisiones discutidas, regiones de medición y agrupaciones de registro: evidencia, incertidumbre y decisión pendiente |
| [SNAPSHOT.json](SNAPSHOT.json) | Commit, hash del seed y conteos de referencia |
| [validate_dossier.py](validate_dossier.py) | Validador (Python estándar, solo lectura) |
| [test_validator.py](test_validator.py) | Pruebas del validador: caso correcto y copias temporales alteradas a propósito (nunca toca los archivos reales) |
| [families/](families/) | Una carpeta por familia con su inventario inicial |

## Cómo validar

Desde la raíz del repositorio:

```powershell
python research/scientific-audit/catalog-master/validate_dossier.py
```

Comprueba que el inventario coincide con el seed, que las relaciones y los dos cribados están completos y sin duplicados, que la taxonomía anatómica es una jerarquía sin ciclos con tipos compatibles y correspondencias válidas, que las candidatas de anclaje son coherentes con el seed, que las referencias y subdivisiones discutidas están documentadas, que cada ejercicio tiene una sola familia, que las referencias existen, que los valores pertenecen al diccionario, que F23 figura como investigación provisional y que el panel se regenera idéntico desde los CSV. Termina con código distinto de cero si hay errores. Para regenerar el panel: `python validate_dossier.py --write-panel`. Las pruebas del propio validador (caso correcto y copias alteradas a propósito) se ejecutan con `python research/scientific-audit/catalog-master/test_validator.py`.

## Familias

39 familias (ver [02](02-TAXONOMIA-Y-FAMILIAS.md)). **F23** es la primera familia investigada, provisional y con revisión crítica abierta; las otras 38 son nuevas y no están iniciadas.

## Reglas

- No se modifica el seed ni ningún archivo fuera de esta carpeta.
- Los coeficientes del seed son parámetros del motor, no evidencia.
- Los resultados se registran a la resolución anatómica que informa cada estudio; un resultado de agrupación no se reparte entre sus componentes.
- La ausencia de estudios no implica ausencia de participación muscular.
- Las conclusiones son provisionales hasta una revisión crítica independiente registrada.
- No se redistribuyen textos con restricciones de acceso o licencia.
