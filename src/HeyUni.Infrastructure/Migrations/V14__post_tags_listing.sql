-- El prototipo permitía filtrar por etiqueta, pero no mostraba cuáles tenía cada publicación.
-- Una sola consulta por página de resultados, en lugar de una por publicación.
CREATE FUNCTION replica.community_post_tags(p_actor uuid,p_community uuid,p_posts uuid[])
RETURNS TABLE(post_id uuid,id uuid,name text)
LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog,pg_temp AS $$
BEGIN
 PERFORM replica.require_community_member(p_actor,p_community);
 RETURN QUERY SELECT pt.post_id,t.id,t.name FROM replica.community_post_tag pt
 JOIN replica.community_post p ON p.id=pt.post_id AND p.status='ACTIVE'
 JOIN replica.community_tag t ON t.id=pt.tag_id AND t.active
 WHERE pt.community_id=p_community AND pt.post_id=ANY(p_posts) ORDER BY t.name,t.id;
END $$;
REVOKE ALL ON FUNCTION replica.community_post_tags(uuid,uuid,uuid[]) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION replica.community_post_tags(uuid,uuid,uuid[]) TO "${backendLogin}";
