"""Controles del entorno efímero de SCRUM-56 sin Docker ni llaves persistentes."""

import json
import subprocess
import unittest
from unittest.mock import patch

import prueba_cifrado as prueba


class PruebasCifrado(unittest.TestCase):
    @patch.object(prueba.time, "sleep")
    @patch.object(prueba, "ejecutar", return_value=["2"])
    @patch.object(prueba, "docker")
    def test_reintentar_sondeo_sin_repetir_ddl(self, docker, ejecutar, pausa):
        docker.side_effect = ["true", subprocess.TimeoutExpired("healthcheck.sh", 30), "true", ""]
        prueba.esperar_oracle("temporal")
        pausa.assert_called_once_with(5)
        ejecutar.assert_called_once()
        self.assertIn("SELECT COUNT(*) FROM dba_users", ejecutar.call_args.args[2])

    @patch.object(prueba, "ejecutar")
    @patch.object(prueba, "docker", return_value="false")
    def test_no_continuar_si_el_contenedor_se_detuvo(self, _docker, ejecutar):
        with self.assertRaises(ChildProcessError):
            prueba.esperar_oracle("temporal")
        ejecutar.assert_not_called()

    @patch.object(prueba, "docker")
    def test_no_admitir_oracle_compartido(self, docker):
        with self.assertRaises(ValueError):
            prueba.activar_tde("july-oracle-1")
        docker.assert_not_called()

    @patch.object(prueba, "docker")
    def test_no_admitir_puerto_publico_ni_cartera_persistente(self, docker):
        for cartera, puerto in (("mode=0700", "0.0.0.0:1521"), ("", "127.0.0.1:1521")):
            with self.subTest(cartera=cartera, puerto=puerto):
                docker.side_effect = ["SCRUM-56", cartera, puerto]
                with self.assertRaises(ValueError):
                    prueba.comprobar_aislamiento("a" * 64)

    @patch.object(prueba, "ejecutar")
    def test_no_acreditar_tde_con_indice_ausente(self, ejecutar):
        ejecutar.return_value = ["IX_PROSPECTO_CEDULA", "PROSPECTO"]
        with self.assertRaises(AssertionError):
            prueba.verificar_tde("temporal")

    @patch.object(prueba, "comprobar_aislamiento")
    @patch.object(prueba, "ejecutar")
    def test_revocar_tras_fallo_del_ddl(self, ejecutar, _aislado):
        ejecutar.side_effect = [[], [], RuntimeError("DDL incompleto"), []]
        with self.assertRaisesRegex(RuntimeError, "DDL incompleto"):
            prueba.instalar("temporal", "ddl")
        self.assertEqual("REVOKE CREATE VIEW, CREATE PROCEDURE FROM ms04;", ejecutar.call_args.args[2])

    @patch.object(prueba, "vault_cli")
    def test_no_aceptar_respuesta_de_otra_version(self, cliente):
        cliente.side_effect = ["", json.dumps({"data": {"metadata": {"version": 2}, "data": {}}})]
        with self.assertRaises(AssertionError):
            prueba.rotar("vault", None, None, 1, {})

    @patch.object(prueba.subprocess, "run")
    def test_no_reenviar_salida_sensible_del_cliente(self, proceso):
        proceso.return_value.returncode = 1
        proceso.return_value.stderr = "dato privado de prueba"
        with self.assertRaises(RuntimeError) as error:
            prueba.docker("exec", "temporal")
        self.assertNotIn(proceso.return_value.stderr, str(error.exception))


if __name__ == "__main__":
    unittest.main()
