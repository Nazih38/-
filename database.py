import sqlite3
import os
from dotenv import load_dotenv

load_dotenv()
DATABASE_NAME = os.getenv("DATABASE_NAME", "users.db")

def init_db():
    conn = sqlite3.connect(DATABASE_NAME)
    cursor = conn.cursor()
    cursor.execute("""
        CREATE TABLE IF NOT EXISTS users (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            username TEXT NOT NULL UNIQUE,
            email TEXT NOT NULL UNIQUE,
            full_name TEXT NOT NULL,
            hashed_password TEXT NOT NULL,
            is_active BOOLEAN NOT NULL DEFAULT 1,
            created_at TEXT NOT NULL,
            profile_image_path TEXT
        )
    """)
    conn.commit()
    conn.close()
    print(f"Database '{DATABASE_NAME}' and table 'users' initialized successfully.")

if __name__ == '__main__':
    init_db()