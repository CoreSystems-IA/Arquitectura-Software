"""Controles rápidos de SCRUM-54 sin Docker ni credenciales."""

import unittest
from unittest.mock import patch

import prueba_bitacora as bitacora


class PruebasBitacora(unittest.TestCase):
    def test_longitud_en_bytes_y_valores_nulos(self):
        self.assertEqual(b"-:", bitacora.campo(None))
        self.assertEqual(b"2:\xc3\xb1", bitacora.campo("ñ"))
        self.assertNotEqual(bitacora.campo(None), bitacora.campo("-:"))

    def test_separador_en_el_contenido(self):
        izquierda = bitacora.campo("a|b") + bitacora.campo("c")
        derecha = bitacora.campo("a") + bitacora.campo("b|c")
        self.assertNotEqual(izquierda, derecha)

    @patch.object(bitacora, "ejecutar")
    def test_rechazar_contenedor_que_no_es_de_prueba(self, ejecutar):
        with self.assertRaises(ValueError):
            bitacora.comprobar_corrupcion("july-oracle-1")
        ejecutar.assert_not_called()

    @patch.object(bitacora, "asegurar_aislamiento")
    @patch.object(bitacora, "ejecutar")
    def test_no_instalar_sobre_eventos_existentes(self, ejecutar, _aislamiento):
        ejecutar.return_value = ["1"]
        with self.assertRaises(AssertionError):
            bitacora.main("temporal")
        ejecutar.assert_called_once()

    @patch.object(bitacora, "asegurar_aislamiento")
    @patch.object(bitacora, "ejecutar")
    def test_reactivar_trigger_tras_fallo(self, ejecutar, _aislamiento):
        ejecutar.side_effect = [[], RuntimeError("ensayo interrumpido"), []]
        with self.assertRaisesRegex(RuntimeError, "interrumpido"):
            bitacora.comprobar_corrupcion("temporal")
        self.assertEqual("ALTER TRIGGER tg_evento_inalterable ENABLE;", ejecutar.call_args.args[2])

    @patch.object(bitacora, "asegurar_aislamiento")
    @patch.object(bitacora, "ejecutar")
    def test_revocar_privilegios_si_falla_instalacion(self, ejecutar, _aislamiento):
        ejecutar.side_effect = [[], RuntimeError("instalación interrumpida"), []]
        with self.assertRaisesRegex(RuntimeError, "interrumpida"):
            bitacora.instalar("temporal")
        self.assertIn("REVOKE CREATE VIEW, CREATE PROCEDURE, CREATE TRIGGER FROM ms14",
                      ejecutar.call_args.args[2])

    @patch.object(bitacora, "ejecutar")
    def test_no_confundir_error_de_conexion_con_rechazo(self, ejecutar):
        ejecutar.side_effect = RuntimeError("ORA-01017")
        with self.assertRaisesRegex(RuntimeError, "ORA-01017"):
            bitacora.exigir_rechazo("temporal", "MS14", "DELETE FROM evento;", "ORA-20062")


if __name__ == "__main__":
    unittest.main()
