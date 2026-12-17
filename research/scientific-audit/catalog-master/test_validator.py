#!/usr/bin/env python3
"""Pruebas del validador del expediente maestro.

Comprueba que validate_dossier.py:
  1. aprueba el expediente real (caso correcto), y
  2. falla con exactamente el código de salida 1 y un mensaje identificable cuando se altera a propósito una copia, y
  3. distingue un error de validación (código 1) de un error de ejecución (cualquier otro código o excepción).

Las alteraciones se hacen siempre sobre copias temporales; nunca se modifica ningún archivo real del expediente.
Solo Python estándar. Código de salida: 0 si todas las pruebas se cumplen, 1 si alguna falla.

Uso:
    python test_validator.py
"""
import csv
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

BASE = Path(__file__).resolve().parent
VALIDATOR = BASE / "validate_dossier.py"
SEED = BASE.parents[2] / "src" / "Trazo.Infrastructure" / "Seeds" / "exercise-catalog.json"


def edit_csv(path, fn):
    with open(path, encoding="utf-8", newline="") as f:
        rows = list(csv.reader(f))
    header, body = rows[0], rows[1:]
    fn(header, body)
    with open(path, "w", encoding="utf-8", newline="") as f:
        csv.writer(f, lineterminator="\n").writerows([header] + body)


def set_cell(name, key_col, key, col, value, key2=None):
    """Cambia una celda de la fila cuyo key_col == key (y, si se indica, key2 = (columna, valor))."""
    def fn(header, body):
        ki, ci = header.index(key_col), header.index(col)
        for r in body:
            if r[ki] == key and (key2 is None or r[header.index(key2[0])] == key2[1]):
                r[ci] = value
                return
        raise KeyError(f"{name}: no hay fila con {key_col}={key}")
    return lambda b: edit_csv(b / name, fn)


def duplicate_row(name, index):
    return lambda b: edit_csv(b / name, lambda h, body: body.append(list(body[index])))


def remove_row(name, key_col, key):
    def fn(header, body):
        ki = header.index(key_col)
        body[:] = [r for r in body if r[ki] != key]
    return lambda b: edit_csv(b / name, fn)


def sub_text(name, old, new):
    def fn(b):
        p = b / name
        txt = p.read_text(encoding="utf-8")
        if old not in txt:
            raise KeyError(f"{name}: no contiene {old!r}")
        p.write_text(txt.replace(old, new, 1), encoding="utf-8", newline="\n")
    return fn


def plan_with_f23(b):
    p = b / "10-PLAN-DE-INVESTIGACION.md"
    txt = re.sub(r"(\| P1 \| )", r"\1F23 Bisagras (3), ", p.read_text(encoding="utf-8"), count=1)
    p.write_text(txt, encoding="utf-8", newline="\n")


def modify_row_values(name, key_col, key, col, fn_value, key2=None):
    def fn(header, body):
        ki, ci = header.index(key_col), header.index(col)
        for r in body:
            if r[ki] == key and (key2 is None or r[header.index(key2[0])] == key2[1]):
                r[ci] = fn_value(r[ci])
                return
        raise KeyError(f"{name}: no hay fila con {key_col}={key}")
    return lambda b: edit_csv(b / name, fn)


TAX, MAP, F23, SCRA, REL, FAM, INV, DISC = ("13-TAXONOMIA-ANATOMICA.csv", "14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv", "16-CORRESPONDENCIA-F23.csv",
                                           "04-MATRIZ-CRIBADO-ANATOMICO.csv", "03-MATRIZ-RELACIONES-MUSCULARES.csv", "02-ASIGNACION-DE-FAMILIAS.csv",
                                           "01-INVENTARIO-MAESTRO.csv", "18-SUBDIVISIONES-DISCUTIDAS.csv")

