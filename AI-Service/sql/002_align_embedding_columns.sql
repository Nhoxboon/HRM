ALTER TABLE ai.tbl_ai_face_embedding
    ALTER COLUMN person_id TYPE varchar(100),
    ALTER COLUMN created_at SET NOT NULL,
    ALTER COLUMN updated_at SET NOT NULL;
