"""Validaciones de generación y privilegios sin conexión a Oracle."""

from pathlib import Path
import sys
import unittest
from unittest.mock import call, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "scripts"))

import versionado_oracle as versiones


class PruebasVersionado(unittest.TestCase):
    def setUp(self):
        self.config = versiones.CONFIGURACIONES["MS08"]
        self.columnas = [self.config.clave, "VIGENTE", "VERSION", "TASA", "CAMPO_NUEVO"]

    def test_toda_columna_salvo_vigencia_queda_protegida(self):
        cabecera, *detalles = versiones.generar_triggers(self.config, self.columnas)
        self.assertIn("NOT UPDATING('VIGENTE')", cabecera)
        self.assertEqual(1, cabecera.count("UPDATING('VIGENTE')"))
        for columna in set(self.columnas) - {"VIGENTE"}:
            self.assertIn(f"UPDATING('{columna}')", cabecera)
        for tabla, trigger in zip(self.config.detalles, detalles, strict=True):
            self.assertIn(f"ON {tabla}", trigger)
            self.assertIn(f":NEW.{self.config.clave}", trigger)

    def test_rechazar_modelo_incompleto(self):
        with self.assertRaises(ValueError):
            list(versiones.generar_triggers(self.config, ["VERSION", "VIGENTE"]))

    def test_rechazar_identificador_inesperado(self):
        with self.assertRaises(ValueError):
            list(versiones.generar_triggers(self.config, self.columnas + ["COLUMNA'"]))

    @patch.object(versiones, "ejecutar")
    def test_no_conceder_a_otros_esquemas(self, ejecutar):
        with self.assertRaises(ValueError):
            versiones.aplicar_triggers("prueba", "MS01", "ddl", 1)
        ejecutar.assert_not_called()

    @patch.object(versiones, "ejecutar")
    def test_revocar_aunque_falle_el_ddl(self, ejecutar):
        ejecutar.side_effect = [[], RuntimeError("DDL fallido"), []]
        with self.assertRaisesRegex(RuntimeError, "DDL fallido"):
            versiones.aplicar_triggers("prueba", "MS08", "ddl", 4)
        self.assertEqual([
            call("prueba", "inventario", "GRANT CREATE TRIGGER TO MS08;"),
            call("prueba", "MS08", "ddl"),
            call("prueba", "inventario", "REVOKE CREATE TRIGGER FROM MS08;"),
        ], ejecutar.call_args_list)

    @patch.object(versiones, "ejecutar")
    def test_detectar_trigger_invalido_o_deshabilitado(self, ejecutar):
        ejecutar.side_effect = [[], [], [], ["3"]]
        with self.assertRaisesRegex(ValueError, "faltan triggers"):
            versiones.aplicar_triggers("prueba", "MS08", "ddl", 4)


if __name__ == "__main__":
    unittest.main()
