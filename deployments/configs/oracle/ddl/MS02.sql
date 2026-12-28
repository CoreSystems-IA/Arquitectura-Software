-- DAT-02 declara SMALLINT y las migraciones ya exigen orden positivo.
-- Conservar NUMBER(10) de EF y acotar el dominio sin convertir las columnas.
ALTER TABLE plantilla_opcion ADD CONSTRAINT ck_plantilla_opcion_max CHECK (orden <= 32767);
ALTER TABLE mensaje_opcion ADD CONSTRAINT ck_mensaje_opcion_max CHECK (orden <= 32767);
ALTER TABLE mensaje_adjunto ADD CONSTRAINT ck_mensaje_adjunto_max CHECK (orden <= 32767);
