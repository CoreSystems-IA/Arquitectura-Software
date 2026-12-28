-- DAT-01 B-02. Preservar la versión y los importes calculados en cada escenario.
CREATE OR REPLACE TRIGGER tg_simulacion_historica
BEFORE UPDATE OF id_linea_version, linea_codigo, linea_version, tasa, monto, plazo,
    cuota_mensual, intereses, seguros, cargos, total_pagar, calculada_en ON simulacion
FOR EACH ROW
BEGIN
    RAISE_APPLICATION_ERROR(-20056, 'La version y las condiciones de la simulacion son historicas');
END;
/
