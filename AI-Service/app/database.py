# -*- coding: utf-8 -*-
"""
Database configuration - PostgreSQL via SQLAlchemy
"""

import os
from pathlib import Path

from sqlalchemy import MetaData, create_engine, select
from sqlalchemy.orm import declarative_base, sessionmaker
from dotenv import load_dotenv

# Biến môi trường triển khai được ưu tiên hơn tệp .env dùng khi chạy local.
load_dotenv(Path(__file__).resolve().parents[1] / ".env")
DATABASE_URL = os.getenv("DATABASE_URL")

if not DATABASE_URL:
    raise RuntimeError("Cần cấu hình DATABASE_URL cho AI Service trong biến môi trường hoặc AI-Service/.env.")

engine = create_engine(DATABASE_URL, pool_pre_ping=True)
SessionLocal = sessionmaker(autocommit=False, autoflush=False, bind=engine)

Base = declarative_base(metadata=MetaData(schema="ai"))


def get_db():
    """Dependency injection cho FastAPI"""
    db = SessionLocal()
    try:
        yield db
    finally:
        db.close()


def check_database():
    """Kiểm tra bảng AI đã được cấp quyền trước khi nhận request."""
    from app.models.face_embedding import FaceEmbedding

    with engine.connect() as connection:
        connection.execute(select(FaceEmbedding.id).limit(0))
