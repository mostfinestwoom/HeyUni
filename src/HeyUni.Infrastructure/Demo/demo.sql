-- Datos ficticios. Identificadores estables para poder comprobarlos en las pruebas.
CREATE FUNCTION pg_temp.id(name text) RETURNS uuid LANGUAGE sql IMMUTABLE AS $$ SELECT md5('heyuni-demo:'||name)::uuid $$;

INSERT INTO replica.university(id,code,name) VALUES
 (pg_temp.id('aurora'),'DEMO-AURORA','Universidad Aurora'),
 (pg_temp.id('horizonte'),'DEMO-HORIZONTE','Universidad Horizonte');

INSERT INTO replica.student(id,university_id,alias)
SELECT pg_temp.id('student:'||s.name),pg_temp.id(s.university),s.alias FROM (VALUES
 ('alba','aurora','Alba Rivas'),('bruno','aurora','Bruno Salas'),('celia','horizonte','Celia Montes')) s(name,university,alias);
INSERT INTO replica.wallet(university_id,student_id) SELECT university_id,id FROM replica.student WHERE university_id IN (pg_temp.id('aurora'),pg_temp.id('horizonte'));

-- Diego y Elena participan sin matrícula: una cuenta no necesita vínculo académico. La contraseña se sustituye al cargar.
INSERT INTO replica.access_account(id,login_identifier,password_hash,university_id,student_id)
SELECT pg_temp.id('account:'||a.name),'demo.'||a.name,'pendiente',s.university_id,s.id
FROM (VALUES('alba'),('bruno'),('celia'),('diego'),('elena')) a(name)
LEFT JOIN replica.student s ON s.id=pg_temp.id('student:'||a.name);
UPDATE replica.account_profile p SET alias=v.alias,description=v.description,declared_university=v.university,declared_career=v.career,avatar=v.avatar
FROM (VALUES
 ('alba','Alba Rivas','Tercer año. Aprendo mejor explicando.','Universidad Aurora','Ingeniería en Sistemas','1-0-1-4-4-0'),
 ('bruno','Bruno Salas','Tutor de estructuras de datos.','Universidad Aurora','Ingeniería en Sistemas','0-2-0-1-1-1'),
 ('celia','Celia Montes','Me interesa la arquitectura de software.','Universidad Horizonte','Ingeniería de Software','3-4-1-2-2-2'),
 ('diego','Diego Paz','','Universidad Horizonte','Matemática','4-3-2-5-0-3'),
 ('elena','Elena Cruz','Bases de datos y café.',NULL,NULL,'5-1-0-3-3-4')) v(name,alias,description,university,career,avatar)
WHERE p.account_id=pg_temp.id('account:'||v.name);

-- Materias: las actividades obligatorias se crean antes de abrir la matrícula, que las congela.
INSERT INTO replica.subject(id,university_id,code,name)
SELECT pg_temp.id('subject:'||v.code),pg_temp.id(v.university),v.code,v.name FROM (VALUES
 ('aurora','PRO-201','Estructuras de datos'),('aurora','MAT-102','Matemática discreta'),('aurora','BDD-210','Bases de datos'),
 ('aurora','RED-201','Redes de computadoras'),('aurora','SEM-103','Seminario de investigación'),('horizonte','ARQ-301','Arquitectura de software'))
 v(university,code,name);
INSERT INTO replica.offering(id,university_id,subject_id,term_code,section_code)
SELECT pg_temp.id('offering:'||code),university_id,id,'2026-II','A' FROM replica.subject WHERE university_id IN (pg_temp.id('aurora'),pg_temp.id('horizonte'));

INSERT INTO replica.activity(id,university_id,offering_id,code,name,required)
SELECT pg_temp.id('activity:'||v.subject||v.code),o.university_id,o.id,v.code,v.name,v.required FROM (VALUES
 ('PRO-201','A1','Listas, pilas y colas',true),('PRO-201','A2','Árboles binarios de búsqueda',true),('PRO-201','A3','Tablas hash',true),
 ('PRO-201','A4','Proyecto: planificador de rutas',true),('PRO-201','E1','Lectura: árboles rojo-negro',false),
 ('MAT-102','A1','Lógica proposicional',true),('MAT-102','A2','Inducción matemática',true),('MAT-102','A3','Teoría de grafos',true),
 ('BDD-210','A1','Modelo entidad-relación',true),('BDD-210','A2','Normalización hasta 3FN',true),
 ('BDD-210','A3','Transacciones y bloqueos',true),('BDD-210','A4','Índices y planes de ejecución',true),('BDD-210','A5','Proyecto final',true),
 ('RED-201','A1','Modelo OSI y TCP/IP',true),('RED-201','A2','Direccionamiento y subredes',true),('RED-201','A3','Laboratorio de enrutamiento',true),
 ('SEM-103','E1','Cómo leer un artículo científico',false),
 ('ARQ-301','A1','Atributos de calidad',true),('ARQ-301','A2','Registro de decisiones',true)) v(subject,code,name,required)
JOIN replica.offering o ON o.id=pg_temp.id('offering:'||v.subject);