# (descripción, alteración, texto que debe aparecer en la salida)
NEGATIVE = [
    ("E1  tipo de correspondencia de F23 inexistente", set_cell(F23, "f23_structure_id", "ISQ-ST", "mapping_type", "inventado"), "tipo de correspondencia inexistente"),
    ("E1  estructura de F23 duplicada", duplicate_row(F23, 3), "estructuras de F23 duplicadas"),
    ("E1  estructura de F23 omitida", remove_row(F23, "f23_structure_id", "TVA"), "faltan estructuras de F23"),
    ("E1  estructura de F23 asignada a un identificador inexistente", set_cell(F23, "f23_structure_id", "SOL", "new_structure_id", "AN-NO-EXISTE"), "estructura inexistente"),
    ("E2  booleano inválido en la taxonomía", set_cell(TAX, "structure_id", "AN-DELT", "screenable", "True"), "booleanos inválidos"),
    ("E2  booleano vacío en la correspondencia", set_cell(MAP, "structure_id", "AN-DELT", "is_primary_mapping", ""), "booleanos inválidos"),
    ("E3  candidata de anclaje no justificada", set_cell(MAP, "structure_id", "AN-VL", "is_anchor_candidate", "true", key2=("engine_group", "Quadriceps")), "candidata de anclaje con tipo"),
    ("E3  relación del seed asignada a una estructura no anclada", set_cell(REL, "relation_id", "REL-barbell-curl-Biceps", "anatomical_structure_id", "AN-LAT"), "sin justificarla por las correspondencias"),
    ("E3  candidatas de anclaje de una relación alteradas", set_cell(REL, "relation_id", "REL-barbell-curl-Biceps", "anchor_candidate_structure_ids", "AN-BIC;AN-LAT"), "candidatas de anclaje distintas"),
    ("E3  cribado anatómico marcado sin anclaje", set_cell(SCRA, "exercise_id", "barbell-curl", "screening_status", "seed_anchor_candidate_pending_review", key2=("structure_id", "AN-VL")), "ningún grupo declarado la ancla"),
    ("E4  correspondencia exact incompatible con la estructura (porción)", set_cell(MAP, "structure_id", "AN-DELT-ANT", "correspondence_type", "exact", key2=("engine_group", "Deltoids")), "correspondencia exact incompatible"),
    ("E4  correspondencia exact para una agrupación de registro (HipFlexors)", set_cell(MAP, "structure_id", "AN-HIPFLEX", "correspondence_type", "exact", key2=("engine_group", "HipFlexors")), "correspondencia exact incompatible"),
    ("E4  porción anatómica sin padre válido", set_cell(TAX, "structure_id", "AN-TRAP-UP", "parent_id", "AN-NO-EXISTE"), "padre inexistente"),
    ("E4  porción anatómica sin padre", set_cell(TAX, "structure_id", "AN-TRAP-UP", "parent_id", ""), "debe tener un padre válido"),
    ("E4  porción colgando de una región", set_cell(TAX, "structure_id", "AN-TRAP-UP", "parent_id", "AN-R-ARM"), "no puede colgar"),
    ("E4  nivel jerárquico incorrecto", set_cell(TAX, "structure_id", "AN-SSP", "hierarchy_level", "5"), "hierarchy_level"),
    ("E4  ciclo en la jerarquía", set_cell(TAX, "structure_id", "AN-DELT", "parent_id", "AN-DELT-ANT"), "ciclo en la jerarquía"),
    ("E4  naturaleza incoherente con el tipo (región presentada como porción)", set_cell(TAX, "structure_id", "AN-RA-UP", "entity_type", "portion"), "su naturaleza es measurement_region"),
    ("E4  subdivisión discutida sin ficha documentada", remove_row(DISC, "structure_id", "AN-VM-OBL"), "falta la entrada de AN-VM-OBL"),
    ("Mapa  grupo del motor inexistente", set_cell(MAP, "structure_id", "AN-PEC-MAJ-CLAV", "engine_group", "Foo"), "grupo del motor inexistente"),
    ("Mapa  tipo de correspondencia fuera del diccionario", set_cell(MAP, "structure_id", "AN-SOL", "correspondence_type", "casi"), "fuera del diccionario"),
    ("Cribado anatómico  fila duplicada", duplicate_row(SCRA, 10), "Conteo de filas de cribado anatómico"),
    ("Familias  ejercicio con dos familias principales", duplicate_row(FAM, 5), "más de una familia principal"),
    ("Familias  tabla de Accessory alterada", sub_text("02-TAXONOMIA-Y-FAMILIAS.md", "| F26 | Curl femoral y flexión de rodilla | 7 |", "| F26 | Curl femoral y flexión de rodilla | 6 |"), "tabla de Accessory"),
    ("F23  figura entre las familias nuevas del plan", plan_with_f23, "no debe figurar entre las familias nuevas"),
    ("F23  otro ejercicio con investigación provisional", set_cell(INV, "exercise_id", "band-lat-pulldown", "research_status", "provisional_dossier"), "investigación existente"),
    ("Relaciones  evidencia en un dominio sin fuente", set_cell(REL, "relation_id", "REL-ab-wheel-rollout-Abdominals", "status_emg", "direct_limited"), "no lo declara en evidence_types"),
    ("Anclas  combinación de candidata desaparecida del cribado anatómico", set_cell(SCRA, "exercise_id", "barbell-curl", "screening_status", "not_screened", key2=("structure_id", "AN-BIC")), "no coinciden con las reconstruidas"),
    ("Anclas  candidata duplicada en una relación", set_cell(REL, "relation_id", "REL-barbell-curl-Biceps", "anchor_candidate_structure_ids", "AN-BIC;AN-BIC"), "duplicadas"),
    ("Anclas  recuento de combinaciones del snapshot alterado", sub_text("SNAPSHOT.json", '"anchor_combinations": 522', '"anchor_combinations": 521'), "Combinaciones de candidatas de anclaje"),
    ("Plan  recuento de familias nuevas incoherente con los estados", sub_text("10-PLAN-DE-INVESTIGACION.md", "38 familias nuevas", "37 familias nuevas"), "familias nuevas"),
    ("Panel  contador alterado a mano", sub_text("09-PANEL-DE-COBERTURA.md", "| UpperBack | 53 | 2 | 106 | 53 |", "| UpperBack | 53 | 2 | 106 | 59 |"), "no coincide con los contadores"),
    ("F23  estado de un ejercicio de F23 devuelto a no iniciado", set_cell(INV, "exercise_id", "good-morning", "research_status", "not_started"), "investigación existente"),
    ("Revisión humana  identificador repetido en la lista de cuestiones", sub_text("19-REVISION-HUMANA-PENDIENTE.md", "| R-14 |", "| R-15 |"), "R-01 a R-22 una sola vez"),
    ("Inventario  ejercicio del seed ausente", remove_row(INV, "exercise_id", "band-pull-apart"), "faltan ejercicios del seed"),
]


