"""Controles de ejecución y minimización de la carga sintética."""

from decimal import Decimal
from pathlib import Path
import sys
import unittest
from unittest.mock import Mock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "scripts"))
import prueba_sinteticos as ensayo
import ddl_oracle
from Sinteticos import carga, entorno, escenarios, lecturas


class PruebasSinteticos(unittest.TestCase):
    def setUp(self):
        self.marca = "a" * 32
        self.local = {"imagen": "gvenzl/oracle-free:23-slim", "marca": self.marca,
                      "red": "july-prueba-" + "c" * 16, "compose": "", "volumen": "b" * 64,
                      "puertos": {"1521/tcp": None}}

    def test_ensayo_sin_puertos(self):
        self.assertIsNone(entorno.validar("--sinteticos", self.marca, self.local))

    def test_reanudar_espera_sin_repetir_sql(self):
        proceso = Mock()
        proceso.communicate.side_effect = [ddl_oracle.subprocess.TimeoutExpired("docker", 10), ("OK", "")]
        self.assertEqual(ddl_oracle.esperar_sql(proceso, "sentencia"), ("OK", ""))
        self.assertEqual([llamada.args[0] for llamada in proceso.communicate.call_args_list], ["sentencia", None])
        proceso.kill.assert_not_called()

    def test_abortar_sondeos_agotados_sin_reenviar(self):
        proceso = Mock()
        proceso.communicate.side_effect = [ddl_oracle.subprocess.TimeoutExpired("docker", 10)] * 12 + [("", "")]
        with self.assertRaises(TimeoutError):
            ddl_oracle.esperar_sql(proceso, "sentencia")
        proceso.kill.assert_called_once_with()
        self.assertEqual(sum(c.args == ("sentencia",) for c in proceso.communicate.call_args_list), 1)

    def test_proteger_oracle_de_desarrollo(self):
        with self.assertRaises(ValueError):
            entorno.comprobar("july-oracle-1", "--sinteticos")
        for campo, valor in (("compose", "july"), ("volumen", "july_oradata"), ("marca", ""),
                             ("red", "bridge"), ("imagen", "otra")):
            with self.subTest(campo=campo), self.assertRaises(ValueError):
                entorno.validar("--sinteticos", self.marca, self.local | {campo: valor})

    def test_demo_solo_loopback(self):
        puertos = {"1521/tcp": [{"HostIp": "127.0.0.1", "HostPort": "51058"}]}
        datos = self.local | {"puertos": puertos}
        self.assertEqual(entorno.validar("--demo-sinteticos", self.marca, datos), 51058)
        with self.assertRaises(ValueError):
            entorno.validar("--sinteticos", self.marca, datos)
        puertos["1521/tcp"][0]["HostIp"] = "0.0.0.0"
        with self.assertRaises(ValueError):
            entorno.validar("--demo-sinteticos", self.marca, datos)

    def test_contacto_sin_identificadores_personales(self):
        sql = "".join(sql for _, sql in carga.contacto(400, retirado=True)).lower()
        for campo in ("cedula", "telefono", "nombres", "correo", "actividad_registrada"):
            self.assertNotIn(campo, sql)
        self.assertIn("consentimiento_aceptado=0", sql)
        self.assertNotIn("insert into lead", sql)

    def test_catalogo_repetible(self):
        self.assertEqual(list(carga.catalogo()), list(carga.catalogo()))
        self.assertEqual(4, len(escenarios.PARAMETROS))

    def test_importes_cerrados(self):
        for valor in ("0; DROP", -2, Decimal("NaN"), Decimal("1.001"), True, 1.5):
            with self.subTest(valor=valor), self.assertRaises(ValueError):
                escenarios.importe(valor)

    def test_identificadores_sin_colisiones(self):
        self.assertEqual(len({carga.clave(n) for n in range(410)}), 410)

    def test_clave_del_asesor_coincide_con_el_mensaje(self):
        self.assertEqual(carga.asesor(13), f"HEXTORAW('{lecturas.uuid(13).replace('-', '')}')")
        self.assertNotEqual(carga.asesor(13), carga.clave(13))

    def test_sin_cita_ni_asignacion_para_revision_o_no_apto(self):
        for resultado in ("A_REVISAR", "NO_APTO"):
            caso = escenarios.Caso(200, resultado, 2250, Decimal("199.91"), Decimal("148.92"),
                                   Decimal("2398.92"), Decimal(210), None)
            self.assertNotIn("MS10", {ms for ms, _ in carga.recorrido(caso)})
            self.assertNotIn("MS12", {ms for ms, _ in lecturas.proyectar(caso)})

    @patch.object(ensayo, "instalar")
    @patch.object(ensayo.escenarios, "generar")
    @patch.object(ensayo.entorno, "comprobar", side_effect=[None, ValueError("entorno cambiado")])
    def test_comprobar_aislamiento_despues_de_compilar(self, _comprobar, _generar, instalar):
        with self.assertRaisesRegex(ValueError, "entorno cambiado"):
            ensayo.main("instancia", "--sinteticos")
        instalar.assert_not_called()

    @patch.object(ensayo, "ejecutar")
    @patch.object(ensayo.sys.stdin, "isatty", return_value=True)
    @patch.object(ensayo, "getpass", return_value='";')
    def test_rechazar_entrada_invalida_antes_de_habilitar_lector(self, _clave, _tty, ejecutar):
        with self.assertRaises(ValueError):
            ensayo.demostracion("instancia", 51058)
        ejecutar.assert_not_called()


if __name__ == "__main__":
    unittest.main()