SELECT set_config('replica.university_id',pg_temp.id(v.university)::text,true),replica.open_enrollment(pg_temp.id('offering:'||v.subject))
FROM (VALUES('aurora','PRO-201'),('aurora','MAT-102'),('aurora','BDD-210'),('aurora','RED-201'),('aurora','SEM-103')) v(university,subject);
SELECT set_config('replica.university_id',pg_temp.id('horizonte')::text,true);
SELECT replica.open_enrollment(pg_temp.id('offering:ARQ-301'));

INSERT INTO replica.enrollment(university_id,student_id,offering_id)
SELECT o.university_id,pg_temp.id('student:'||v.student),o.id FROM (VALUES
 ('alba','PRO-201'),('alba','MAT-102'),('alba','BDD-210'),('alba','RED-201'),('alba','SEM-103'),
 ('bruno','PRO-201'),('bruno','RED-201'),('celia','ARQ-301')) v(student,subject) JOIN replica.offering o ON o.id=pg_temp.id('offering:'||v.subject);
INSERT INTO replica.activity_completion(university_id,student_id,offering_id,activity_id)
SELECT o.university_id,pg_temp.id('student:'||v.student),o.id,pg_temp.id('activity:'||v.subject||v.code) FROM (VALUES
 ('alba','PRO-201','A1'),('alba','PRO-201','A2'),('alba','PRO-201','A3'),
 ('alba','MAT-102','A1'),('alba','MAT-102','A2'),('alba','MAT-102','A3'),
 ('alba','BDD-210','A1'),('alba','BDD-210','A2'),
 ('bruno','PRO-201','A1'),('celia','ARQ-301','A1')) v(student,subject,code) JOIN replica.offering o ON o.id=pg_temp.id('offering:'||v.subject);

-- Logros, puntos y tienda.
INSERT INTO replica.merit_definition(id,university_id,code,kind,scope,title)
SELECT pg_temp.id('merit:'||v.code),pg_temp.id('aurora'),v.code,v.kind,v.scope,v.title FROM (VALUES
 ('PRIMERA','BADGE','PERMANENT','Primera actividad completada'),
 ('MITAD','ACHIEVEMENT','OFFERING','Media materia superada'),
 ('COMPLETA','ACHIEVEMENT','OFFERING','Materia completada')) v(code,kind,scope,title);
SELECT set_config('replica.university_id',pg_temp.id('aurora')::text,true);
SELECT replica.award_merit(pg_temp.id('student:alba'),pg_temp.id('merit:'||v.merit),pg_temp.id('offering:'||v.subject),v.source,v.points)
FROM (VALUES
 ('PRIMERA','MAT-102','alba:primera',50),('MITAD','MAT-102','alba:mat-102:mitad',100),('COMPLETA','MAT-102','alba:mat-102:completa',200),
 ('MITAD','PRO-201','alba:pro-201:mitad',100)) v(merit,subject,source,points);
INSERT INTO replica.store_item(id,university_id,sku,name,points_price,stock)
SELECT pg_temp.id('item:'||v.sku),pg_temp.id('aurora'),v.sku,v.name,v.price,v.stock FROM (VALUES
 ('PEGATINAS','Juego de pegatinas',40,60),('CUADERNO','Cuaderno de laboratorio',120,25),('IMPRESION','Cien impresiones en biblioteca',150,40),
 ('TERMO','Termo de la facultad',300,8),('SUDADERA','Sudadera universitaria',900,3)) v(sku,name,price,stock);

-- Comunidades.
INSERT INTO replica.community(id,slug,name,description,rules,open_join)
SELECT pg_temp.id('community:'||v.slug),v.slug,v.name,v.description,v.rules,v.open FROM (VALUES
 ('estructuras-de-datos','Estructuras de datos','Dudas de árboles, grafos y complejidad, de cualquier universidad.','Explica qué intentaste. No publiques soluciones completas de tareas vigentes.',true),
 ('proyecto-de-curso','Proyecto de curso: bases de datos','Coordinación del proyecto final.','Solo integrantes del equipo.',false),
 ('algebra-y-calculo','Álgebra y cálculo','Ejercicios resueltos paso a paso.','Respeto y participación constructiva.',true),
 ('vida-universitaria','Vida universitaria','Becas, trámites y consejos entre universidades.','Comparte fuentes oficiales cuando hables de fechas.',true)) v(slug,name,description,rules,open);
INSERT INTO replica.community_membership(community_id,account_id,role)
SELECT pg_temp.id('community:'||v.slug),pg_temp.id('account:'||v.name),v.role FROM (VALUES
 ('estructuras-de-datos','bruno','ADMIN'),('estructuras-de-datos','alba','MODERATOR'),('estructuras-de-datos','celia','MEMBER'),
 ('estructuras-de-datos','diego','MEMBER'),('estructuras-de-datos','elena','MEMBER'),
 ('proyecto-de-curso','alba','ADMIN'),('proyecto-de-curso','bruno','MEMBER'),('proyecto-de-curso','elena','MEMBER'),
 ('algebra-y-calculo','diego','ADMIN'),('algebra-y-calculo','celia','MEMBER'),('vida-universitaria','celia','ADMIN')) v(slug,name,role);
