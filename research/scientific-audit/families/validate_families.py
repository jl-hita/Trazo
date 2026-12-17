# -*- coding: utf-8 -*-
"""Validador documental de los dossiers de familias (F22 en adelante).

Comprueba integridad formal y coherencia interna; no valida la ciencia ni sustituye
una revisión independiente. Uso: python validate_families.py [--familia F22]
"""
import csv, os, re, sys, collections

HERE = os.path.dirname(os.path.abspath(__file__))
F23 = os.path.join(HERE, "..", "f23-independent-review")
TAX_SUPERIOR = {
    "F01": ["PEC-MAYOR", "PEC-CLAV", "PEC-ESTCOS", "DEL-ANT", "TRI", "TRI-LARGA", "TRI-LAT", "TRI-MED", "SER"],
    "F03": ["PEC-MAYOR", "PEC-CLAV", "PEC-ESTCOS", "PEC-COST", "DEL-ANT", "TRI", "TRI-LARGA", "TRI-LAT", "TRI-MED"],
    "F05": ["DEL-ANT", "DEL-LAT", "DEL-POST", "TRI", "TRI-LARGA", "TRI-LAT", "TRI-MED", "TRAP-SUP"],
    "F07": ["DEL-ANT", "DEL-LAT", "DEL-POST", "TRAP-SUP"],
    "F09": ["DEL-POST", "TRAP-SUP", "TRAP-MED", "TRAP-INF", "ROMB", "MR-INF"],
}
TAX = ["ISQ-BFL", "ISQ-BFC", "ISQ-ST", "ISQ-SM", "GLU-MAX", "GLU-MED", "GLU-MIN", "ADD-MAG", "ADD-OTR", "QUA-RF", "QUA-VAS", "GAS", "SOL", "ERE-LUM", "ERE-TOR", "MUL", "CUAD-LUM", "RA", "OBL", "TVA", "LAT", "TRAP", "ANT"]
STATES = {"Evidencia directa consistente", "Evidencia directa limitada", "Evidencia biomecánica/modelizada específica", "Evidencia indirecta", "Evidencia insuficiente", "Resultados contradictorios o dependientes de la técnica", "Sin estudios directos localizados"}
CLOSE = {"1": "A", "2": "B", "3": "B", "4": "C", "5": "C"}
COLS = ["familia", "exerciseId", "taxId", "musculo", "estadoGlobal", "estadoBiomecanica", "estadoEMG", "estadoHipertrofia", "tiposDeEvidencia", "referencias", "resultadoPrincipal", "aplicabilidad", "limitaciones", "justificacion", "escenarioCierre", "confianza", "estadoCierre", "revisionIndependiente"]
FORBIDDEN = re.compile(r"claude|anthropic|chatgpt|\bgpt\b|inteligencia artificial|co-authored-by", re.I)


def read(path):
    with open(path, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f, delimiter=";"))


def refs_known():
    ids = {}
    for r in read(os.path.join(F23, "sources", "REGISTRO-FUENTES-CIENTIFICAS.csv")):
        ids[r["refId"]] = ("F23", r["doi"].lower(), r["pmid"])
    for r in read(os.path.join(HERE, "REGISTRO-REFERENCIAS-NUEVAS-FAMILIAS.csv")):
        ids[r["refId"]] = ("nuevo", r["doi"].lower(), r["pmid"])
    return ids


def check_new_register(errs):
    rows = read(os.path.join(HERE, "REGISTRO-REFERENCIAS-NUEVAS-FAMILIAS.csv"))
    f23 = read(os.path.join(F23, "sources", "REGISTRO-FUENTES-CIENTIFICAS.csv"))
    f23_ids = {r["refId"] for r in f23}
    f23_pmid = {r["pmid"] for r in f23 if r["pmid"]}
    f23_doi = {r["doi"].lower() for r in f23 if r["doi"]}
    seen_id, seen_pm, seen_doi = set(), set(), set()
    for r in rows:
        i = r["refId"]
        if not re.fullmatch(r"REF-\d{4}", i): errs.append(f"refId mal formado: {i}")
        if i in seen_id or i in f23_ids: errs.append(f"refId duplicado: {i}")
        seen_id.add(i)
        if r["pmid"]:
            if not re.fullmatch(r"\d{1,9}", r["pmid"]): errs.append(f"PMID mal formado {i}")
            if r["pmid"] in seen_pm or r["pmid"] in f23_pmid: errs.append(f"PMID repetido con otro refId: {i} {r['pmid']}")
            seen_pm.add(r["pmid"])
        if r["doi"]:
            if not re.fullmatch(r"10\.\d{4,9}/\S+", r["doi"]): errs.append(f"DOI mal formado {i}")
            d = r["doi"].lower()
            if d in seen_doi or d in f23_doi: errs.append(f"DOI repetido con otro refId: {i}")
            seen_doi.add(d)
        if not (r["doi"] or r["pmid"]): errs.append(f"{i} sin DOI ni PMID")
        for c in ("autores", "anio", "titulo", "revista", "tipoEstudio", "resultadosVerificadosEnResumen", "limitaciones", "accesoContenido"):
            if not r[c].strip(): errs.append(f"{i}: columna vacía {c}")
        if re.search(r"retract", r["titulo"], re.I): errs.append(f"{i}: posible retractación")
    return len(rows)


def muscles_for(fam):
    return TAX_SUPERIOR.get(fam, TAX)


def taxonomy_ids():
    return {r["taxId"] for r in read(os.path.join(F23, "methodology", "TAXONOMIA-MUSCULAR-PROPUESTA.csv"))}


