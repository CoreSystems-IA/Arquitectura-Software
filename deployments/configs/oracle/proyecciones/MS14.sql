-- Hitos observados, uno por lead y etapa. Una cita o una entrega repetida no suma otro lead.
-- La cohorte incluye únicamente leads registrados, incluso si su alta llega al final.
CREATE OR REPLACE VIEW v_embudo_captacion AS
SELECT e.tema AS etapa, COUNT(*) AS total_leads
FROM lectura_actual e
JOIN lectura_actual alta ON alta.id_objeto = e.id_objeto AND alta.tema = 'ms05.lead-registrado'
GROUP BY e.tema;