INSERT INTO replica.community_academic_link SELECT pg_temp.id('community:estructuras-de-datos'),pg_temp.id('offering:PRO-201');
INSERT INTO replica.community_tag(id,community_id,name)
SELECT pg_temp.id('tag:'||v.name),pg_temp.id('community:estructuras-de-datos'),v.name FROM (VALUES('Árboles'),('Grafos'),('Complejidad')) v(name);

INSERT INTO replica.community_post(id,community_id,author_account_id,request_key,title,body,created_at)
SELECT pg_temp.id('post:'||v.post),pg_temp.id('community:'||v.slug),pg_temp.id('account:'||v.author),pg_temp.id('request:'||v.post),v.title,v.body,now()-v.age::interval FROM (VALUES
 ('avl','estructuras-de-datos','bruno','Guía corta: cuándo rota un árbol AVL','Después de insertar, sube desde la hoja y compara alturas. Si la diferencia llega a 2, hay cuatro casos: izquierda-izquierda, derecha-derecha y los dos cruzados. Los cruzados necesitan dos rotaciones.','6 days'),
 ('hash','estructuras-de-datos','bruno','Por qué una tabla hash no siempre es O(1)','El promedio es constante si la función reparte bien. Con muchas colisiones, cada búsqueda recorre una lista y se vuelve lineal. Por eso se redimensiona al superar cierto factor de carga.','4 days'),
 ('lista','estructuras-de-datos','alba','¿Por qué mi árbol binario se comporta como una lista?','Inserto datos que ya vienen ordenados y la búsqueda se vuelve lenta. ¿Debo mezclarlos antes o hay una forma de que el árbol se corrija solo?','2 days'),
 ('dijkstra','estructuras-de-datos','celia','Dijkstra con pesos negativos','Mi recorrido da un camino más largo que el real cuando una arista tiene peso negativo. ¿Es un error mío o del algoritmo?','20 hours'),
 ('anuncio','estructuras-de-datos','diego','Vendo resúmenes para el examen','Escríbeme por privado y te paso los precios.','3 hours'),
 ('reparto','proyecto-de-curso','alba','Reparto de tareas para la entrega','Propongo: Bruno el modelo, Elena las consultas y yo los índices. ¿Alguien prefiere otra parte?','1 day'),
 ('limites','algebra-y-calculo','diego','Límites que parecen 0/0','Antes de usar L''Hôpital, intenta factorizar. En muchos ejercicios el término problemático se cancela.','3 days'),
 ('becas','vida-universitaria','celia','Documentos que conviene tener listos para una beca','Historial de notas, constancia de matrícula y una carta de motivación de una página.','5 days'))
 v(post,slug,author,title,body,age);
INSERT INTO replica.community_post_tag(community_id,post_id,tag_id)
SELECT pg_temp.id('community:estructuras-de-datos'),pg_temp.id('post:'||v.post),pg_temp.id('tag:'||v.tag)
FROM (VALUES('avl','Árboles'),('hash','Complejidad'),('lista','Árboles'),('lista','Complejidad'),('dijkstra','Grafos')) v(post,tag);

INSERT INTO replica.community_comment(id,post_id,author_account_id,body,created_at)
SELECT pg_temp.id('comment:'||v.comment),pg_temp.id('post:'||v.post),pg_temp.id('account:'||v.author),v.body,now()-v.age::interval FROM (VALUES
 ('c1','lista','bruno','Porque nunca se equilibra: cada dato nuevo va a la derecha del anterior. Un AVL o un rojo-negro rotan solos.','40 hours'),
 ('c2','lista','elena','Mezclar los datos ayuda, pero no lo garantiza. Mira la guía de AVL que publicó Bruno.','30 hours'),
 ('c3','dijkstra','bruno','Es del algoritmo: da por definitivo cada nodo que visita. Con pesos negativos usa Bellman-Ford.','18 hours'),
 ('c4','reparto','elena','De acuerdo con las consultas.','20 hours')) v(comment,post,author,body,age);

INSERT INTO replica.post_vote(post_id,account_id,value)
SELECT pg_temp.id('post:'||v.post),pg_temp.id('account:'||voter),v.value FROM (VALUES
 ('avl',ARRAY['celia','diego','elena'],1),('hash',ARRAY['celia','diego','elena'],1),('lista',ARRAY['bruno','celia','elena'],1),
 ('dijkstra',ARRAY['bruno','diego'],1),('anuncio',ARRAY['bruno','celia'],-1),('reparto',ARRAY['bruno'],1)) v(post,voters,value),unnest(v.voters) voter;
-- Un reporte pendiente, para que la moderación tenga algo que resolver.
SELECT replica.report_community_content(pg_temp.id('account:celia'),pg_temp.id('community:estructuras-de-datos'),pg_temp.id('post:anuncio'),NULL,'Publicidad: la comunidad es para resolver dudas.');
SELECT set_config('replica.university_id','',true);
