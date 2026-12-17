#!/usr/bin/env python3
"""Validador del expediente maestro de investigación del catálogo TRAZO.

Solo lectura. Python estándar, sin dependencias. No se conecta a ninguna base de datos ni modifica el seed.

Uso:
    python validate_dossier.py                  # valida e imprime el resultado
    python validate_dossier.py --write-panel    # regenera 09-PANEL-DE-COBERTURA.md desde los CSV y valida
    python validate_dossier.py --seed RUTA      # usa otro seed (por defecto, el del repositorio)
    python validate_dossier.py --base RUTA      # valida otra copia del expediente (pruebas)

Código de salida: 0 sin errores, 1 con errores, 2 si no se puede ejecutar.
"""
import argparse
import collections
import csv
import hashlib
import json
import re
import sys
from pathlib import Path

BASE = Path(__file__).resolve().parent
DEFAULT_SEED = BASE.parents[2] / "src" / "Trazo.Infrastructure" / "Seeds" / "exercise-catalog.json"
F_INV, F_FAM, F_REL, F_SCR, F_SCRA, F_SRC, F_TAX, F_MAP, F_F23, F_REF, F_DISC = (
    "01-INVENTARIO-MAESTRO.csv", "02-ASIGNACION-DE-FAMILIAS.csv", "03-MATRIZ-RELACIONES-MUSCULARES.csv", "04-MATRIZ-CRIBADO-MUSCULAR.csv",
    "04-MATRIZ-CRIBADO-ANATOMICO.csv", "05-REGISTRO-FUENTES.csv", "13-TAXONOMIA-ANATOMICA.csv", "14-CORRESPONDENCIA-ANATOMIA-MOTOR.csv",
    "16-CORRESPONDENCIA-F23.csv", "17-REFERENCIAS-ANATOMICAS.csv", "18-SUBDIVISIONES-DISCUTIDAS.csv")
ALL_CSV = (F_INV, F_FAM, F_REL, F_SCR, F_SCRA, F_SRC, F_TAX, F_MAP, F_F23, F_REF, F_DISC)
PANEL, PLAN, TAXFAM = "09-PANEL-DE-COBERTURA.md", "10-PLAN-DE-INVESTIGACION.md", "02-TAXONOMIA-Y-FAMILIAS.md"
FORBIDDEN = ("cla" + "ude", "anth" + "ropic", "chat" + "gpt", "gem" + "ini", "copi" + "lot")
DOMAINS = {"status_hypertrophy": "hypertrophy", "status_emg": "emg", "status_biomechanics": "biomechanics",
           "status_kinematics_kinetics": "kinematics_kinetics", "status_strength_performance": "strength_performance",
           "status_anatomy_context": "anatomy_physiology"}
NEEDS_STUDY = ("direct_limited", "direct_consistent", "indirect", "contradictory")
CORR_ORDER = {"exact": 0, "aggregate": 1, "partial": 2, "pending_review": 3, "none": 4}
F23_EXERCISES = {"romanian-deadlift", "dumbbell-romanian-deadlift", "good-morning"}
# Las 23 estructuras que usó el expediente F23 (PR #377), fijadas aquí para detectar omisiones.
F23_STRUCTURES = {"ISQ-BFL", "ISQ-BFC", "ISQ-ST", "ISQ-SM", "GLU-MAX", "GLU-MED", "GLU-MIN", "ADD-MAG", "ADD-OTR", "QUA-RF", "QUA-VAS", "GAS", "SOL",
                  "ERE-LUM", "ERE-TOR", "MUL", "CUAD-LUM", "RA", "OBL", "TVA", "LAT", "TRAP", "ANT"}
BOOL_COLS = {F_INV: ("is_active", "is_unilateral", "is_bodyweight"), F_FAM: ("ambiguous",), F_SCR: ("already_declared_in_seed",),
             F_TAX: ("screenable",), F_MAP: ("is_anchor_candidate", "is_primary_mapping"), F_DISC: ("independent_review_required",)}
# Tipos de padre permitidos por tipo de entidad (la raíz es una región sin padre).
PARENT_TYPES = {"muscle": ("region", "group"), "head": ("muscle",), "portion": ("muscle", "head", "portion"), "region": ("muscle", "group"),
                "group": ("region", "group")}
NATURE_OF_TYPE = {"muscle": ("muscle",), "head": ("muscle_head",), "portion": ("recognized_portion", "discussed_subdivision"),
                  "group": ("nomenclature_group", "registration_group")}
EXACT_NATURES = ("muscle", "nomenclature_group")
NEEDS_DISC = ("discussed_subdivision", "measurement_region", "registration_group", "recognized_portion")


def read_csv(base, name):
    with open(base / name, encoding="utf-8", newline="") as f:
        rows = list(csv.reader(f))
    header = rows[0]
    return header, [dict(zip(header, r)) for r in rows[1:]], rows[1:]


def split(v):
    return [x.strip() for x in v.split(";") if x.strip()]


def seed_relations(entries):
    out = {}
    for e in entries:
        for kind, key in (("primary", "primaryMuscles"), ("secondary", "secondaryMuscles")):
            for m in e[key]:
                out[(e["id"], m)] = (kind, e["muscleContributions"].get(m))
    return out


def num(x):
    return float(x) if x not in ("", None) else None


def load(base):
    return {n: read_csv(base, n)[1] for n in ALL_CSV}


def fam_states(inv, fam):
    """Estado de cada familia a partir de los estados de sus ejercicios."""
    fam_of = {r["exercise_id"]: r["family_id"] for r in fam}
    st = collections.defaultdict(set)
    for r in inv:
        st[fam_of.get(r["exercise_id"], "?")].add(r["research_status"])
    out = {}
    for f, s in st.items():
        if s == {"not_started"}:
            out[f] = "not_started"
        elif "in_research" in s:
            out[f] = "in_research"
        elif "provisional_dossier" in s or ("not_started" in s):
            out[f] = "provisional"
        elif s == {"closed"}:
            out[f] = "closed"
        else:
            out[f] = "reviewed"
    return out


def accessory_table(inv, fam):
    fam_of = {r["exercise_id"]: r["family_id"] for r in fam}
    return collections.Counter(fam_of[r["exercise_id"]] for r in inv if r["movement_pattern"] == "Accessory")


def pattern_table(inv, fam):
    fam_of = {r["exercise_id"]: r["family_id"] for r in fam}
    out = collections.defaultdict(collections.Counter)
    for r in inv:
        out[r["movement_pattern"]][fam_of[r["exercise_id"]]] += 1
    return out


