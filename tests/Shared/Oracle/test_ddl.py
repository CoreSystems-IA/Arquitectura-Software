"""Pruebas de comparación sin Docker ni acceso a credenciales."""

from pathlib import Path
import sys
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "scripts"))

import comparar_oracle as modelo
import ddl_oracle as oracle


class PruebasComparacion(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.reparto = modelo.propietarios(modelo.MODELO.with_suffix(".md").read_text(encoding="utf-8"))
        cls.ddl = modelo.MODELO.with_suffix(".sql").read_text(encoding="utf-8")

    def test_reparto_de_dat(self):
        tablas = modelo.columnas_logicas(self.ddl, self.reparto)
        self.assertEqual(30, len(tablas))
        self.assertEqual(207, sum(map(len, tablas.values())))
        self.assertFalse(any(tabla.startswith("MS03.") for tabla in tablas))
        self.assertIn("ID_AVISO_PRIVACIDAD", tablas["MS04.PROSPECTO"])

    def test_autor_de_regla_local_solo_en_ms12(self):
        relaciones = modelo.relaciones_logicas(self.ddl, self.reparto)
        autores = [par for par in relaciones if "REGLA_NEGOCIO.PUBLICADO_POR" in par]
        self.assertEqual(17, len(relaciones))
        self.assertEqual(["MS12.REGLA_NEGOCIO.PUBLICADO_POR -> MS12.COLABORADOR.ID_COLABORADOR"], autores)

    def test_detecta_perdida_de_escala_y_zona(self):
        esperado = {"TASA": ("NUMERIC(7,4)", True), "FECHA": ("TIMESTAMPTZ", False)}
        actual = {"TASA": ("NUMBER(7,2)", False), "FECHA": ("TIMESTAMP(7)", True)}
        self.assertEqual(2, len(list(modelo.diferencias_columnas("T", esperado, actual))))
        correcto = {"TASA": ("NUMBER(7,4)", False), "FECHA": ("TIMESTAMP(7) WITH TIME ZONE", True)}
        self.assertEqual([], list(modelo.diferencias_columnas("T", esperado, correcto)))

    def test_separa_ausencias_extras_y_nulos(self):
        esperado = {"ID": ("UUID", True), "AVISO": ("UUID", False)}
        actual = {"ID": ("RAW(16)", True), "VERSION": ("NUMBER(5,0)", False)}
        self.assertCountEqual(
            ["FALTA T.AVISO", "EXTRA T.VERSION", "NULABILIDAD T.ID nullable=True"],
            modelo.diferencias_columnas("T", esperado, actual),
        )

    def test_rechaza_contenedor_de_desarrollo(self):
        with self.assertRaises(ValueError):
            oracle.asegurar_aislamiento("july-oracle-1")
        with patch("ddl_oracle.subprocess.check_output", return_value="sin etiqueta"):
            with self.assertRaises(ValueError):
                oracle.asegurar_aislamiento("f" * 64)

    def test_agenda_requiere_la_ruta_completa_hasta_agencia(self):
        directas = {"MS10.CITA.AGENCIA_CODIGO -> MS10.AGENCIA.CODIGO"}
        horario = "MS10.CITA.AGENCIA_CODIGO,FECHA_HORA -> MS10.HORARIO_AGENCIA.AGENCIA,FECHA_HORA"
        agencia = "MS10.HORARIO_AGENCIA.AGENCIA -> MS10.AGENCIA.CODIGO"
        modelo.validar_integridad_logica({}, {}, directas, [horario, agencia])
        for incompleta in ([horario], [agencia], []):
            with self.assertRaises(ValueError):
                modelo.validar_integridad_logica({}, {}, directas, incompleta)

    def test_no_permite_omitir_un_importe_ni_reducir_su_escala(self):
        logico = {"T": {"MONTO": ("NUMERIC(14,2)", True)}}
        for fisico in ({}, {"T": {"MONTO": ("NUMBER(14,1)", False)}}):
            with self.assertRaises(ValueError):
                modelo.validar_integridad_logica(logico, fisico, set(), [])

    def test_revoca_permiso_si_falla_la_identidad(self):
        def simular(_contenedor, usuario, _sql):
            if usuario == "MS14":
                raise RuntimeError("Fallo simulado")

        with patch("ddl_oracle.ejecutar", side_effect=simular) as sesion:
            with self.assertRaises(RuntimeError):
                oracle.crear_evento("aislado")
            sesion.assert_called_with("aislado", "inventario", "REVOKE CREATE SEQUENCE FROM MS14;")


if __name__ == "__main__":
    unittest.main()
