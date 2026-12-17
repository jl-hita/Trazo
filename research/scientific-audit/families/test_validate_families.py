# -*- coding: utf-8 -*-
import os, re, shutil, tempfile, unittest, csv
import validate_families as V


class Base(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp()
        for fn in os.listdir(V.HERE):
            p = os.path.join(V.HERE, fn)
            if fn.endswith(".csv"): shutil.copy(p, self.tmp)
            elif os.path.isdir(p) and re.fullmatch(r"F\d+", fn): shutil.copytree(p, os.path.join(self.tmp, fn))
        self.old = V.HERE
        V.HERE = self.tmp

    def tearDown(self):
        V.HERE = self.old
        shutil.rmtree(self.tmp, ignore_errors=True)

    def matrix(self, fam="F22"):
        return os.path.join(self.tmp, fam, f"{fam}-MATRIZ-RELACIONES.csv")

    def mutate(self, fn, fam="F22"):
        p = self.matrix(fam)
        rows = list(csv.reader(open(p, encoding="utf-8-sig", newline=""), delimiter=";"))
        fn(rows)
        with open(p, "w", encoding="utf-8-sig", newline="") as f:
            csv.writer(f, delimiter=";", lineterminator="\r\n").writerows(rows)

    def errors(self, fam="F22"):
        e = []
        V.check_new_register(e)
        V.check_family(fam, e)
        return e


class Tests(Base):
    def test_ok(self):
        self.assertEqual(self.errors(), [])

    def test_abc_incoherente(self):
        self.mutate(lambda r: r[1].__setitem__(16, "C" if r[1][16] != "C" else "A"))
        self.assertTrue(any("A/B/C" in x for x in self.errors()))

    def test_estado_invalido(self):
        self.mutate(lambda r: r[1].__setitem__(4, "Evidencia inventada"))
        self.assertTrue(any("estado no válido" in x for x in self.errors()))

    def test_referencia_inexistente(self):
        def f(r):
            i = next(i for i, x in enumerate(r) if i and x[4] != "Sin estudios directos localizados")
            r[i][9] += "; REF-9999"
        self.mutate(f)
        self.assertTrue(any("REF-9999" in x for x in self.errors()))

    def test_sin_estudios_con_referencia(self):
        def f(r):
            i = next(i for i, x in enumerate(r) if i and x[4] == "Sin estudios directos localizados")
            r[i][9] = "REF-0093"
        self.mutate(f)
        self.assertTrue(any("sin estudios" in x for x in self.errors()))

    def test_superior_falta_un_musculo(self):
        self.mutate(lambda r: r.pop(1), fam="F05")
        self.assertTrue(any("no cubre los 8 músculos" in x for x in self.errors("F05")))

    def test_superior_musculo_de_la_parte_inferior(self):
        self.mutate(lambda r: r[1].__setitem__(2, "GLU-MAX"), fam="F07")
        self.assertTrue(any("taxId desconocido" in x for x in self.errors("F07")))

    def test_relacion_duplicada(self):
        self.mutate(lambda r: r.append(list(r[1])))
        self.assertTrue(any("duplicada" in x for x in self.errors()))

    def test_taxid_desconocido(self):
        self.mutate(lambda r: r[1].__setitem__(2, "XXX"))
        self.assertTrue(any("taxId desconocido" in x for x in self.errors()))

    def test_revision_independiente_falsa(self):
        self.mutate(lambda r: r[1].__setitem__(17, "Realizada"))
        self.assertTrue(any("revisión independiente" in x for x in self.errors()))

    def test_indirecta_no_sube_de_c(self):
        def f(r):
            i = next(i for i, x in enumerate(r) if i and x[4] == "Evidencia indirecta")
            r[i][14] = "2"; r[i][16] = "B"
        self.mutate(f)
        self.assertTrue(any("indirecta" in x for x in self.errors()))

    def test_cifras_del_informe(self):
        p = os.path.join(self.tmp, "F22", "F22-INFORME-CIERRE.md")
        t = open(p, encoding="utf-8").read().replace("relaciones=115", "relaciones=114")
        open(p, "w", encoding="utf-8").write(t)
        self.assertTrue(any("cifras del informe" in x for x in self.errors()))

    def test_termino_prohibido(self):
        with open(os.path.join(self.tmp, "F22", "F22-HISTORIAL-DE-CAMBIOS.md"), "a", encoding="utf-8") as f:
            f.write("\nCo-Authored-By: x\n")
        self.assertTrue(any("prohibido" in x for x in self.errors()))

    def test_ref_duplicada_en_registro(self):
        p = os.path.join(self.tmp, "REGISTRO-REFERENCIAS-NUEVAS-FAMILIAS.csv")
        rows = list(csv.reader(open(p, encoding="utf-8-sig", newline=""), delimiter=";"))
        rows.append(list(rows[1]))
        with open(p, "w", encoding="utf-8-sig", newline="") as f:
            csv.writer(f, delimiter=";", lineterminator="\r\n").writerows(rows)
        e = []
        V.check_new_register(e)
        self.assertTrue(any("duplicado" in x or "repetido" in x for x in e))


if __name__ == "__main__":
    unittest.main()
