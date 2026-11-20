CREATE ROLE hrm_ai_service NOLOGIN NOINHERIT;

CREATE SCHEMA ai;
REVOKE ALL ON SCHEMA ai FROM PUBLIC, anon, authenticated, service_role;
GRANT USAGE ON SCHEMA ai TO hrm_ai_service;

CREATE TABLE ai.tbl_ai_face_embedding (
    id uuid PRIMARY KEY,
    person_id varchar(36) NOT NULL,
    embedding_vector double precision[] NOT NULL,
    image_object_key varchar(512),
    image_url text,
    is_active boolean NOT NULL,
    model_version varchar(50) NOT NULL,
    angle varchar(20),
    created_at timestamp without time zone,
    updated_at timestamp without time zone
);

CREATE INDEX ix_ai_face_embedding_person_id ON ai.tbl_ai_face_embedding (person_id);

ALTER TABLE ai.tbl_ai_face_embedding ENABLE ROW LEVEL SECURITY;
REVOKE ALL ON ai.tbl_ai_face_embedding FROM PUBLIC, anon, authenticated, service_role;
GRANT SELECT, INSERT, UPDATE ON ai.tbl_ai_face_embedding TO hrm_ai_service;

CREATE POLICY ai_face_embedding_select ON ai.tbl_ai_face_embedding
    FOR SELECT TO hrm_ai_service USING (true);
CREATE POLICY ai_face_embedding_insert ON ai.tbl_ai_face_embedding
    FOR INSERT TO hrm_ai_service WITH CHECK (true);
CREATE POLICY ai_face_embedding_update ON ai.tbl_ai_face_embedding
    FOR UPDATE TO hrm_ai_service USING (true) WITH CHECK (true);