def render_panel(base, dic):
    d = load(base)
    inv, fam, rel, scrA, src, tax, mp, refs, disc = (d[n] for n in (F_INV, F_FAM, F_REL, F_SCRA, F_SRC, F_TAX, F_MAP, F_REF, F_DISC))
    fam_of = {r["exercise_id"]: r["family_id"] for r in fam}
    by_fam = collections.defaultdict(list)
    for r in inv:
        by_fam[fam_of.get(r["exercise_id"], "?")].append(r)
    states = fam_states(inv, fam)
    c = collections.Counter
    ex_status = c(r["research_status"] for r in inv)
    active = sum(1 for r in inv if r["is_active"] == "true")
    L = ["# 09 · Panel de cobertura", "",
         "> **Generado automáticamente** por `validate_dossier.py --write-panel` a partir de los CSV. No editar a mano: el validador "
         "regenera este texto y falla si difiere. Los contadores describen el **estado documental** del expediente, no la calidad científica: "
         "un contador alto no indica evidencia sólida y no se muestran porcentajes de cobertura.", "",
         "## Catálogo", "", "| Contador | Valor |", "|---|---|", f"| Ejercicios totales | {len(inv)} |", f"| Activos | {active} |",
         f"| Inactivos | {len(inv) - active} |", f"| Familias con ejercicios | {len(by_fam)} |",
         f"| Familias que reciben ejercicios `Accessory` | {len(accessory_table(inv, fam))} |", "",
         "### Estado de la investigación por ejercicio", "", "| Estado | Ejercicios |", "|---|---|"]
    for k in dic["enums"]["research_status"]:
        L.append(f"| `{k}` | {ex_status.get(k, 0)} |")
    L += ["", "### Ejercicios por familia", "", "| Familia | Nombre | Prioridad inicial | Ejercicios | Activos | Estado de la familia |", "|---|---|---|---|---|---|"]
    for f in sorted(by_fam):
        info = dic["families"].get(f, {})
        n_act = sum(1 for r in by_fam[f] if r["is_active"] == "true")
        L.append(f"| {f} | {info.get('name', '?')} | {info.get('priority', '?')} | {len(by_fam[f])} | {n_act} | `{states[f]}` |")
    screen = [t for t in tax if t["screenable"] == "true"]
    prim = {r["structure_id"]: r["correspondence_type"] for r in mp if r["is_primary_mapping"] == "true"}
    sc = c(r["screening_status"] for r in scrA)
    L += ["", "## Investigación anatómica", "",
          "Taxonomía anatómica de investigación (propuesta, sin validación independiente). No modifica el modelo del producto.", "",
          "| Contador | Valor |", "|---|---|", f"| Estructuras registradas (todas) | {len(tax)} |",
          f"| Estructuras cribables (excluye contenedores regionales) | {len(screen)} |",
          f"| Niveles jerárquicos | {len({t['hierarchy_level'] for t in tax})} (0 a {max(int(t['hierarchy_level']) for t in tax)}) |"]
    for k in dic["enums"]["entity_type"]:
        L.append(f"| Estructuras de tipo `{k}` | {sum(1 for t in tax if t['entity_type'] == k)} |")
    L += ["", "Correspondencia **primaria** con los 20 grupos del motor, entre las estructuras cribables:", "",
          "| Tipo de correspondencia | Estructuras |", "|---|---|"]
    for k in dic["enums"]["correspondence_type"]:
        L.append(f"| `{k}` | {sum(1 for t in screen if prim.get(t['structure_id']) == k)} |")
    L += ["", f"Filas de correspondencia (puede haber varias por estructura): {len(mp)}.", "", "### Cribado anatómico", "",
          "| Contador | Valor |", "|---|---|", f"| Combinaciones ejercicio × estructura cribable | {len(scrA)} |"]
    for k in dic["enums"]["anatomical_screening_status"]:
        L.append(f"| Estado `{k}` | {sc.get(k, 0)} |")
    cand = collections.Counter(r["engine_group"] for r in mp if r["is_anchor_candidate"] == "true")
    seed_rel = [r for r in rel if r["relation_origin"] == "seed"]
    one = sum(1 for r in seed_rel if cand[r["engine_group"]] == 1)
    identified = sc.get("identified_pending_review", 0) + sc.get("screened_relevant", 0)
    reviewed = sum(1 for r in rel if r["review_status"] in ("critically_reviewed", "closed"))
    L += ["", "### Qué cuentan estas cifras", "",
          "Cuatro conceptos distintos que no deben sumarse ni confundirse:", "",
          "| Concepto | Valor |", "|---|---|",
          f"| 1. Relaciones declaradas por el seed (a nivel de grupo del motor) | {len(seed_rel)} |",
          f"| 2. Combinaciones generadas por candidatas de anclaje (`seed_anchor_candidate_pending_review`) | {sc.get('seed_anchor_candidate_pending_review', 0)} |",
          f"| 3. Relaciones anatómicas identificadas mediante investigación (`identified_pending_review` o `screened_relevant`) | {identified} |",
          f"| 4. Relaciones científicamente revisadas (matriz 03 con revisión crítica) | {reviewed} |",
          f"| Relaciones del seed en grupos con una sola candidata de anclaje | {one} |",
          f"| Relaciones del seed en grupos con varias candidatas | {len(seed_rel) - one} |",
          f"| Combinaciones no cribadas (`not_screened`) | {sc.get('not_screened', 0)} |", "",
          "Un grupo del motor puede tener varias estructuras candidatas de anclaje, por lo que las combinaciones del concepto 2 pueden superar a las relaciones del concepto 1. El anclaje solo permite localizar una relación declarada que necesita revisión: no demuestra que todas las candidatas participen en el ejercicio, no es una relación anatómica confirmada y no permite inferir la contribución de ninguna estructura individual.", "",
          ]
    by_g = collections.defaultdict(int)
    for r in seed_rel:
        by_g[r["engine_group"]] += 1
    L += ["### Reconciliación de las relaciones del seed con las combinaciones de candidatas", "",
          "Fórmulas: combinaciones del grupo = relaciones × candidatas; combinaciones adicionales = relaciones × (candidatas − 1); total = relaciones + adicionales. "
          "Las combinaciones son parejas únicas ejercicio-estructura, sin duplicados.", "",
          "| Grupo del motor | Relaciones del seed | Candidatas de anclaje | Combinaciones | Adicionales |", "|---|---|---|---|---|"]
    tot_c = tot_x = 0
    for gname in sorted(by_g):
        n, k = by_g[gname], cand[gname]
        tot_c += n * k
        tot_x += n * (k - 1)
        L.append(f"| {gname} | {n} | {k} | {n * k} | {n * (k - 1)} |")
    multi_rel = sum(by_g[gname] for gname in by_g if cand[gname] > 1)
    L += [f"| **Total** | **{len(seed_rel)}** | | **{tot_c}** | **{tot_x}** |", "",
          f"Las {multi_rel} relaciones de los grupos con varias candidatas producen {multi_rel + tot_x} combinaciones, {tot_x} más que relaciones; "
          f"por eso {len(seed_rel)} + {tot_x} = {tot_c}. Son dos magnitudes distintas: {multi_rel} cuenta relaciones y {tot_x} cuenta combinaciones adicionales.", "",
          "### Naturaleza de las entradas y referencias", "", "| Contador | Valor |", "|---|---|"]
    for k in dic["enums"]["subdivision_nature"]:
        L.append(f"| Entradas de naturaleza `{k}` | {sum(1 for x in tax if x['subdivision_nature'] == k)} |")
    L += [f"| Subdivisiones, regiones y agrupaciones documentadas en el archivo 18 | {len(disc)} |",
          f"| Referencias específicas registradas y verificadas bibliográficamente | {len(refs)} |",
          f"| De ellas, con resumen consultado | {sum(1 for x in refs if x['verification_level'] == 'abstract_read')} |",
          f"| De ellas, comprobadas solo mediante metadatos | {sum(1 for x in refs if x['verification_level'] == 'metadata_only')} |",
          f"| De ellas, estudios de EMG (no evidencia anatómica) | {sum(1 for x in refs if x['reference_kind'] == 'emg_study')} |",
          f"| Referencias leídas a texto completo (el registro solo admite resumen o metadatos) | {sum(1 for x in refs if x['verification_level'] not in ('abstract_read', 'metadata_only'))} |",
          f"| Estructuras sin referencia específica (solo obras generales, edición sin comprobar) | {sum(1 for x in tax if x['reference_check_status'] == 'general_works_edition_unverified')} |", ""]
    pend = sum(1 for r in rel if r["review_status"] not in ("critically_reviewed", "closed"))
    L += ["## Investigación científica", "", "| Contador | Valor |", "|---|---|", f"| Relaciones de la matriz 03 | {len(rel)} |",
          f"| De origen `seed` | {sum(1 for r in rel if r['relation_origin'] == 'seed')} |",
          f"| De origen `new_identification` | {sum(1 for r in rel if r['relation_origin'] != 'seed')} |",
          f"| Pendientes de revisión crítica (`review_status` distinto de `critically_reviewed` o `closed`) | {pend} |",
          f"| Fuentes únicas (`study_id`) | {len({r['study_id'] for r in src})} |",
          f"| Cohortes distintas (`cohort_group_id` no vacío) | {len({r['cohort_group_id'] for r in src if r['cohort_group_id']})} |", "",
          "### Relaciones evaluadas por tipo de evidencia", "", "Cada dominio se evalúa por separado: un estado en un dominio no implica nada en otro.", "",
          "| Dominio | " + " | ".join(f"`{k}`" for k in dic["enums"]["evidence_status"]) + " |", "|---|" + "---|" * len(dic["enums"]["evidence_status"])]
    for col, name in DOMAINS.items():
        cc = c(r[col] for r in rel)
        L.append(f"| {name} | " + " | ".join(str(cc.get(k, 0)) for k in dic["enums"]["evidence_status"]) + " |")
    g = c((r["global_provisional_status"] or "not_evaluated") for r in rel)
    L += ["", "### Conclusión global provisional", "", "| Estado global | Relaciones |", "|---|---|"]
    for k in dic["enums"]["evidence_status"]:
        L.append(f"| `{k}` | {g.get(k, 0)} |")
    L.append(f"| Directas (limitada + consistente) | {g.get('direct_limited', 0) + g.get('direct_consistent', 0)} |")
    fc = c(states.values())
    prov = sorted(f for f, s in states.items() if s == "provisional")
    L += ["", "## Estado de las familias", "", "Cada familia se cuenta una sola vez, en el estado que resulta de sus ejercicios.", "",
          "| Estado | Familias |", "|---|---|",
          f"| Provisionalmente investigadas, con revisión crítica abierta | {fc.get('provisional', 0)} ({', '.join(prov) or '—'}) |",
          f"| Nuevas no iniciadas | {fc.get('not_started', 0)} |", f"| En investigación | {fc.get('in_research', 0)} |",
          f"| Revisadas (revisión crítica completada, sin cerrar) | {fc.get('reviewed', 0)} |", f"| Cerradas | {fc.get('closed', 0)} |", ""]
    return "\n".join(L) + "\n"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--seed", default=str(DEFAULT_SEED))
    ap.add_argument("--base", default=str(BASE))
    ap.add_argument("--write-panel", action="store_true")
    a = ap.parse_args()
    base = Path(a.base)
    errors, warns, oks = [], [], []
    err, ok = errors.append, oks.append
    try:
        dic = json.loads((base / "12-DICCIONARIO-DE-DATOS.json").read_text(encoding="utf-8"))
        snap = json.loads((base / "SNAPSHOT.json").read_text(encoding="utf-8"))
    except Exception as e:  # noqa: BLE001
        print(f"No se puede ejecutar: {e}")
        return 2
    if not Path(a.seed).exists():
        print(f"No se puede ejecutar: no existe el seed en {a.seed}")
        return 2
    raw = Path(a.seed).read_bytes().replace(b"\r\n", b"\n")
    entries = json.loads(raw.decode("utf-8"))
    same = hashlib.sha256(raw).hexdigest() == snap["seed_sha256_lf"]
    if same:
        ok("El seed coincide con el snapshot del expediente (SHA-256 normalizado a LF).")
    else:
        warns.append("El seed ya NO coincide con el snapshot: las constantes del snapshot no se exigen; se comparan con el seed actual. Hay que reconciliar el expediente.")
    enums = dic["enums"]
    groups = dic["engine_groups"]

    data = {}
    for name in ALL_CSV:
        try:
            header, rows, raws = read_csv(base, name)
        except Exception as e:  # noqa: BLE001
            err(f"{name}: no se puede leer ({e})")
            continue
        data[name] = rows
        want = dic["csv_columns"][name]
        if header != want:
            err(f"{name}: columnas distintas al diccionario (faltan {sorted(set(want) - set(header))}, sobran {sorted(set(header) - set(want))}).")
        bad = [i + 2 for i, r in enumerate(raws) if len(r) != len(header)]
        if bad:
            err(f"{name}: filas con número de columnas incorrecto: {bad[:5]}")
    if len(data) < len(ALL_CSV):
        print("\n".join(f"ERROR: {e}" for e in errors))
        return 1
    inv, fam, rel, scr, scrA, src, tax, mp, f23, refs, disc = (data[n] for n in ALL_CSV)
    for fname, cols in BOOL_COLS.items():
        for c in cols:
            badv = sorted({r[c] for r in data[fname] if r[c] not in ("true", "false")})
            if badv:
                err(f"{fname}: valores booleanos inválidos en {c}: {badv} (solo «true» o «false»).")

    # --- inventario y snapshot
    seed_ids = [e["id"] for e in entries]
    inv_ids = [r["exercise_id"] for r in inv]
    if len(set(inv_ids)) != len(inv_ids):
        err(f"{F_INV}: ids duplicados.")
    if set(inv_ids) - set(seed_ids):
        err(f"{F_INV}: ids que no proceden del seed: {sorted(set(inv_ids) - set(seed_ids))}")
    if set(seed_ids) - set(inv_ids):
        err(f"{F_INV}: faltan ejercicios del seed: {sorted(set(seed_ids) - set(inv_ids))}")
    sb = {e["id"]: e for e in entries}
    mism = [r["exercise_id"] for r in inv if r["exercise_id"] in sb and (
        r["is_active"] != str(sb[r["exercise_id"]]["isActive"]).lower() or r["source"] != sb[r["exercise_id"]]["source"]
        or r["name_es"] != sb[r["exercise_id"]]["nameEs"] or r["name_en"] != sb[r["exercise_id"]]["nameEn"]
        or r["movement_pattern"] != sb[r["exercise_id"]]["movementPattern"] or r["seed_version"] != str(sb[r["exercise_id"]]["version"]))]
    if mism:
        err(f"{F_INV}: valores distintos del seed: {mism[:10]}")
    tax_by = {t["structure_id"]: t for t in tax}
    nstruct = len(tax)
    nscr = sum(1 for t in tax if t["screenable"] == "true")
    fam_ids_used = {r["family_id"] for r in fam}
    n0 = len(errors)
    if same:
        checks = (("ejercicios", len(inv), snap["exercises"]), ("activos", sum(r["is_active"] == "true" for r in inv), snap["active"]),
                  ("relaciones del seed", sum(1 for r in rel if r["relation_origin"] == "seed"), snap["relations"]),
                  ("filas de cribado de grupos del motor", len(scr), snap["screening_rows"]), ("grupos del motor", len(groups), snap["engine_groups"]),
                  ("familias", len(fam_ids_used), snap["families"]), ("casos ambiguos", sum(r["ambiguous"] == "true" for r in fam), snap["ambiguous_cases"]),
                  ("estructuras anatómicas", nstruct, snap["anatomical_structures"]), ("estructuras cribables", nscr, snap["anatomical_screenable"]),
                  ("filas de cribado anatómico", len(scrA), snap["anatomical_screening_rows"]))
        for label, got, want in checks:
            if got != want:
                err(f"Conteo de {label}: {got}, esperado {want}.")
        inactive = sorted(r["exercise_id"] for r in inv if r["is_active"] != "true")
        if inactive != ["standing-calf-raise"]:
            err(f"Inactivos inesperados: {inactive}")
    if len(errors) == n0:
        ok(f"Inventario: {len(inv)} ejercicios únicos del seed; activos/inactivos coinciden; conteos del snapshot correctos.")

    # --- relaciones
    n0 = len(errors)
    pairs = [(r["exercise_id"], r["anatomical_structure_id"], r["engine_group"]) for r in rel]
    if len(set(pairs)) != len(pairs):
        err(f"{F_REL}: tripletas ejercicio-estructura-grupo duplicadas.")
    if len({r["relation_id"] for r in rel}) != len(rel):
        err(f"{F_REL}: relation_id duplicados.")
    sr = seed_relations(entries)
    seed_rows = {(r["exercise_id"], r["engine_group"]): r for r in rel if r["relation_origin"] == "seed"}
    if set(seed_rows) != set(sr):
        err(f"{F_REL}: las relaciones de origen seed no coinciden con el seed (faltan {len(set(sr) - set(seed_rows))}, sobran {len(set(seed_rows) - set(sr))}).")
    for k, r in seed_rows.items():
        if k in sr and (r["seed_primary_or_secondary"] != sr[k][0] or num(r["seed_contribution"]) != sr[k][1]):
            err(f"{F_REL}: {k} no coincide con el seed (tipo/contribución).")
    known_studies = {x["study_id"] for x in src}
    for r in rel:
        sid, res = r["anatomical_structure_id"], r["anatomical_resolution"]
        if sid and sid not in tax_by:
            err(f"{F_REL}: {r['relation_id']} usa una estructura inexistente {sid}.")
        elif sid and tax_by[sid]["screenable"] != "true":
            err(f"{F_REL}: {r['relation_id']} usa un contenedor regional ({sid}).")
        if (res == "structure") != bool(sid):
            err(f"{F_REL}: {r['relation_id']} tiene resolución {res} incoherente con anatomical_structure_id.")
        if r["relation_origin"] == "new_identification" and not sid:
            err(f"{F_REL}: {r['relation_id']} es una identificación nueva sin estructura anatómica.")
        evald = [c for c in DOMAINS if r[c] != "not_evaluated"]
        if not evald and r["global_provisional_status"] not in ("", "not_evaluated"):
            err(f"{F_REL}: {r['relation_id']} tiene conclusión global sin ningún dominio evaluado.")
        if evald and not r["global_provisional_status"]:
            err(f"{F_REL}: {r['relation_id']} tiene dominios evaluados sin conclusión global provisional.")
        types = set(split(r["evidence_types"]))
        for c in evald:
            if DOMAINS[c] not in types:
                err(f"{F_REL}: {r['relation_id']} evalúa {c} pero no lo declara en evidence_types.")
        if any(r[c] in NEEDS_STUDY for c in DOMAINS) and not r["study_ids"].strip():
            err(f"{F_REL}: {r['relation_id']} tiene un dominio con evidencia sin ninguna fuente.")
        for s in split(r["study_ids"]):
            if s not in known_studies:
                err(f"{F_REL}: {r['relation_id']} cita {s}, inexistente en el registro de fuentes.")
        for t in types:
            if t not in enums["evidence_types"]:
                err(f"{F_REL}: tipo de evidencia desconocido «{t}» en {r['relation_id']}.")
    st_of = {r["exercise_id"]: r["research_status"] for r in inv}
    for r in rel:
        if st_of.get(r["exercise_id"]) == "not_started" and any(r[c] != "not_evaluated" for c in DOMAINS):
            err(f"{F_REL}: {r['relation_id']} tiene evidencia evaluada en un ejercicio no iniciado.")
    if len(errors) == n0:
        ok(f"Relaciones: {len(rel)} filas; las del seed coinciden con el seed; sin duplicados; estados por dominio coherentes.")

    # --- cribado de los grupos del motor
    n0 = len(errors)
    spairs = [(r["exercise_id"], r["engine_group"]) for r in scr]
    expected = {(e, m) for e in seed_ids for m in groups}
    if len(set(spairs)) != len(spairs):
        err(f"{F_SCR}: combinaciones repetidas.")
    if set(spairs) != expected or len(spairs) != len(seed_ids) * len(groups):
        err(f"{F_SCR}: no contiene exactamente {len(seed_ids)} × {len(groups)} combinaciones.")
    rel_by_id = {r["relation_id"]: r for r in rel}
    for r in scr:
        k = (r["exercise_id"], r["engine_group"])
        declared = k in sr
        if r["already_declared_in_seed"] != str(declared).lower():
            err(f"{F_SCR}: {k} mal marcada en already_declared_in_seed.")
        if declared and r["screening_status"] == "not_screened":
            err(f"{F_SCR}: {k} está declarada en el seed y figura como not_screened.")
        if not declared and r["screening_status"] == "declared_pending_review":
            err(f"{F_SCR}: {k} no está en el seed y figura como declared_pending_review.")
        tgt = seed_rows.get(k)
        if r["linked_relation_id"]:
            if not tgt or tgt["relation_id"] != r["linked_relation_id"]:
                err(f"{F_SCR}: {k} enlaza con {r['linked_relation_id']}, que no es su relación en la matriz 03.")
        elif tgt:
            err(f"{F_SCR}: {k} tiene relación en la matriz 03 y no la enlaza.")
        if r["screening_status"] == "screened_not_relevant" and not r["rationale"].strip():
            err(f"{F_SCR}: {k} marcada no pertinente sin justificación.")
    if len(errors) == n0:
        ok(f"Cribado de grupos del motor: {len(spairs)} = {len(seed_ids)} × {len(groups)}, sin repeticiones; declaradas marcadas correctamente.")

    # --- taxonomía anatómica y correspondencia
    n0 = len(errors)
    tids = [t["structure_id"] for t in tax]
    if len(set(tids)) != len(tids):
        err(f"{F_TAX}: structure_id duplicados.")
    for t in tax:
        p = t["parent_id"]
        if p and p not in tax_by:
            err(f"{F_TAX}: {t['structure_id']} tiene un padre inexistente ({p}).")
        if not p and t["entity_type"] != "region":
            err(f"{F_TAX}: la raíz {t['structure_id']} debe ser de tipo region.")
        if (t["screenable"] == "true") != bool(p):
            err(f"{F_TAX}: {t['structure_id']} tiene screenable incoherente con su posición en la jerarquía.")
        if t["entity_type"] not in enums["entity_type"]:
            err(f"{F_TAX}: tipo de entidad fuera del diccionario en {t['structure_id']}.")
        if t["validation_status"] not in enums["anatomical_validation_status"]:
            err(f"{F_TAX}: validation_status fuera del diccionario en {t['structure_id']}.")
        if p and t["entity_type"] in PARENT_TYPES and p in tax_by and tax_by[p]["entity_type"] not in PARENT_TYPES[t["entity_type"]]:
            err(f"{F_TAX}: {t['structure_id']} ({t['entity_type']}) no puede colgar de {p} ({tax_by[p]['entity_type']}); padres permitidos: {PARENT_TYPES[t['entity_type']]}.")
        if not p and t["entity_type"] in ("head", "portion", "muscle"):
            err(f"{F_TAX}: {t['structure_id']} ({t['entity_type']}) debe tener un padre válido.")
        for fld, key in (("subdivision_nature", "subdivision_nature"), ("justification_level", "justification_level"),
                         ("reference_check_status", "reference_check_status")):
            if t[fld] not in enums[key]:
                err(f"{F_TAX}: {fld} fuera del diccionario en {t['structure_id']}.")
        if t["entity_type"] in NATURE_OF_TYPE and t["subdivision_nature"] not in NATURE_OF_TYPE[t["entity_type"]]:
            err(f"{F_TAX}: {t['structure_id']} es de tipo {t['entity_type']} pero su naturaleza es {t['subdivision_nature']}.")
        if t["entity_type"] == "region" and t["subdivision_nature"] != ("measurement_region" if p else "container"):
            err(f"{F_TAX}: la región {t['structure_id']} debe ser contenedor (raíz) o región de medición.")
        for rid_ in split(t["specific_reference_ids"]):
            if rid_ not in {x["reference_id"] for x in refs}:
                err(f"{F_TAX}: {t['structure_id']} cita {rid_}, inexistente en {F_REF}.")
        for fld in ("name_en", "name_es", "granularity_rationale", "reference_sources"):
            if not t[fld].strip():
                err(f"{F_TAX}: {t['structure_id']} sin {fld}.")
    for t in tax:
        seen, cur, lvl, cyc = set(), t["structure_id"], 0, False
        while cur in tax_by:
            if cur in seen:
                err(f"{F_TAX}: ciclo en la jerarquía que pasa por {cur}.")
                cyc = True
                break
            seen.add(cur)
            cur = tax_by[cur]["parent_id"]
            if cur:
                lvl += 1
            else:
                break
        if not cyc and str(lvl) != t["hierarchy_level"]:
            err(f"{F_TAX}: {t['structure_id']} tiene hierarchy_level {t['hierarchy_level']}, calculado {lvl}.")
    mp_by = collections.defaultdict(list)
    for r in mp:
        mp_by[r["structure_id"]].append(r)
        if r["structure_id"] not in tax_by:
            err(f"{F_MAP}: estructura inexistente {r['structure_id']}.")
        if r["correspondence_type"] not in enums["correspondence_type"]:
            err(f"{F_MAP}: tipo de correspondencia fuera del diccionario en {r['structure_id']}.")
        elif r["correspondence_type"] == "none":
            if r["engine_group"]:
                err(f"{F_MAP}: {r['structure_id']} es «none» pero indica un grupo del motor.")
        elif r["engine_group"] not in groups:
            err(f"{F_MAP}: {r['structure_id']} corresponde a un grupo del motor inexistente («{r['engine_group']}»).")
        if r["is_anchor_candidate"] == "true" and r["correspondence_type"] not in ("exact", "pending_review"):
            err(f"{F_MAP}: candidata de anclaje con tipo {r['correspondence_type']} en {r['structure_id']}.")
        tr = tax_by.get(r["structure_id"])
        if r["correspondence_type"] == "exact" and tr:
            if r["is_anchor_candidate"] != "true" or tr["subdivision_nature"] not in EXACT_NATURES:
                err(f"{F_MAP}: correspondencia exact incompatible con la estructura {r['structure_id']} "
                    f"(debe ser un músculo o una agrupación con denominación establecida y candidata de anclaje).")
        if r["correspondence_type"] == "aggregate" and tr:
            cur, ok_parent = tr["parent_id"], False
            while cur in tax_by:
                if any(x["structure_id"] == cur and x["engine_group"] == r["engine_group"] and x["correspondence_type"] == "exact" for x in mp):
                    ok_parent = True
                    break
                cur = tax_by[cur]["parent_id"]
            if not ok_parent:
                err(f"{F_MAP}: {r['structure_id']} es aggregate de {r['engine_group']} sin un ascendiente exact del mismo grupo.")
    if len({(r["structure_id"], r["engine_group"]) for r in mp}) != len(mp):
        err(f"{F_MAP}: filas duplicadas estructura-grupo.")
    for sid in tids:
        rows = mp_by.get(sid, [])
        if not rows:
            err(f"{F_MAP}: la estructura {sid} no tiene fila de correspondencia (use «none»).")
            continue
        prim = [r for r in rows if r["is_primary_mapping"] == "true"]
        if len(prim) != 1:
            err(f"{F_MAP}: {sid} debe tener exactamente una correspondencia primaria.")
        elif prim[0]["correspondence_type"] in CORR_ORDER and CORR_ORDER[prim[0]["correspondence_type"]] != min(
                CORR_ORDER.get(r["correspondence_type"], 9) for r in rows):
            err(f"{F_MAP}: la correspondencia primaria de {sid} no es la más fuerte.")
    anchors = collections.defaultdict(list)
    for r in mp:
        if r["is_anchor_candidate"] == "true":
            anchors[r["engine_group"]].append(r["structure_id"])
    for g in groups:
        if not anchors.get(g):
            err(f"{F_MAP}: el grupo del motor {g} no tiene ninguna candidata de anclaje.")
    prim_type = {(r["structure_id"], r["engine_group"]): r["correspondence_type"] for r in mp}
    for r in rel:
        cands = sorted(anchors.get(r["engine_group"], []))
        if r["relation_origin"] == "seed":
            if sorted(split(r["anchor_candidate_structure_ids"])) != cands:
                err(f"{F_REL}: {r['relation_id']} tiene candidatas de anclaje distintas de las de la correspondencia ({cands}).")
            want_sid = cands[0] if len(cands) == 1 and prim_type.get((cands[0], r["engine_group"])) == "exact" else ""
            if r["anatomical_structure_id"] != want_sid:
                err(f"{F_REL}: {r['relation_id']} asigna la estructura «{r['anatomical_structure_id']}» sin justificarla por las correspondencias (se esperaba «{want_sid}»).")
    if len(errors) == n0:
        ok(f"Taxonomía anatómica: {nstruct} estructuras únicas, padres existentes, sin ciclos; correspondencias válidas con los {len(groups)} grupos del motor.")

    # --- cribado anatómico
    n0 = len(errors)
    sa = [(r["exercise_id"], r["structure_id"]) for r in scrA]
    scrbl = {t["structure_id"] for t in tax if t["screenable"] == "true"}
    if len(set(sa)) != len(sa) or set(sa) != {(e, s) for e in seed_ids for s in scrbl}:
        err(f"{F_SCRA}: no contiene exactamente {len(seed_ids)} × {len(scrbl)} combinaciones únicas.")
    exp_via = collections.defaultdict(set)
    for (e, g) in sr:
        for s in anchors.get(g, []):
            exp_via[(e, s)].add(g)
    for r in scrA:
        k = (r["exercise_id"], r["structure_id"])
        if r["screening_status"] not in enums["anatomical_screening_status"]:
            err(f"{F_SCRA}: estado fuera del diccionario en {k}.")
        if r["relevance_assessment"] not in enums["relevance_assessment"] or r["review_status"] not in enums["review_status"]:
            err(f"{F_SCRA}: valor fuera del diccionario en {k}.")
        if set(split(r["declared_via_engine_group"])) != exp_via.get(k, set()):
            err(f"{F_SCRA}: {k} tiene declared_via_engine_group distinto del esperado por el seed y las candidatas de anclaje.")
        if exp_via.get(k) and r["screening_status"] == "not_screened":
            err(f"{F_SCRA}: {k} está declarada por el seed y figura not_screened.")
        if r["screening_status"] == "not_screened" and r["linked_relation_id"]:
            err(f"{F_SCRA}: {k} está not_screened pero enlaza una relación.")
        if r["screening_status"] == "seed_anchor_candidate_pending_review" and not exp_via.get(k):
            err(f"{F_SCRA}: {k} figura como candidata de anclaje del seed pero ningún grupo declarado la ancla.")
        if r["screening_status"] == "identified_pending_review" and not (rel_by_id.get(r["linked_relation_id"]) or {}).get("relation_origin") == "new_identification":
            err(f"{F_SCRA}: {k} figura como identificada pero no enlaza con una relación new_identification.")
        if r["screening_status"] in ("seed_anchor_candidate_pending_review", "identified_pending_review", "screened_relevant"):
            lr = rel_by_id.get(r["linked_relation_id"])
            if not lr:
                err(f"{F_SCRA}: {k} necesita una relación enlazada existente.")
            elif lr["exercise_id"] != k[0] or (lr["anatomical_structure_id"] and lr["anatomical_structure_id"] != k[1]):
                err(f"{F_SCRA}: {k} enlaza con una relación de otro ejercicio o estructura.")
        if r["screening_status"] in ("screened_not_relevant", "insufficient_information") and not r["rationale"].strip():
            err(f"{F_SCRA}: {k} con estado {r['screening_status']} sin justificación.")
    # reconstrucción de las combinaciones generadas por candidatas de anclaje: una por relación del seed y candidata
    gen = [(r["exercise_id"], s) for r in rel if r["relation_origin"] == "seed" for s in split(r["anchor_candidate_structure_ids"])]
    got_anchor = [(r["exercise_id"], r["structure_id"]) for r in scrA if r["screening_status"] == "seed_anchor_candidate_pending_review"]
    if len(gen) != len(set(gen)):
        err("Combinaciones generadas por candidatas de anclaje duplicadas (una misma pareja ejercicio-estructura sale de dos relaciones).")
    if set(gen) != set(got_anchor) or len(got_anchor) != len(set(got_anchor)):
        err(f"{F_SCRA}: las combinaciones seed_anchor_candidate_pending_review ({len(got_anchor)}) no coinciden con las reconstruidas desde la matriz 03 ({len(gen)}).")
    if same and len(got_anchor) != snap["anchor_combinations"]:
        err(f"Combinaciones de candidatas de anclaje: {len(got_anchor)}, esperado {snap['anchor_combinations']}.")
    linked = {r["linked_relation_id"] for r in scrA if r["linked_relation_id"]}
    for r in rel:
        if r["relation_origin"] == "new_identification" and r["relation_id"] not in linked:
            err(f"{F_REL}: la relación nueva {r['relation_id']} no está vinculada desde el cribado anatómico.")
    if len(errors) == n0:
        ok(f"Cribado anatómico: {len(sa)} = {len(seed_ids)} × {len(scrbl)} combinaciones, sin repeticiones; coherente con el seed y las candidatas de anclaje.")

    # --- referencias anatómicas y subdivisiones discutidas
    n0 = len(errors)
    ref_ids = [r["reference_id"] for r in refs]
    if len(set(ref_ids)) != len(ref_ids):
        err(f"{F_REF}: reference_id duplicados.")
    for r in refs:
        for fld in ("reference_kind", "verification_level"):
            if r[fld] not in enums[fld]:
                err(f"{F_REF}: {fld} fuera del diccionario en {r['reference_id']}.")
        if not (r["doi"] or r["pmid"]):
            err(f"{F_REF}: {r['reference_id']} no tiene DOI ni PMID para verificarla.")
        if r["verification_level"] == "metadata_only" and "no se ha le" not in r["what_it_does_not_support"].lower():
            err(f"{F_REF}: {r['reference_id']} es solo de metadatos y debe indicar que no se ha leído.")
        for s in split(r["linked_structure_ids"]):
            if s not in tax_by:
                err(f"{F_REF}: {r['reference_id']} enlaza con una estructura inexistente: {s}.")
    kind_of = {r["reference_id"]: r["reference_kind"] for r in refs}
    lvl_of = {r["reference_id"]: r["verification_level"] for r in refs}
    for t in tax:
        ids_ = split(t["specific_reference_ids"])
        an = [x for x in ids_ if kind_of.get(x) != "emg_study"]
        if ids_:
            want_st = ("specific_reference_emg_only" if not an else
                       "specific_reference_abstract_checked" if any(lvl_of.get(x) == "abstract_read" for x in an) else "specific_reference_metadata_only")
        elif t["subdivision_nature"] in ("container", "registration_group") or t["justification_level"] == "dossier_convention":
            want_st = "not_applicable"
        else:
            want_st = "general_works_edition_unverified"
        if t["reference_check_status"] != want_st:
            err(f"{F_TAX}: {t['structure_id']} tiene reference_check_status {t['reference_check_status']}, esperado {want_st}.")
    disc_by = {r["structure_id"]: r for r in disc}
    if len(disc_by) != len(disc):
        err(f"{F_DISC}: estructuras repetidas.")
    for t in tax:
        if t["subdivision_nature"] in NEEDS_DISC and t["structure_id"] not in disc_by:
            err(f"{F_DISC}: falta la entrada de {t['structure_id']} (naturaleza {t['subdivision_nature']}).")
    for r in disc:
        t = tax_by.get(r["structure_id"])
        if not t:
            err(f"{F_DISC}: estructura inexistente {r['structure_id']}.")
            continue
        if r["subdivision_nature"] != t["subdivision_nature"] or r["entity_type"] != t["entity_type"]:
            err(f"{F_DISC}: {r['structure_id']} no coincide con la taxonomía (naturaleza o tipo).")
        for fld in ("anatomical_evidence", "measurement_region_evidence", "remaining_uncertainty", "pending_decision"):
            if not r[fld].strip():
                err(f"{F_DISC}: {r['structure_id']} sin {fld}.")
        if split(r["reference_ids"]) != split(t["specific_reference_ids"]):
            err(f"{F_DISC}: {r['structure_id']} cita referencias distintas de las de la taxonomía.")
        if r["independent_review_required"] != "true":
            err(f"{F_DISC}: {r['structure_id']} debe exigir revisión independiente.")
    if len(errors) == n0:
        ok(f"Referencias anatómicas ({len(refs)}) y subdivisiones discutidas ({len(disc)}): coherentes con la taxonomía; estado de comprobación calculado.")

    # --- familias
    n0 = len(errors)
    fam_ids = [r["exercise_id"] for r in fam]
    if len(set(fam_ids)) != len(fam_ids):
        err(f"{F_FAM}: ejercicios con más de una familia principal.")
    if set(fam_ids) != set(seed_ids):
        err(f"{F_FAM}: no cubre exactamente los ejercicios del seed.")
    if fam_ids_used - set(dic["families"]):
        err(f"{F_FAM}: familias fuera del diccionario: {sorted(fam_ids_used - set(dic['families']))}")
    if set(dic["families"]) - fam_ids_used:
        err(f"Familias del diccionario sin ningún ejercicio: {sorted(set(dic['families']) - fam_ids_used)}")
    members = collections.defaultdict(set)
    for r in fam:
        members[r["family_id"]].add(r["exercise_id"])
    for r in fam:
        for fld in ("primary_tags", "secondary_tags"):
            for tg in split(r[fld]):
                if re.fullmatch(r"F\d\d", tg) or tg.startswith(("family:", "boundary:")):
                    err(f"{F_FAM}: {r['exercise_id']} usa una etiqueta que parece familia en {fld}: {tg}.")
        if r["ambiguous"] == "true":
            if not r["alternative_family"] or r["alternative_family"] == r["family_id"] or r["alternative_family"] not in dic["families"]:
                err(f"{F_FAM}: {r['exercise_id']} es ambiguo con alternativa no válida.")
            if not r["variant_care_note"].strip():
                err(f"{F_FAM}: {r['exercise_id']} es ambiguo sin justificación.")
        elif r["alternative_family"]:
            err(f"{F_FAM}: {r['exercise_id']} tiene familia alternativa pero no está marcado ambiguo.")
        if r["reference_exercise"] not in members[r["family_id"]]:
            err(f"{F_FAM}: el ejercicio de referencia de {r['exercise_id']} no pertenece a su familia.")
    fdirs = {p.name.split("-")[0]: p for p in (base / "families").iterdir() if p.is_dir()} if (base / "families").exists() else {}
    for fid in fam_ids_used:
        p = fdirs.get(fid)
        if not p or not (p / "INVENTARIO.md").exists():
            err(f"families/: falta la carpeta o el INVENTARIO.md de la familia {fid}.")
            continue
        txt = (p / "INVENTARIO.md").read_text(encoding="utf-8")
        for ex in members[fid]:
            if f"`{ex}`" not in txt:
                err(f"families/{p.name}/INVENTARIO.md: no lista {ex}.")
    if len(errors) == n0:
        ok(f"Familias: {len(fam_ids)} ejercicios, una familia principal cada uno ({len(fam_ids_used)} familias); alternativas de los casos ambiguos conservadas.")

    # --- distribución Accessory y patrones: documento frente a CSV
    n0 = len(errors)
    txt02 = (base / TAXFAM).read_text(encoding="utf-8")
    acc = accessory_table(inv, fam)
    doc_acc = {}
    if "### Descomposición de `Accessory`" in txt02:
        sect = txt02.split("### Descomposición de `Accessory`")[1].split("\n## ")[0]
        for line in sect.splitlines():
            mm = re.match(r"\| (F\d\d) \| .* \| (\d+) \|$", line)
            if mm:
                doc_acc[mm.group(1)] = int(mm.group(2))
    if doc_acc != dict(acc):
        err(f"{TAXFAM}: la tabla de Accessory ({len(doc_acc)} familias) no coincide con los datos ({len(acc)} familias).")
    if f"{sum(acc.values())} ejercicios `Accessory` se reparten en {len(acc)} familias" not in txt02:
        err(f"{TAXFAM}: falta o es incorrecta la frase de resumen de Accessory ({sum(acc.values())} ejercicios en {len(acc)} familias).")
    pt = pattern_table(inv, fam)
    for line in txt02.splitlines():
        mm = re.match(r"\| (\w+) \| (\d+) \| (F\d\d \(\d+\).*) \|$", line)
        if mm and mm.group(1) in pt:
            got = {x.split(" (")[0]: int(x.split(" (")[1].rstrip(")")) for x in mm.group(3).split(", ")}
            if got != dict(pt[mm.group(1)]) or int(mm.group(2)) != sum(pt[mm.group(1)].values()):
                err(f"{TAXFAM}: la fila del patrón {mm.group(1)} no coincide con los datos.")
    if len(errors) == n0:
        ok(f"Accessory: {sum(acc.values())} ejercicios en {len(acc)} familias; tablas del documento idénticas a los datos.")

    # --- F23 provisional
    n0 = len(errors)
    stx = collections.defaultdict(set)
    for r in inv:
        stx[r["research_status"]].add(r["exercise_id"])
    prov = stx.get("provisional_dossier", set()) | stx.get("critical_review_completed", set()) | stx.get("closed", set())
    if prov != F23_EXERCISES:
        err(f"F23: los ejercicios con investigación existente son {sorted(prov)}, se esperaba solo {sorted(F23_EXERCISES)}.")
    if {r["family_id"] for r in fam if r["exercise_id"] in F23_EXERCISES} != {"F23"}:
        err("F23: sus tres ejercicios deben estar en la familia F23.")
    f23dir = fdirs.get("F23")
    if f23dir and "#377" not in (f23dir / "INVENTARIO.md").read_text(encoding="utf-8"):
        err("F23: su inventario debe referenciar la PR #377.")
    plan = (base / PLAN).read_text(encoding="utf-8")
    seq = plan.split("## Orden propuesto")[1].split("\n## ")[0] if "## Orden propuesto" in plan else ""
    table_lines = [ln for ln in seq.splitlines() if ln.startswith("| P")]
    if not table_lines or any(re.search(r"\bF23\b", ln) for ln in table_lines):
        err("F23: no debe figurar entre las familias nuevas pendientes del orden propuesto en el plan.")
    states = fam_states(inv, fam)
    n_new = sum(1 for s in states.values() if s == "not_started")
    wrong = sorted({int(x) for x in re.findall(r"(\d+) familias nuevas", plan)} - {n_new})
    if wrong:
        err(f"{PLAN}: indica {wrong} familias nuevas, pero los estados de los ejercicios dan {n_new}.")
    if f"{n_new} familias nuevas" not in plan:
        err(f"{PLAN}: debe indicar «{n_new} familias nuevas» pendientes (F23 excluida).")
    if sum(1 for s in states.values() if s == "provisional") != 1 or states.get("F23") != "provisional":
        err("F23: debe ser la única familia en estado provisional.")
    f23_ids = [r["f23_structure_id"] for r in f23]
    dup = sorted(k for k, v in collections.Counter(f23_ids).items() if v > 1)
    if dup:
        err(f"{F_F23}: estructuras de F23 duplicadas: {dup}.")
    if set(f23_ids) - F23_STRUCTURES:
        err(f"{F_F23}: estructuras que no son de F23: {sorted(set(f23_ids) - F23_STRUCTURES)}.")
    if F23_STRUCTURES - set(f23_ids):
        err(f"{F_F23}: faltan estructuras de F23 por asignar: {sorted(F23_STRUCTURES - set(f23_ids))}.")
    for r in f23:
        if r["mapping_type"] not in enums["f23_mapping_type"]:
            err(f"{F_F23}: tipo de correspondencia inexistente «{r['mapping_type']}» en {r['f23_structure_id']}.")
        if r["new_structure_id"] not in tax_by:
            err(f"{F_F23}: {r['f23_structure_id']} se asigna a una estructura inexistente ({r['new_structure_id']}).")
        elif tax_by[r["new_structure_id"]]["screenable"] != "true":
            err(f"{F_F23}: {r['f23_structure_id']} se asigna a un contenedor regional.")
        if "no se importan" not in r["note"].lower() and r["mapping_type"] == "exact":
            err(f"{F_F23}: la nota de {r['f23_structure_id']} debe aclarar que la asignación no importa resultados ni es evidencia.")
    if any(c.startswith(("status_", "evidence", "study", "confidence")) for c in dic["csv_columns"][F_F23]):
        err(f"{F_F23}: la correspondencia de F23 no puede contener columnas de evidencia.")
    if len(errors) == n0:
        ok("F23: investigación provisional existente (PR #377), fuera del recuento de familias nuevas; sus 23 estructuras tienen correspondencia explícita.")

    # --- lista de revisión humana: identificadores R-01 a R-22, una vez cada uno, 18 en el bloque A y 4 en el bloque B
    n0 = len(errors)
    rv = (base / "19-REVISION-HUMANA-PENDIENTE.md").read_text(encoding="utf-8")
    if "## Bloque B" not in rv:
        err("19-REVISION-HUMANA-PENDIENTE.md: falta el bloque B.")
    else:
        ra, rb = rv.split("## Bloque B", 1)
        ids_a, ids_b = re.findall(r"^\| (R-\d\d) \|", ra, re.M), re.findall(r"^\| (R-\d\d) \|", rb, re.M)
        if sorted(ids_a + ids_b) != [f"R-{i:02d}" for i in range(1, 23)] or len(ids_a) != 18 or len(ids_b) != 4:
            err(f"19-REVISION-HUMANA-PENDIENTE.md: deben existir R-01 a R-22 una sola vez (18 en el bloque A y 4 en el B); hay {len(ids_a)} y {len(ids_b)}.")
    if len(errors) == n0:
        ok("Lista de revisión humana: R-01 a R-22 una sola vez (18 científicas y profesionales, 4 técnicas y editoriales).")

    # --- fuentes
    sid = [r["study_id"] for r in src]
    if len(set(sid)) != len(sid):
        err(f"{F_SRC}: study_id duplicados.")
    for r in src:
        for e in split(r["linked_exercise_ids"]):
            if e not in sb:
                err(f"{F_SRC}: {r['study_id']} enlaza con un ejercicio inexistente: {e}.")
        for g in split(r["linked_engine_groups"]):
            if g not in groups:
                err(f"{F_SRC}: {r['study_id']} enlaza con un grupo del motor inexistente: {g}.")
        for s in split(r["linked_structure_ids"]):
            if s not in tax_by:
                err(f"{F_SRC}: {r['study_id']} enlaza con una estructura anatómica inexistente: {s}.")
        for fld in ("reading_level", "full_text_availability", "verification_status"):
            if r[fld] not in enums[fld]:
                err(f"{F_SRC}: {r['study_id']} tiene un valor fuera del diccionario en {fld}.")

    # --- valores del diccionario en el resto de columnas
    n0 = len(errors)
    enum_map = {F_INV: ["source", "research_status", "movement_pattern", "is_active"], F_FAM: ["role_in_family", "ambiguous"],
                F_REL: ["relation_origin", "anatomical_resolution", "seed_primary_or_secondary", "engine_screening_status", "global_provisional_status",
                        "functional_role", "variant_applicability", "confidence", "review_status"] + list(DOMAINS),
                F_SCR: ["screening_status", "relevance_assessment", "review_status", "already_declared_in_seed"]}
    alias = {"engine_screening_status": "screening_status", "global_provisional_status": "evidence_status"}
    alias.update({c: "evidence_status" for c in DOMAINS})
    for fname, cols in enum_map.items():
        for r in data[fname]:
            for c in cols:
                if r[c] == "" and c == "global_provisional_status":
                    continue
                if r[c] not in enums[alias.get(c, c)]:
                    err(f"{fname}: valor «{r[c]}» fuera del diccionario en {c}.")
                    break
    if len(errors) == n0:
        ok("Todos los valores enumerados pertenecen al diccionario de datos.")

    # --- panel
    want = render_panel(base, dic)
    if a.write_panel:
        (base / PANEL).write_text(want, encoding="utf-8", newline="\n")
        ok(f"{PANEL} regenerado desde los CSV.")
    else:
        got = (base / PANEL).read_text(encoding="utf-8") if (base / PANEL).exists() else ""
        if got != want:
            err(f"{PANEL}: no coincide con los contadores regenerados desde los CSV (ejecute --write-panel).")
        else:
            ok(f"{PANEL}: los contadores se regeneran idénticos desde los CSV.")

    # --- enlaces rotos y menciones prohibidas
    n0 = len(errors)
    link_re = re.compile(r"\]\(([^)#\s]+)(?:#[^)]*)?\)")
    for p in sorted(base.rglob("*")):
        if not p.is_file() or p.suffix not in (".md", ".csv", ".json", ".py"):
            continue
        txt = p.read_text(encoding="utf-8")
        low = txt.lower()
        if p.name != "validate_dossier.py":
            for w in FORBIDDEN:
                if w in low:
                    err(f"{p.relative_to(base)}: contiene una mención no permitida en documentos del proyecto.")
        if p.suffix == ".md":
            for mm in link_re.findall(txt):
                if not mm.startswith(("http://", "https://", "mailto:")) and not (p.parent / mm).exists():
                    err(f"{p.relative_to(base)}: enlace roto a {mm}")
    if len(errors) == n0:
        ok("Enlaces relativos de los .md resueltos; sin menciones no permitidas.")

    print("VALIDACIÓN DEL EXPEDIENTE MAESTRO DEL CATÁLOGO")
    print(f"Seed: {a.seed}")
    for mm in oks:
        print(f"  OK     {mm}")
    for mm in warns:
        print(f"  AVISO  {mm}")
    for mm in errors[:60]:
        print(f"  ERROR  {mm}")
    if len(errors) > 60:
        print(f"  ... y {len(errors) - 60} errores más")
    print(f"Resultado: {'CORRECTO' if not errors else 'CON ERRORES'} ({len(oks)} comprobaciones superadas, {len(warns)} avisos, {len(errors)} errores)")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
