-- Primera migración propia de HeyUni. Cierra tres límites del prototipo: las sesiones vivían en memoria,
-- cambiar la contraseña no cerraba las demás y no había forma de recuperarla.

-- Solo se guarda el SHA-256 del token: quien lea esta tabla no puede usarla para entrar.
CREATE TABLE replica.account_session (
 token_hash bytea PRIMARY KEY CHECK(octet_length(token_hash)=32),
 account_id uuid NOT NULL REFERENCES replica.access_account(id) ON DELETE RESTRICT,
 created_at timestamptz NOT NULL DEFAULT now(),
 last_seen_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX session_by_account ON replica.account_session(account_id);
ALTER TABLE replica.access_account ADD COLUMN recovery_hash bytea CHECK(octet_length(recovery_hash)=32);
ALTER TABLE replica.account_session ENABLE ROW LEVEL SECURITY;
REVOKE ALL ON replica.account_session FROM PUBLIC,replica_app,replica_academic;

CREATE FUNCTION replica.register_member(p_login text,p_hash text,p_alias text,p_university text,p_career text,p_recovery bytea)
RETURNS uuid LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
DECLARE new_id uuid;
BEGIN
 new_id:=replica.register_account(p_login,p_hash,p_alias,p_university,p_career);
 UPDATE replica.access_account SET recovery_hash=p_recovery WHERE id=new_id;
 RETURN new_id;
END $$;

-- Exigir el hash ya comprobado cierra una carrera: si la contraseña cambia mientras alguien entra con la anterior,
-- esa sesión no llega a abrirse.
CREATE FUNCTION replica.open_session(p_account uuid,p_verified_hash text,p_token bytea) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
BEGIN
 PERFORM 1 FROM replica.access_account WHERE id=p_account AND enabled AND password_hash=p_verified_hash FOR SHARE;
 IF NOT FOUND THEN RETURN false; END IF;
 DELETE FROM replica.account_session WHERE account_id=p_account
  AND (created_at<=now()-interval '14 days' OR last_seen_at<=now()-interval '24 hours');
 INSERT INTO replica.account_session(token_hash,account_id) VALUES(p_token,p_account);
 RETURN true;
END $$;

CREATE FUNCTION replica.use_session(p_token bytea)
RETURNS TABLE(account_id uuid,login_identifier text,university_id uuid,student_id uuid)
LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
BEGIN
 -- Como mucho una escritura por minuto y sesión.
 UPDATE replica.account_session s SET last_seen_at=now() WHERE s.token_hash=p_token
  AND s.last_seen_at<now()-interval '1 minute' AND s.last_seen_at>now()-interval '24 hours';
 RETURN QUERY SELECT a.id,a.login_identifier,a.university_id,a.student_id
 FROM replica.account_session s JOIN replica.access_account a ON a.id=s.account_id
 WHERE s.token_hash=p_token AND a.enabled
  AND s.created_at>now()-interval '14 days' AND s.last_seen_at>now()-interval '24 hours';
END $$;

CREATE FUNCTION replica.close_session(p_token bytea) RETURNS void
LANGUAGE sql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
 DELETE FROM replica.account_session WHERE token_hash=p_token
$$;

-- La contraseña nueva y el cierre de las demás sesiones se confirman juntos o no se confirman.
CREATE FUNCTION replica.replace_password(p_actor uuid,p_current_hash text,p_new_hash text,p_keep bytea) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
BEGIN
 IF NOT replica.change_password(p_actor,p_current_hash,p_new_hash) THEN RETURN false; END IF;
 DELETE FROM replica.account_session WHERE account_id=p_actor AND token_hash IS DISTINCT FROM p_keep;
 RETURN true;
END $$;

-- El código de recuperación sirve una vez: al usarlo queda sustituido por el siguiente.
CREATE FUNCTION replica.recover_account(p_login text,p_recovery bytea,p_new_hash text,p_next_recovery bytea) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
DECLARE target uuid;
BEGIN
 UPDATE replica.access_account SET password_hash=p_new_hash,recovery_hash=p_next_recovery
 WHERE login_identifier=p_login AND enabled AND recovery_hash=p_recovery RETURNING id INTO target;
 IF target IS NULL THEN RETURN false; END IF;
 DELETE FROM replica.account_session WHERE account_id=target;
 RETURN true;
END $$;

REVOKE ALL ON FUNCTION replica.register_member(text,text,text,text,text,bytea),replica.open_session(uuid,text,bytea),
 replica.use_session(bytea),replica.close_session(bytea),replica.replace_password(uuid,text,text,bytea),
 replica.recover_account(text,bytea,text,bytea) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION replica.register_member(text,text,text,text,text,bytea),replica.open_session(uuid,text,bytea),
 replica.use_session(bytea),replica.close_session(bytea),replica.replace_password(uuid,text,text,bytea),
 replica.recover_account(text,bytea,text,bytea) TO "${backendLogin}";
-- Las versiones anteriores dejan de ser accesibles: permitían cambiar la contraseña sin cerrar sesiones.
REVOKE EXECUTE ON FUNCTION replica.register_account(text,text,text,text,text),
 replica.change_password(uuid,text,text) FROM "${backendLogin}";
