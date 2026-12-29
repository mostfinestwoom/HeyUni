-- Agregar a alguien por su identificador revelaba su alias. Con el carnet como identificador, cualquiera podría crear una
-- comunidad, probar números y averiguar quién está detrás de cada alias. Ahora se entra con un enlace y por decisión propia.
ALTER TABLE replica.community ADD COLUMN invite_code text UNIQUE;

-- Devuelve el código vigente. Renovarlo invalida el enlace anterior.
CREATE FUNCTION replica.community_invitation(p_actor uuid,p_community uuid,p_renew boolean) RETURNS text
LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
DECLARE code text;
BEGIN
 PERFORM replica.require_community_admin(p_actor,p_community);
 UPDATE replica.community SET invite_code=replace(gen_random_uuid()::text,'-','')
 WHERE id=p_community AND (p_renew OR invite_code IS NULL);
 SELECT invite_code INTO code FROM replica.community WHERE id=p_community;
 RETURN code;
END $$;

CREATE FUNCTION replica.accept_invitation(p_actor uuid,p_code text) RETURNS uuid
LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
DECLARE target uuid;
BEGIN
 SELECT id INTO target FROM replica.community WHERE invite_code=p_code AND active FOR SHARE;
 IF target IS NULL THEN RAISE EXCEPTION USING ERRCODE='P1404',MESSAGE='invitation_unavailable'; END IF;
 INSERT INTO replica.community_membership(community_id,account_id)
 SELECT target,a.id FROM replica.access_account a WHERE a.id=p_actor AND a.enabled ON CONFLICT DO NOTHING;
 -- Un enlace no devuelve el acceso a quien fue retirado o suspendido.
 PERFORM replica.require_community_member(p_actor,target);
 RETURN target;
END $$;

REVOKE ALL ON FUNCTION replica.community_invitation(uuid,uuid,boolean),replica.accept_invitation(uuid,text) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION replica.community_invitation(uuid,uuid,boolean),replica.accept_invitation(uuid,text) TO "${backendLogin}";