def run(base, seed=SEED):
    r = subprocess.run([sys.executable, "-I", str(VALIDATOR), "--base", str(base), "--seed", str(seed)], capture_output=True, text=True, encoding="utf-8")
    return r.returncode, r.stdout + r.stderr


def snapshot(base):
    """Huella de todos los archivos reales del expediente, para comprobar que las pruebas no los alteran."""
    import hashlib
    return {str(p.relative_to(base)): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(base.rglob("*")) if p.is_file() and "__pycache__" not in p.parts}


def classify(code, out):
    """0 = válido; 1 = error de validación esperado; cualquier otro resultado o excepción = error inesperado de ejecución."""
    if "Traceback" in out:
        return "inesperado"
    return {0: "valido", 1: "validacion"}.get(code, "inesperado")


def main():
    if not SEED.exists():
        print(f"No se puede ejecutar: no existe el seed en {SEED}")
        return 2
    before = snapshot(BASE)
    failures, total = [], 0
    code, out = run(BASE)
    total += 1
    ok = code == 0 and classify(code, out) == "valido"
    print(f"[{'OK ' if ok else 'FALLA'}] Caso correcto: el expediente real pasa (código {code}, se exige 0).")
    if not ok:
        failures.append("caso correcto")
        print(out)
    # Un error de ejecución (seed inexistente) debe distinguirse de un error de validación: código 2, no 1.
    total += 1
    code, out = run(BASE, seed=BASE / "no-existe.json")
    good = code == 2 and classify(code, out) == "inesperado"
    print(f"[{'OK ' if good else 'FALLA'}] Error de ejecución (seed inexistente): código {code}, se exige 2 y se clasifica como inesperado, no como fallo de validación.")
    if not good:
        failures.append("distinción de errores de ejecución")
    for desc, mutate, expected in NEGATIVE:
        total += 1
        tmp = Path(tempfile.mkdtemp(prefix="dossier-test-"))
        try:
            copy = tmp / "copia"
            shutil.copytree(BASE, copy, ignore=shutil.ignore_patterns("__pycache__"))
            try:
                mutate(copy)
            except KeyError as e:
                print(f"[FALLA] {desc}: no se pudo preparar la alteración ({e}).")
                failures.append(desc)
                continue
            code, out = run(copy)
            kind = classify(code, out)
            found = expected.lower() in out.lower()
            good = code == 1 and kind == "validacion" and found
            first = next((ln.strip() for ln in out.splitlines() if "ERROR" in ln and expected.lower() in ln.lower()), "")
            why = "" if good else ("; ERROR INESPERADO DE EJECUCIÓN" if kind == "inesperado" else "; mensaje esperado NO detectado" if code == 1 else "; se exige código 1")
            print(f"[{'OK ' if good else 'FALLA'}] {desc}: código {code} (se exige 1); mensaje esperado «{expected}»" + (f"; detectado: {first[:100]}" if good else why))
            if not good:
                failures.append(desc)
        finally:
            shutil.rmtree(tmp, ignore_errors=True)
    total += 1
    unchanged = snapshot(BASE) == before
    print(f"[{'OK ' if unchanged else 'FALLA'}] Los archivos reales del expediente no se han modificado durante las pruebas.")
    if not unchanged:
        failures.append("archivos reales modificados")
    print(f"Resultado: {total - len(failures)} de {total} pruebas correctas.")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
