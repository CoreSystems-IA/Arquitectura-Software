-- El conversor FechaUtc de Backend guarda FECHA_HORA en UTC sin desplazamiento.
-- Comparar ambos instantes en UTC independientemente del huso de la sesión.
ALTER TABLE cita ADD (
    fecha_recordatorio TIMESTAMP WITH TIME ZONE,
    CONSTRAINT ck_cita_recordatorio CHECK (
        fecha_recordatorio IS NULL OR SYS_EXTRACT_UTC(fecha_recordatorio) < fecha_hora
    )
);
CREATE INDEX ix_cita_recordatorio ON cita (fecha_recordatorio);
