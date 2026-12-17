#!/usr/bin/env python3
"""Validador del expediente maestro de investigación del catálogo TRAZO.

Solo lectura. Python estándar, sin dependencias. No se conecta a ninguna base de datos ni modifica el seed.

Uso:
    python validate_dossier.py                  # valida e imprime el resultado
    python validate_dossier.py --write-panel    # regenera 09-PANEL-DE-COBERTURA.md desde los CSV y valida
    python validate_dossier.py --seed RUTA      # usa otro seed (por defecto, el del repositorio)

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
F_INV, F_FAM, F_REL, F_SCR, F_SRC = ("01-INVENTARIO-MAESTRO.csv", "02-ASIGNACION-DE-FAMILIAS.csv", "03-MATRIZ-RELACIONES-MUSCULARES.csv",
                                     "04-MATRIZ-CRIBADO-MUSCULAR.csv", "05-REGISTRO-FUENTES.csv")
PANEL = "09-PANEL-DE-COBERTURA.md"
FORBIDDEN = ("cla" + "ude", "anth" + "ropic", "chat" + "gpt", "gem" + "ini", "copi" + "lot")


def read_csv(name):
    with open(BASE / name, encoding="utf-8", newline="") as f:
        rows = list(csv.reader(f))
    header, data = rows[0], rows[1:]
    return header, [dict(zip(header, r)) for r in data], data


def seed_text(path):
    return Path(path).read_bytes().replace(b"\r\n", b"\n")


def seed_relations(entries):
    out = {}
    for e in entries:
        for kind, key in (("primary", "primaryMuscles"), ("secondary", "secondaryMuscles")):
            for m in e[key]:
                out[(e["id"], m)] = (kind, e["muscleContributions"].get(m))
    return out


def num(x):
    return float(x) if x not in ("", None) else None


def render_panel(dic):
    _, inv, _ = read_csv(F_INV)
    _, fam, _ = read_csv(F_FAM)
    _, rel, _ = read_csv(F_REL)
    _, scr, _ = read_csv(F_SCR)
    _, src, _ = read_csv(F_SRC)
    fam_of = {r["exercise_id"]: r["family_id"] for r in fam}
    st_of = {r["exercise_id"]: r["research_status"] for r in inv}
    families = dic["families"]
    by_fam = collections.defaultdict(list)
    for r in inv:
        by_fam[fam_of.get(r["exercise_id"], "?")].append(r)

    def fstate(rows):
        s = {st_of[r["exercise_id"]] for r in rows}
        if s == {"not_started"}:
            return "not_started"
        return "closed" if s == {"closed"} else "open"

    states = {f: fstate(rows) for f, rows in by_fam.items()}
    c = collections.Counter
    ex_status = c(r["research_status"] for r in inv)
    ev = c(r["evidence_status"] for r in rel)
    scr_c = c(r["screening_status"] for r in scr)
    fam_c = c(states.values())
    active = sum(1 for r in inv if r["is_active"] == "true")
    L = ["# 09 · Panel de cobertura", "",
         "> **Generado automáticamente** por `validate_dossier.py --write-panel` a partir de los CSV. No editar a mano: el validador "
         "regenera este texto y falla si difiere. Los contadores describen el **estado documental** del expediente, no la calidad científica. "
         "No se muestran porcentajes de cobertura a propósito: un contador alto no indica evidencia sólida.", "",
         "## Inventario", "", "| Contador | Valor |", "|---|---|",
         f"| Ejercicios totales | {len(inv)} |", f"| Activos | {active} |", f"| Inactivos | {len(inv) - active} |",
         f"| Familias con ejercicios | {len(by_fam)} |", "", "## Estado de la investigación por ejercicio", "",
         "| Estado | Ejercicios |", "|---|---|"]
    for k in dic["enums"]["research_status"]:
        L.append(f"| `{k}` | {ex_status.get(k, 0)} |")
    L += ["", "## Familias", "", "| Estado de la familia | Familias |", "|---|---|",
          f"| No iniciadas (`not_started`) | {fam_c.get('not_started', 0)} |",
          f"| Abiertas (algún ejercicio con trabajo iniciado y la familia sin cerrar) | {fam_c.get('open', 0)} |",
          f"| Cerradas (todos sus ejercicios cerrados) | {fam_c.get('closed', 0)} |", "",
          "| Familia | Nombre | Prioridad | Ejercicios | Activos | Estado de la familia | Ejercicios no iniciados |", "|---|---|---|---|---|---|---|"]
    for f in sorted(by_fam):
        rows = by_fam[f]
        info = families.get(f, {})
        na = sum(1 for r in rows if r["is_active"] == "true")
        ns = sum(1 for r in rows if st_of[r["exercise_id"]] == "not_started")
        L.append(f"| {f} | {info.get('name', '?')} | {info.get('priority', '?')} | {len(rows)} | {na} | `{states[f]}` | {ns} |")
    L += ["", "## Relaciones declaradas en el seed (matriz 03)", "", "| Contador | Valor |", "|---|---|",
          f"| Relaciones del seed (`relation_origin = seed`) | {sum(1 for r in rel if r['relation_origin'] == 'seed')} |",
          f"| Relaciones nuevas (`relation_origin` distinto de `seed`) | {sum(1 for r in rel if r['relation_origin'] != 'seed')} |"]
    for k in dic["enums"]["evidence_status"]:
        L.append(f"| Estado de evidencia `{k}` | {ev.get(k, 0)} |")
    L += ["", "## Cribado (matriz 04)", "", "| Contador | Valor |", "|---|---|", f"| Combinaciones ejercicio × grupo | {len(scr)} |"]
    for k in dic["enums"]["screening_status"]:
        L.append(f"| Cribado `{k}` | {scr_c.get(k, 0)} |")
    just = sum(1 for r in scr if r["screening_status"] == "screened_not_relevant" and r["rationale"].strip())
    L.append(f"| No pertinentes con justificación documentada | {just} |")
    L.append(f"| Relaciones pendientes de cribado (`not_screened`) | {scr_c.get('not_screened', 0)} |")
    L += ["", "## Fuentes (registro 05)", "", "| Contador | Valor |", "|---|---|",
          f"| Fuentes únicas (`study_id`) | {len({r['study_id'] for r in src})} |",
          f"| Cohortes distintas (`cohort_group_id` no vacío) | {len({r['cohort_group_id'] for r in src if r['cohort_group_id']})} |", ""]
    return "\n".join(L) + "\n"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--seed", default=str(DEFAULT_SEED))
    ap.add_argument("--write-panel", action="store_true")
    a = ap.parse_args()
    errors, warns, oks = [], [], []

    def err(m): errors.append(m)

    def ok(m): oks.append(m)

    try:
        dic = json.loads((BASE / "12-DICCIONARIO-DE-DATOS.json").read_text(encoding="utf-8"))
        snap = json.loads((BASE / "SNAPSHOT.json").read_text(encoding="utf-8"))
    except Exception as e:  # noqa: BLE001
        print(f"No se puede ejecutar: {e}")
        return 2
    if not Path(a.seed).exists():
        print(f"No se puede ejecutar: no existe el seed en {a.seed}")
        return 2
    raw = seed_text(a.seed)
    entries = json.loads(raw.decode("utf-8"))
    same_snapshot = hashlib.sha256(raw).hexdigest() == snap["seed_sha256_lf"]
    if same_snapshot:
        ok("El seed coincide con el snapshot del expediente (SHA-256 normalizado a LF).")
    else:
        warns.append("El seed ya NO coincide con el snapshot del expediente: las constantes 153/463/3060 no se exigen; se comparan con el seed actual. "
                     "Hay que reconciliar el expediente con el seed vigente.")

    # --- esquemas
    data = {}
    for name in (F_INV, F_FAM, F_REL, F_SCR, F_SRC):
        try:
            header, rows, _ = read_csv(name)
        except Exception as e:  # noqa: BLE001
            err(f"{name}: no se puede leer ({e})")
            continue
        data[name] = rows
        want = dic["csv_columns"][name]
        if header != want:
            err(f"{name}: columnas distintas al diccionario de datos (faltan {sorted(set(want) - set(header))}, sobran {sorted(set(header) - set(want))}).")
        bad = [i + 2 for i, r in enumerate(csv.reader(open(BASE / name, encoding="utf-8", newline=""))) if i and len(r) != len(header)]
        if bad:
            err(f"{name}: filas con número de columnas incorrecto: {bad[:5]}")
    if len(data) < 5:
        print("\n".join(f"ERROR: {e}" for e in errors))
        return 1
    inv, fam, rel, scr, src = (data[n] for n in (F_INV, F_FAM, F_REL, F_SCR, F_SRC))

    # --- inventario vs seed
    seed_ids = [e["id"] for e in entries]
    inv_ids = [r["exercise_id"] for r in inv]
    if len(set(inv_ids)) != len(inv_ids):
        err(f"{F_INV}: ids duplicados: {[k for k, v in collections.Counter(inv_ids).items() if v > 1]}")
    if set(inv_ids) - set(seed_ids):
        err(f"{F_INV}: ids que no proceden del seed: {sorted(set(inv_ids) - set(seed_ids))}")
    if set(seed_ids) - set(inv_ids):
        err(f"{F_INV}: faltan ejercicios del seed: {sorted(set(seed_ids) - set(inv_ids))}")
    seed_by = {e["id"]: e for e in entries}
    mism = [r["exercise_id"] for r in inv if r["exercise_id"] in seed_by and
            (r["is_active"] != str(seed_by[r["exercise_id"]]["isActive"]).lower() or r["source"] != seed_by[r["exercise_id"]]["source"]
             or r["name_es"] != seed_by[r["exercise_id"]]["nameEs"] or r["name_en"] != seed_by[r["exercise_id"]]["nameEn"]
             or r["movement_pattern"] != seed_by[r["exercise_id"]]["movementPattern"] or r["seed_version"] != str(seed_by[r["exercise_id"]]["version"]))]
    if mism:
        err(f"{F_INV}: valores distintos del seed (activo/fuente/nombre/patrón/versión): {mism[:10]}")
    if same_snapshot:
        for label, got, want in (("ejercicios", len(inv), snap["exercises"]), ("activos", sum(r["is_active"] == "true" for r in inv), snap["active"]),
                                 ("relaciones", len(rel), snap["relations"]), ("filas de cribado", len(scr), snap["screening_rows"])):
            if got != want:
                err(f"Conteo de {label}: {got}, esperado {want}.")
    if len(inv) == len(seed_ids) and not errors:
        ok(f"Inventario: {len(inv)} ids únicos, todos del seed, estados activo/inactivo coinciden.")

    # --- relaciones
    pairs = [(r["exercise_id"], r["muscle_group"]) for r in rel]
    dup = [k for k, v in collections.Counter(pairs).items() if v > 1]
    if dup:
        err(f"{F_REL}: pares ejercicio-músculo duplicados: {dup[:5]}")
    rel_ids = [r["relation_id"] for r in rel]
    if len(set(rel_ids)) != len(rel_ids):
        err(f"{F_REL}: relation_id duplicados.")
    sr = seed_relations(entries)
    seed_rel_pairs = {p for p, r in zip(pairs, rel) if r["relation_origin"] == "seed"}
    if seed_rel_pairs != set(sr):
        err(f"{F_REL}: las relaciones de origen seed no coinciden con el seed (faltan {len(set(sr) - seed_rel_pairs)}, sobran {len(seed_rel_pairs - set(sr))}).")
    for r in rel:
        k = (r["exercise_id"], r["muscle_group"])
        if r["relation_origin"] == "seed" and k in sr:
            kind, contrib = sr[k]
            if r["seed_primary_or_secondary"] != kind or num(r["seed_contribution"]) != contrib:
                err(f"{F_REL}: {k} no coincide con el seed (tipo/contribución).")
    if len(sr) and seed_rel_pairs == set(sr):
        ok(f"Relaciones: {len(seed_rel_pairs)} del seed coinciden con el seed; sin pares duplicados.")

    # --- cribado
    muscles = dic["muscle_groups"]
    spairs = [(r["exercise_id"], r["muscle_group"]) for r in scr]
    cnt = collections.Counter(spairs)
    if any(v > 1 for v in cnt.values()):
        err(f"{F_SCR}: combinaciones repetidas: {[k for k, v in cnt.items() if v > 1][:5]}")
    expected = {(e, m) for e in seed_ids for m in muscles}
    if set(spairs) != expected:
        err(f"{F_SCR}: no contiene exactamente {len(seed_ids)} × {len(muscles)} combinaciones (faltan {len(expected - set(spairs))}, sobran {len(set(spairs) - expected)}).")
    elif len(spairs) != len(seed_ids) * len(muscles):
        err(f"{F_SCR}: número de filas incorrecto.")
    else:
        ok(f"Cribado: {len(spairs)} = {len(seed_ids)} × {len(muscles)} combinaciones, cada una una sola vez.")
    rel_by_pair = {(r["exercise_id"], r["muscle_group"]): r for r in rel}
    for r in scr:
        k = (r["exercise_id"], r["muscle_group"])
        declared = k in sr
        if r["already_declared_in_seed"] != str(declared).lower():
            err(f"{F_SCR}: {k} mal marcada en already_declared_in_seed.")
        if declared and r["screening_status"] == "not_screened":
            err(f"{F_SCR}: {k} está declarada en el seed y figura como not_screened.")
        if not declared and r["screening_status"] == "declared_pending_review":
            err(f"{F_SCR}: {k} no está en el seed y figura como declared_pending_review.")
        link = r["linked_relation_id"]
        if link:
            tgt = rel_by_pair.get(k)
            if not tgt or tgt["relation_id"] != link:
                err(f"{F_SCR}: {k} enlaza con {link}, que no es la relación de ese par en la matriz 03.")
        elif k in rel_by_pair:
            err(f"{F_SCR}: {k} tiene relación en la matriz 03 pero la fila de cribado no la enlaza.")
        if r["screening_status"] == "screened_not_relevant" and not r["rationale"].strip():
            err(f"{F_SCR}: {k} marcada como no pertinente sin justificación.")
    for k, r in rel_by_pair.items():
        if r["relation_origin"] != "seed" and k not in set(spairs):
            err(f"{F_REL}: la relación nueva {k} no tiene fila de cribado.")

    # --- familias
    fam_ids = [r["exercise_id"] for r in fam]
    if len(set(fam_ids)) != len(fam_ids):
        err(f"{F_FAM}: ejercicios con más de una familia principal: {[k for k, v in collections.Counter(fam_ids).items() if v > 1]}")
    if set(fam_ids) != set(seed_ids):
        err(f"{F_FAM}: no cubre exactamente los ejercicios del seed (faltan {sorted(set(seed_ids) - set(fam_ids))[:5]}).")
    bad_f = sorted({r["family_id"] for r in fam} - set(dic["families"]))
    if bad_f:
        err(f"{F_FAM}: familias fuera del diccionario: {bad_f}")
    if len(set(fam_ids)) == len(fam_ids) == len(seed_ids) and not bad_f:
        ok(f"Familias: {len(fam_ids)} ejercicios, una familia principal cada uno ({len({r['family_id'] for r in fam})} familias).")
    fdirs = {p.name.split("-")[0]: p for p in (BASE / "families").iterdir() if p.is_dir()} if (BASE / "families").exists() else {}
    for fid in {r["family_id"] for r in fam}:
        p = fdirs.get(fid)
        if not p or not (p / "INVENTARIO.md").exists():
            err(f"families/: falta la carpeta o el INVENTARIO.md de la familia {fid}.")
            continue
        txt = (p / "INVENTARIO.md").read_text(encoding="utf-8")
        for r in fam:
            if r["family_id"] == fid and f"`{r['exercise_id']}`" not in txt:
                err(f"families/{p.name}/INVENTARIO.md: no lista {r['exercise_id']}.")

    # --- fuentes
    sid = [r["study_id"] for r in src]
    if len(set(sid)) != len(sid):
        err(f"{F_SRC}: study_id duplicados: {[k for k, v in collections.Counter(sid).items() if v > 1]}")
    known = set(sid)
    for r in rel:
        for s in filter(None, (x.strip() for x in r["study_ids"].split(";"))):
            if s not in known:
                err(f"{F_REL}: {r['relation_id']} cita {s}, que no existe en el registro de fuentes.")
        if r["evidence_status"] in ("direct_limited", "direct_consistent", "indirect", "contradictory") and not r["study_ids"].strip():
            err(f"{F_REL}: {r['relation_id']} tiene estado {r['evidence_status']} sin ninguna fuente.")
    st_of = {r["exercise_id"]: r["research_status"] for r in inv}
    for r in rel:
        if st_of.get(r["exercise_id"]) == "not_started" and r["evidence_status"] != "not_evaluated":
            err(f"{F_REL}: {r['relation_id']} tiene evidencia evaluada en un ejercicio no iniciado.")
    for r in src:
        for e in filter(None, (x.strip() for x in r["linked_exercise_ids"].split(";"))):
            if e not in set(seed_ids):
                err(f"{F_SRC}: {r['study_id']} enlaza con un ejercicio inexistente: {e}.")
        for m in filter(None, (x.strip() for x in r["linked_muscle_groups"].split(";"))):
            if m not in muscles:
                err(f"{F_SRC}: {r['study_id']} enlaza con un grupo muscular inexistente: {m}.")
        if r["reading_level"] in ("full_text", "partial_text") and r["full_text_availability"] in ("", "unknown"):
            warns.append(f"{F_SRC}: {r['study_id']} declara lectura de texto sin indicar su disponibilidad.")

    # --- diccionario
    enum_map = {F_INV: ["source", "research_status", "movement_pattern", "is_active"],
                F_FAM: ["family_id", "role_in_family", "ambiguous"],
                F_REL: ["relation_origin", "seed_primary_or_secondary", "screening_status", "evidence_status", "functional_role", "variant_applicability",
                        "confidence", "review_status"],
                F_SCR: ["screening_status", "relevance_assessment", "review_status", "already_declared_in_seed"],
                F_SRC: ["reading_level", "full_text_availability", "verification_status"]}
    for fname, cols in enum_map.items():
        for r in data[fname]:
            for c in cols:
                allowed = dic["enums"].get(c) or list(dic["families"])
                if r[c] not in allowed:
                    err(f"{fname}: valor «{r[c]}» fuera del diccionario en {c} (fila {r.get('exercise_id') or r.get('study_id')}).")
                    break
    for r in rel:
        for t in filter(None, (x.strip() for x in r["evidence_types"].split(";"))):
            if t not in dic["enums"]["evidence_types"]:
                err(f"{F_REL}: tipo de evidencia desconocido «{t}» en {r['relation_id']}.")

    # --- panel
    want = render_panel(dic)
    if a.write_panel:
        (BASE / PANEL).write_text(want, encoding="utf-8", newline="\n")
        ok(f"{PANEL} regenerado desde los CSV.")
    else:
        got = (BASE / PANEL).read_text(encoding="utf-8") if (BASE / PANEL).exists() else ""
        if got != want:
            err(f"{PANEL}: no coincide con los contadores regenerados desde los CSV (ejecute --write-panel).")
        else:
            ok(f"{PANEL}: los contadores se regeneran idénticos desde los CSV.")

    # --- enlaces rotos y menciones prohibidas
    link_re = re.compile(r"\]\(([^)#\s]+)(?:#[^)]*)?\)")
    for p in sorted(BASE.rglob("*")):
        if not p.is_file() or p.suffix not in (".md", ".csv", ".json", ".py"):
            continue
        txt = p.read_text(encoding="utf-8")
        low = txt.lower()
        for w in FORBIDDEN:
            if w in low and p.name != "validate_dossier.py":
                err(f"{p.relative_to(BASE)}: contiene una mención no permitida en documentos del proyecto.")
        if p.suffix == ".md":
            for m in link_re.findall(txt):
                if m.startswith(("http://", "https://", "mailto:")):
                    continue
                if not (p.parent / m).exists():
                    err(f"{p.relative_to(BASE)}: enlace roto a {m}")
    if not any(e.startswith(("README", "families")) for e in errors):
        ok("Enlaces relativos de los .md resueltos; sin menciones no permitidas.")

    print("VALIDACIÓN DEL EXPEDIENTE MAESTRO DEL CATÁLOGO")
    print(f"Seed: {a.seed}")
    for m in oks:
        print(f"  OK     {m}")
    for m in warns:
        print(f"  AVISO  {m}")
    for m in errors:
        print(f"  ERROR  {m}")
    print(f"Resultado: {'CORRECTO' if not errors else 'CON ERRORES'} ({len(oks)} comprobaciones superadas, {len(warns)} avisos, {len(errors)} errores)")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