def check_family(fam, errs):
    for t in (muscles_for(fam) if fam in TAX_SUPERIOR else []):
        if t not in taxonomy_ids(): errs.append(f"{fam}: taxId {t} no está en la taxonomía propuesta")
    d = os.path.join(HERE, fam)
    rows = read(os.path.join(d, f"{fam}-MATRIZ-RELACIONES.csv"))
    ids = refs_known()
    if rows and list(rows[0].keys()) != COLS: errs.append(f"{fam}: cabecera de la matriz distinta de la esperada")
    exs = sorted({r["exerciseId"] for r in rows})
    seen = set()
    for r in rows:
        k = (r["exerciseId"], r["taxId"])
        if k in seen: errs.append(f"{fam}: relación duplicada {k}")
        seen.add(k)
        if r["taxId"] not in muscles_for(fam): errs.append(f"{fam}: taxId desconocido o fuera del conjunto de la familia {r['taxId']}")
        if r["estadoGlobal"] not in STATES: errs.append(f"{fam}: estado no válido {k}: {r['estadoGlobal']}")
        if r["escenarioCierre"] not in CLOSE: errs.append(f"{fam}: escenario no válido {k}")
        elif CLOSE[r["escenarioCierre"]] != r["estadoCierre"]: errs.append(f"{fam}: A/B/C incoherente con el escenario {k}")
        if r["revisionIndependiente"].startswith("Pendiente") is False: errs.append(f"{fam}: revisión independiente declarada sin existir {k}")
        refs = [x.strip() for x in r["referencias"].split(";") if x.strip()]
        for x in refs:
            if x not in ids: errs.append(f"{fam}: referencia inexistente {x} en {k}")
        if len(set(refs)) != len(refs): errs.append(f"{fam}: referencia repetida en {k}")
        if r["estadoGlobal"] == "Sin estudios directos localizados":
            if refs: errs.append(f"{fam}: «sin estudios» con referencias {k}")
            if r["escenarioCierre"] != "4": errs.append(f"{fam}: «sin estudios» fuera de escenario 4 {k}")
        elif not refs: errs.append(f"{fam}: relación con evidencia sin referencias {k}")
        if r["estadoGlobal"] in ("Evidencia directa consistente",) and r["escenarioCierre"] != "1": errs.append(f"{fam}: consistente fuera del escenario 1 {k}")
        if r["estadoCierre"] == "A" and r["estadoGlobal"] != "Evidencia directa consistente": errs.append(f"{fam}: A sin evidencia directa consistente {k}")
        if r["estadoGlobal"] == "Evidencia indirecta" and r["estadoCierre"] != "C": errs.append(f"{fam}: indirecta clasificada por encima de C {k}")
        for c in COLS:
            if c == "referencias" and r["estadoGlobal"] == "Sin estudios directos localizados": continue
            if not str(r[c]).strip(): errs.append(f"{fam}: vacío {c} en {k}")
    for e in exs:
        got = {r["taxId"] for r in rows if r["exerciseId"] == e}
        if got != set(muscles_for(fam)): errs.append(f"{fam}: {e} no cubre los {len(muscles_for(fam))} músculos de la familia")
    rev = read(os.path.join(d, f"{fam}-REVISION-RELACIONES.csv"))
    if len(rev) != len(rows): errs.append(f"{fam}: revisión y matriz con distinto número de filas")
    if [(r["exerciseId"], r["taxId"], r["estadoCierre"]) for r in rev] != [(r["exerciseId"], r["taxId"], r["estadoCierre"]) for r in rows]: errs.append(f"{fam}: revisión incoherente con la matriz")
    cnt = collections.Counter(r["estadoCierre"] for r in rows)
    informe = os.path.join(d, f"{fam}-INFORME-CIERRE.md")
    if not os.path.exists(informe): errs.append(f"{fam}: falta el informe de cierre")
    else:
        t = open(informe, encoding="utf-8").read()
        m = re.search(r"RESUMEN-CIFRAS: ejercicios=(\d+) relaciones=(\d+) A=(\d+) B=(\d+) C=(\d+)", t)
        if not m: errs.append(f"{fam}: el informe no lleva la línea RESUMEN-CIFRAS")
        else:
            got = tuple(int(x) for x in m.groups())
            want = (len(exs), len(rows), cnt["A"], cnt["B"], cnt["C"])
            if got != want: errs.append(f"{fam}: cifras del informe {got} distintas de la matriz {want}")
    for fn in os.listdir(d):
        p = os.path.join(d, fn)
        if os.path.isfile(p) and FORBIDDEN.search(open(p, encoding="utf-8-sig").read()): errs.append(f"{fam}: término prohibido en {fn}")
    return len(exs), len(rows), cnt


def main(argv):
    errs = []
    n = check_new_register(errs)
    fams = [a for a in argv if a.startswith("F")] or sorted(x for x in os.listdir(HERE) if re.fullmatch(r"F\d+", x) and os.path.isdir(os.path.join(HERE, x)))
    if "--familia" in argv: fams = [argv[argv.index("--familia") + 1]]
    print(f"Referencias nuevas: {n}")
    for f in fams:
        e, r, c = check_family(f, errs)
        print(f"{f}: {e} ejercicios, {r} relaciones, A={c['A']} B={c['B']} C={c['C']}")
    for x in errs: print("ERROR:", x)
    print("RESULTADO:", "OK" if not errs else f"{len(errs)} errores")
    return 1 if errs else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
