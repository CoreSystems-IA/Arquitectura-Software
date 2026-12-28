"""Pruebas rápidas de las garantías del ejecutor de SCRUM-55."""

from concurrent.futures import Future
import unittest
from unittest.mock import patch

import prueba_proyecciones as lectura
import sesiones_oracle as sesiones


class ControlesLectura(unittest.TestCase):
    @patch.object(sesiones, "ejecutar")
    def test_informar_el_error_del_segundo_escritor(self, ejecutar):
        segunda = Future()
        segunda.set_exception(RuntimeError("ORA-20071"))
        with self.assertRaisesRegex(RuntimeError, "ORA-20071"):
            sesiones.esperar_sesion("prueba", sesiones.BLOQUEO, segunda)
        ejecutar.assert_not_called()

    @patch.object(sesiones, "ejecutar")
    def test_rechazar_escritura_sin_bloqueo_observado(self, ejecutar):
        segunda = Future()
        segunda.set_result([])
        with self.assertRaisesRegex(AssertionError, "sin esperar"):
            sesiones.esperar_sesion("prueba", sesiones.BLOQUEO, segunda)
        ejecutar.assert_not_called()

    @patch.object(lectura, "ejecutar")
    def test_rechazar_instancia_de_desarrollo(self, ejecutar):
        with self.assertRaises(ValueError):
            lectura.main("july-oracle-1")
        ejecutar.assert_not_called()

    @patch.object(lectura, "asegurar_aislamiento")
    @patch.object(lectura, "ejecutar")
    def test_limitar_propietarios(self, ejecutar, _aislado):
        with self.assertRaises(KeyError):
            lectura.instalar("prueba", "MS05")
        ejecutar.assert_not_called()

    @patch.object(lectura, "asegurar_aislamiento")
    @patch.object(lectura, "ejecutar")
    def test_revocar_permisos_si_falla_ddl(self, ejecutar, _aislado):
        ejecutar.side_effect = [[], RuntimeError("fallo de DDL"), []]
        with self.assertRaisesRegex(RuntimeError, "fallo de DDL"):
            lectura.instalar("prueba", "MS11")
        self.assertEqual("REVOKE CREATE VIEW, CREATE PROCEDURE FROM MS11;", ejecutar.call_args.args[2])

    @patch.object(lectura, "ejecutar")
    def test_no_aceptar_reconstruccion_vacia(self, ejecutar):
        ejecutar.return_value = []
        with self.assertRaisesRegex(AssertionError, "sin datos"):
            lectura.probar_reconstruccion("prueba", "MS12")

    @patch.object(lectura, "ejecutar")
    def test_detectar_reconstruccion_de_igual_tamano_pero_distinta_clave(self, ejecutar):
        ejecutar.side_effect = [["A", "B"], ["A", "C"]]
        with self.assertRaises(AssertionError):
            lectura.probar_reconstruccion("prueba", "MS14")

    @patch.object(lectura, "ejecutar")
    def test_ignorar_solo_espacios_de_sqlplus(self, ejecutar):
        ejecutar.return_value = ["1", "\t  2"]
        lectura.verificar("prueba", "MS11", "consulta", ["1", "2"])
        with self.assertRaises(AssertionError):
            lectura.verificar("prueba", "MS11", "consulta", ["1", "3"])


if __name__ == "__main__":
    unittest.main()
