# -*- coding: utf-8 -*-
"""Pruebas del validador de F23 (solo biblioteca estándar).

Cada prueba negativa trabaja sobre una copia temporal del expediente, exige el código de
salida 1 y el mensaje concreto esperado. Un error de ejecución (código 2 o excepción) no
cuenta como detección. Se comprueba además que los archivos reales no cambian.
Uso: python test_validate_f23.py
"""
import csv
import hashlib
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent
VALIDATOR = ROOT / "validate_f23.py"
F23 = "f23"
MATRIX = Path(F23) / "P1-F23-MATRIZ-COBERTURA.csv"
REVIEW = Path(F23) / "P1-F23-REVISION-69-RELACIONES.csv"
CORR = Path(F23) / "P1-F23-CORRESPONDENCIAS-ANATOMICAS.csv"
REGISTER = Path("sources") / "REGISTRO-FUENTES-CIENTIFICAS.csv"
HISTORY = Path(F23) / "P1-F23-HISTORIAL-DE-CAMBIOS.md"
TRACKED = [MATRIX, REVIEW, CORR, REGISTER, HISTORY, Path(F23) / "P1-F23-FICHAS-EJERCICIO-MUSCULO.md"]


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def load(path):
    with open(path, encoding="utf-8-sig", newline="") as f:
        rows = list(csv.reader(f, delimiter=";"))
    return rows[0], rows[1:]


def save(path, header, rows):
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        csv.writer(f, delimiter=";", lineterminator="\r\n").writerows([header] + rows)


def run(folder):
    p = subprocess.run([sys.executable, "-I", str(VALIDATOR), str(folder)], capture_output=True, text=True, encoding="utf-8")
    return p.returncode, p.stdout + p.stderr


class ValidatorTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.before = {str(p): sha(ROOT / p) for p in TRACKED}

    @classmethod
    def tearDownClass(cls):
        after = {str(p): sha(ROOT / p) for p in TRACKED}
        assert after == cls.before, "los archivos reales cambiaron durante las pruebas"

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp(prefix="f23test-"))
        for sub in (F23, "sources"):
            shutil.copytree(ROOT / sub, self.tmp / sub)

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def expect_error(self, fragment):
        code, out = run(self.tmp)
        self.assertEqual(code, 1, f"se esperaba código 1 y salió {code}: {out}")
        self.assertIn(fragment, out)

    def edit(self, rel, fn):
        header, rows = load(self.tmp / rel)
        fn(header, rows)
        save(self.tmp / rel, header, rows)

    # --- positivo
    def test_real_dossier_is_valid(self):
        code, out = run(ROOT)
        self.assertEqual(code, 0, out)
        self.assertIn("OK", out)

    # --- ejecución defectuosa no cuenta como detección
    def test_execution_error_is_not_detection(self):
        (self.tmp / MATRIX).unlink()
        code, out = run(self.tmp)
        self.assertEqual(code, 2, out)
        self.assertIn("EXCEPCION", out)

    # --- negativos sobre la matriz
    def test_missing_relation(self):
        self.edit(MATRIX, lambda h, r: r.pop())
        self.expect_error("se esperaban 69 relaciones")

    def test_old_vocabulary(self):
        def f(h, r):
            r[0][h.index("estadoGlobal")] = "Evidencia indirecta razonable"
        self.edit(MATRIX, f)
        self.expect_error("estado fuera de la taxonomía")

    def test_no_investigado_in_matrix(self):
        def f(h, r):
            r[0][h.index("notas")] += " No investigado"
        self.edit(MATRIX, f)
        self.expect_error("«No investigado» en")

    def test_dumbbell_inherits_from_barbell(self):
        def f(h, r):
            for x in r:
                if x[h.index("exerciseId")] == "dumbbell-romanian-deadlift":
                    x[h.index("estadoGlobal")] = "Evidencia directa limitada"
                    return
        self.edit(MATRIX, f)
        self.expect_error("no puede heredar evidencia")

    def test_orphan_reference(self):
        def f(h, r):
            r[0][h.index("refsClave")] += ", REF-9999"
        self.edit(MATRIX, f)
        self.expect_error("referencia citada inexistente en el registro: REF-9999")

    def test_retracted_reference_as_key(self):
        def f(h, r):
            r[0][h.index("refsClave")] += ", REF-0038"
        self.edit(MATRIX, f)
        self.expect_error("referencia retractada citada como clave")

    def test_duplicate_relation(self):
        def f(h, r):
            r[1][h.index("taxId")] = r[0][h.index("taxId")]
            r[1][h.index("exerciseId")] = r[0][h.index("exerciseId")]
        self.edit(MATRIX, f)
        self.expect_error("relaciones duplicadas")

    def test_independent_review_declared_in_matrix(self):
        def f(h, r):
            r[0][h.index("revisionIndependiente")] = "Completada"
        self.edit(MATRIX, f)
        self.expect_error("revisión independiente declarada")

    # --- negativos sobre la revisión
    def test_review_state_mismatch(self):
        def f(h, r):
            r[0][h.index("estadoFinal")] = "Evidencia insuficiente" if r[0][h.index("estadoFinal")] != "Evidencia insuficiente" else "Evidencia indirecta"
        self.edit(REVIEW, f)
        self.expect_error("estado final distinto del de la matriz")

    def test_review_declares_independent_review(self):
        def f(h, r):
            r[0][h.index("revisionIndependiente")] = "Completada"
        self.edit(REVIEW, f)
        self.expect_error("revisión: revisión independiente declarada")

    # --- negativos sobre el registro
    def test_duplicate_doi(self):
        def f(h, r):
            r[1][h.index("doi")] = r[0][h.index("doi")]
        self.edit(REGISTER, f)
        self.expect_error("doi duplicado")

    def test_wrong_doi_reverted(self):
        def f(h, r):
            for x in r:
                if x[h.index("refId")] == "REF-0073":
                    x[h.index("doi")] = "10.1519/JSC.0b013e318267918b"
        self.edit(REGISTER, f)
        self.expect_error("REF-0073 debe tener DOI 10.1186/2052-1847-5-27")

    def test_invalid_access(self):
        def f(h, r):
            r[0][h.index("accesoContenido")] = "4 Desconocido"
        self.edit(REGISTER, f)
        self.expect_error("acceso no válido")

    def test_cohort_not_declared(self):
        def f(h, r):
            for x in r:
                if x[h.index("refId")] == "REF-0012":
                    x[h.index("cohorteOPublicacionesRelacionadas")] = ""
        self.edit(REGISTER, f)
        self.expect_error("deben declararse como relacionadas")

    # --- negativos sobre las correspondencias
    def test_invalid_correspondence_type(self):
        def f(h, r):
            r[0][h.index("tipoCorrespondencia")] = "validated"
        self.edit(CORR, f)
        self.expect_error("tipo no válido")

    def test_ant_exact(self):
        def f(h, r):
            for x in r:
                if x[h.index("f23StructureId")] == "ANT":
                    x[h.index("tipoCorrespondencia")] = "exact"
        self.edit(CORR, f)
        self.expect_error("ANT no puede ser «exact»")

    # --- historial
    def test_history_missing_change(self):
        p = self.tmp / HISTORY
        text = p.read_text(encoding="utf-8")
        lines = [l for l in text.split("\n") if not l.startswith("| C-13 |")]
        p.write_text("\n".join(lines), encoding="utf-8", newline="")
        self.expect_error("falta el cambio C-13")


if __name__ == "__main__":
    unittest.main(verbosity=2)
