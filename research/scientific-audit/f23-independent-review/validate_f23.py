# -*- coding: utf-8 -*-
"""Validador de coherencia del expediente F23 (solo biblioteca estándar).

Uso: python validate_f23.py [carpeta_del_expediente]
Código de salida 0 si todo es coherente; 1 si hay errores (uno por línea, con prefijo «ERROR»).
No modifica ningún archivo.
"""
import csv
import re
import sys
from pathlib import Path

EXERCISES = ["romanian-deadlift", "dumbbell-romanian-deadlift", "good-morning"]
STATES = {
    "Evidencia directa consistente",
    "Evidencia directa limitada",
    "Evidencia indirecta",
    "Evidencia insuficiente",
    "Resultados contradictorios o dependientes de la técnica",
    "Sin estudios directos localizados",
    "Evidencia biomecánica/modelizada específica, de confianza muy baja",
}
CORR_TYPES = {"exact", "aggregate", "partial", "pending_review", "none"}
ACCESS_PREFIX = ("1 Texto completo", "2 Texto parcial", "3 Solo resumen")
RETRACTED = {"REF-0038"}
REQUIRED_CHANGES = [f"C-{n}" for n in range(10, 33)]
REF_RE = re.compile(r"REF-\d{4}")
COHORT_PAIRS = [("REF-0012", "REF-0039"), ("REF-0064", "REF-0073")]


def read_csv(path):
    with open(path, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f, delimiter=";"))


