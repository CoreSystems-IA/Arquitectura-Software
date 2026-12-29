"""Controles sin Docker de inventario y aislamiento para SCRUM-57."""

import unittest
from unittest.mock import patch

import prueba_retencion as retiro


class PruebasRetencion(unittest.TestCase):
    def test_rechazar_entorno_compartido_antes_de_instalar(self):
        with patch.object(retiro, "ejecutar") as sql:
            with self.assertRaises(ValueError):
                retiro.main("july-oracle-1")
            sql.assert_not_called()

    @patch.object(retiro, "asegurar_aislamiento")
    @patch.object(retiro, "ejecutar")
    def test_esquema_ajeno_sin_permisos(self, sql, _aislado):
        with self.assertRaises(ValueError):
            retiro.instalar("temporal", "MS02")
        sql.assert_not_called()

    @patch.object(retiro, "asegurar_aislamiento")
    @patch.object(retiro, "ejecutar")
    def test_revocar_incluso_si_falla_la_instalacion(self, sql, _aislado):
        sql.side_effect = [[], RuntimeError("DDL"), []]
        with self.assertRaisesRegex(RuntimeError, "DDL"):
            retiro.instalar("temporal", "MS11")
        self.assertEqual(sql.call_args.args[2], "REVOKE CREATE PROCEDURE, CREATE TRIGGER FROM MS11;")

    def test_orden_de_bytes_distinto_para_guid_y_uuid(self):
        self.assertEqual(retiro.guid(2), "HEXTORAW('3a619b0100e100708000000000000002')")
        self.assertNotEqual(retiro.guid(2), retiro.raw(2))

    def test_matriz_sin_datos_o_sin_plazo(self):
        for ejemplo in ("", "| MS04 | PROSPECTO | ID | F | R |  | M | E | V |"):
            with self.assertRaises(ValueError):
                retiro.leer_matriz(ejemplo)

    def test_detectar_duplicados_incluso_en_fila_agrupada(self):
        fila = "| MS11,MS12 | LECTURA_ACTUAL | ID | F | R | D1 | M | E | V |"
        with self.assertRaisesRegex(ValueError, "MS12.LEC"):
            retiro.leer_matriz(fila + "\n" + fila.replace("MS11,", ""))

    @patch.object(retiro, "ejecutar")
    def test_detector_de_deriva_con_igual_numero_de_tablas(self, sql):
        tablas = retiro.leer_matriz(retiro.MATRIZ.read_text(encoding="utf-8"))
        tablas.remove("MS04.PROSPECTO")
        tablas.add("MS04.NUEVA")
        sql.return_value = sorted(tablas)
        with self.assertRaisesRegex(AssertionError, "NUEVA.*PROSPECTO"):
            retiro.verificar_matriz("temporal")


if __name__ == "__main__":
    unittest.main()
