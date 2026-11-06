-- Executar como administrador no servidor do apiTeknisa.
-- Somente as tabelas novas de controle. Não altera dados contábeis.
GRANT SELECT, INSERT, UPDATE, DELETE, ALTER, INDEX, REFERENCES
ON apiteknisa.APP_Q_Integracao_Lote TO 'appquestor'@'%';

GRANT SELECT, INSERT, UPDATE, DELETE, ALTER, INDEX, REFERENCES
ON apiteknisa.APP_Q_Integracao_Item TO 'appquestor'@'%';

GRANT SELECT, INSERT, UPDATE, DELETE, ALTER, INDEX, REFERENCES
ON apiteknisa.APP_Q_Integracao_Tentativa TO 'appquestor'@'%';