def validate(root):
    root = Path(root)
    errs = []
    f23 = root / "f23"
    matrix = read_csv(f23 / "P1-F23-MATRIZ-COBERTURA.csv")
    review = read_csv(f23 / "P1-F23-REVISION-69-RELACIONES.csv")
    corr = read_csv(f23 / "P1-F23-CORRESPONDENCIAS-ANATOMICAS.csv")
    register = read_csv(root / "sources" / "REGISTRO-FUENTES-CIENTIFICAS.csv")
    texts = {p.name: p.read_text(encoding="utf-8") for p in f23.glob("*.md")}

    # 1. Estructura de la matriz
    if len(matrix) != 69:
        errs.append(f"matriz: se esperaban 69 relaciones y hay {len(matrix)}")
    for ex in EXERCISES:
        n = sum(1 for r in matrix if r["exerciseId"] == ex)
        if n != 23:
            errs.append(f"matriz: {ex} tiene {n} relaciones y se esperaban 23")
    keys = [(r["exerciseId"], r["taxId"]) for r in matrix]
    if len(set(keys)) != len(keys):
        errs.append("matriz: hay relaciones duplicadas (ejercicio, taxId)")
    if {r["exerciseId"] for r in matrix} - set(EXERCISES):
        errs.append("matriz: ejercicio fuera de F23")
    if sum(1 for r in matrix if r["impactoElevado"] == "Sí") != 16:
        errs.append("matriz: se esperaban 16 relaciones de impacto elevado")

    # 2. Registro: ids, DOI/PMID, acceso
    ids = [r["refId"] for r in register]
    if len(set(ids)) != len(ids):
        errs.append("registro: refId duplicados")
    seen = {}
    for col in ("doi", "pmid"):
        seen = {}
        for r in register:
            v = r[col].strip().lower()
            if not v or v.startswith("sin "):
                continue
            if v in seen:
                errs.append(f"registro: {col} duplicado {v} en {seen[v]} y {r['refId']}")
            seen[v] = r["refId"]
    for r in register:
        if not r["accesoContenido"].startswith(ACCESS_PREFIX):
            errs.append(f"registro: acceso no válido en {r['refId']}: {r['accesoContenido']!r}")
        if r["pmid"].strip() and r["pmid"].strip().isdigit() and r["urlDoi"].strip() and r["doi"].strip():
            if r["doi"].strip().lower() not in r["urlDoi"].strip().lower():
                errs.append(f"registro: DOI y urlDoi no coinciden en {r['refId']}")
    byid = {r["refId"]: r for r in register}
    # Correcciones de DOI exigidas por la ronda de cierre
    expected = {"REF-0073": ("10.1186/2052-1847-5-27", "24314057")}
    for ref, (doi, pmid) in expected.items():
        if ref not in byid or byid[ref]["doi"].strip().lower() != doi or byid[ref]["pmid"].strip() != pmid:
            errs.append(f"registro: {ref} debe tener DOI {doi} y PMID {pmid}")
    # 3. Estados y vocabulario
    for r in matrix:
        for col in ("estadoGlobal", "estadoBiomecanica", "estadoEMG", "estadoHipertrofiaLongitudinal"):
            if r[col] not in STATES:
                errs.append(f"matriz: estado fuera de la taxonomía en {r['exerciseId']}/{r['taxId']} ({col}): {r[col]!r}")
    for v in review:
        for col in ("estadoAnterior", "estadoFinal"):
            if col == "estadoFinal" and v[col] not in STATES:
                errs.append(f"revisión: estado fuera de la taxonomía en {v['exerciseId']}/{v['taxId']}: {v[col]!r}")
    forbidden = "No investigado"
    for name, text in texts.items():
        for line in text.splitlines():
            if forbidden in line and "sustituy" not in line.lower() and "«No investigado» ya no" not in line and "«No investigado»" not in line.split("|")[0] and not line.lstrip().startswith("| C-") and not line.lstrip().startswith("| P1F23-D") and not line.lstrip().startswith("| K-"):
                if not any(w in line.lower() for w in ("sustitu", "pasadas a", "pasar", "ya no se usa", "anterior", "antes", "tras el cierre")):
                    errs.append(f"{name}: uso de «No investigado» fuera de un contexto histórico")
                    break
    for r in matrix:
        for col, val in r.items():
            if val and forbidden in val and col != "cambioRonda2":
                errs.append(f"matriz: «No investigado» en {r['exerciseId']}/{r['taxId']} ({col})")
                break

    # 4. Revisión de 69 relaciones coherente con la matriz
    if len(review) != 69:
        errs.append(f"revisión: se esperaban 69 filas y hay {len(review)}")
    mk = {(r["exerciseId"], r["taxId"]): r for r in matrix}
    rk = [(v["exerciseId"], v["taxId"]) for v in review]
    if len(set(rk)) != len(rk):
        errs.append("revisión: filas duplicadas")
    if set(rk) != set(mk):
        errs.append("revisión: el conjunto de relaciones difiere del de la matriz")
    for v in review:
        m = mk.get((v["exerciseId"], v["taxId"]))
        if m and v["estadoFinal"] != m["estadoGlobal"]:
            errs.append(f"revisión: estado final distinto del de la matriz en {v['exerciseId']}/{v['taxId']}")
        if not v["revisionIndependiente"].lower().startswith("pendiente"):
            errs.append(f"revisión: revisión independiente declarada en {v['exerciseId']}/{v['taxId']}")
        if v["estadoFinal"] == "Evidencia directa consistente" and not v["evidenciaHipertrofiaAdaptacion"].startswith("Evidencia directa"):
            errs.append(f"revisión: consistencia afirmada sin hipertrofia directa en {v['exerciseId']}/{v['taxId']}")
    for m in matrix:
        if m["revisionIndependiente"].strip().lower() not in ("pendiente", "pendiente (no realizada)") and not m["revisionIndependiente"].lower().startswith("pendiente"):
            errs.append(f"matriz: revisión independiente declarada en {m['exerciseId']}/{m['taxId']}")

    # 5. Referencias citadas existen y no hay retractadas
    cited = set()
    for m in matrix:
        for c in ("refsClave", "conclusionProvisional", "notas", "tipoEvidencia", "extrapolacion"):
            cited |= set(REF_RE.findall(m.get(c, "")))
    for v in review:
        cited |= set(REF_RE.findall(v["referenciasRevisadas"]))
    for t in texts.values():
        cited |= set(REF_RE.findall(t))
    for ref in sorted(cited):
        if ref not in byid:
            errs.append(f"referencia citada inexistente en el registro: {ref}")
    for m in matrix:
        for ref in set(REF_RE.findall(m["refsClave"])) & RETRACTED:
            errs.append(f"matriz: referencia retractada citada como clave en {m['exerciseId']}/{m['taxId']}: {ref}")

    # 6. Sin herencia de la barra a las mancuernas
    for m in matrix:
        if m["exerciseId"] == "dumbbell-romanian-deadlift" and m["estadoGlobal"] != "Sin estudios directos localizados":
            errs.append(f"mancuernas: {m['taxId']} no puede heredar evidencia ({m['estadoGlobal']!r})")

    # 7. Cohortes: no contar como independientes
    for a, b in COHORT_PAIRS:
        if a not in byid or b not in byid:
            errs.append(f"cohortes: faltan {a} o {b} en el registro")
            continue
        ca = byid[a].get("cohorteOPublicacionesRelacionadas", "")
        cb = byid[b].get("cohorteOPublicacionesRelacionadas", "")
        if b not in ca or a not in cb:
            errs.append(f"cohortes: {a} y {b} deben declararse como relacionadas en el registro")
    for m in matrix:
        for a, b in COHORT_PAIRS:
            refs = set(REF_RE.findall(m["refsClave"]))
            if a in refs and b in refs and not re.search(r"misma cohorte|mismo ensayo|no independiente|no son dos estudios independientes|reutiliza|comparten|misma medición|mismos datos", m["notas"] + m["conclusionProvisional"] + m["tipoEvidencia"], re.I):
                errs.append(f"cohortes: {a} y {b} citados sin aviso de cohorte compartida en {m['exerciseId']}/{m['taxId']}")

    # 8. Correspondencias
    for c in corr:
        if c["tipoCorrespondencia"] not in CORR_TYPES:
            errs.append(f"correspondencias: tipo no válido en {c['f23StructureId']}: {c['tipoCorrespondencia']!r}")
        if c["tipoCorrespondencia"] == "exact" and not c["justificacion"].strip():
            errs.append(f"correspondencias: «exact» sin justificación en {c['f23StructureId']}")
    ant = [c for c in corr if c["f23StructureId"] == "ANT"]
    if not ant:
        errs.append("correspondencias: falta ANT")
    for c in ant:
        if c["tipoCorrespondencia"] == "exact":
            errs.append("correspondencias: ANT no puede ser «exact»")
    f23_tax = {r["taxId"] for r in matrix}
    if {c["f23StructureId"] for c in corr} != f23_tax:
        errs.append("correspondencias: las estructuras no coinciden con las 23 de la matriz")

    # 9. Sin coeficientes propuestos
    for name, text in texts.items():
        if re.search(r"coeficiente[s]? (propuesto|recomendado|sugerido) *[:=] *\d", text, re.I):
            errs.append(f"{name}: parece proponer un coeficiente")
    # 10. Historial refleja los cambios
    hist = texts.get("P1-F23-HISTORIAL-DE-CAMBIOS.md", "")
    for cid in REQUIRED_CHANGES:
        if f"| {cid} |" not in hist:
            errs.append(f"historial: falta el cambio {cid}")
    for m in matrix:
        for cid in re.findall(r"C-\d\d", m.get("cambioRonda2", "")):
            if f"| {cid} |" not in hist:
                errs.append(f"historial: {cid} usado en la matriz y no registrado")
    return errs


def main(argv):
    root = Path(argv[1]) if len(argv) > 1 else Path(__file__).resolve().parent
    try:
        errs = validate(root)
    except Exception as exc:  # error de ejecución: no es una detección
        print(f"EXCEPCION: {type(exc).__name__}: {exc}")
        return 2
    for e in errs:
        print("ERROR " + e)
    if errs:
        print(f"{len(errs)} error(es)")
        return 1
    print("OK: 3 ejercicios, 69 relaciones, expediente coherente")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
