import sqlite3
import hashlib
import datetime
import os
import uuid
from typing import List, Optional
from generated import user_pb2

UPLOADS_DIR = "uploads"

class UserRepository:
    def __init__(self, db_name: str):
        self.db_name = db_name
        os.makedirs(UPLOADS_DIR, exist_ok=True)

    def _get_connection(self):
        return sqlite3.connect(self.db_name)

    def _hash_password(self, password: str) -> str:
        return hashlib.sha256(password.encode('utf-8')).hexdigest()

    def _save_image(self, image_data: bytes) -> Optional[str]:
        if not image_data:
            return None
        filename = f"{uuid.uuid4()}.png"
        filepath = os.path.join(UPLOADS_DIR, filename)
        with open(filepath, "wb") as f:
            f.write(image_data)
        return filepath

    def _get_user_from_row(self, row) -> user_pb2.User:
        image_bytes = b""
        image_path = row[6]
        if image_path and os.path.exists(image_path):
            try:
                with open(image_path, "rb") as f:
                    image_bytes = f.read()
            except IOError as e:
                print(f"Could not read image file: {image_path}, Error: {e}")

        return user_pb2.User(
            id=row[0], username=row[1], full_name=row[2], email=row[3],
            is_active=bool(row[4]), created_at=row[5], profile_image=image_bytes
        )

    def create(self, username: str, password: str, full_name: str, email: str, image_data: bytes) -> user_pb2.User:
        hashed_pw = self._hash_password(password)
        created_time = datetime.datetime.now(datetime.timezone.utc).isoformat()
        image_path = self._save_image(image_data)
        
        with self._get_connection() as conn:
            cursor = conn.cursor()
            cursor.execute(
                "INSERT INTO users (username, email, full_name, hashed_password, is_active, created_at, profile_image_path) VALUES (?, ?, ?, ?, ?, ?, ?)",
                (username, email, full_name, hashed_pw, True, created_time, image_path)
            )
            user_id = cursor.lastrowid
            conn.commit()
            return self.get_by_id(user_id)

    def get_by_id(self, user_id: int) -> Optional[user_pb2.User]:
        with self._get_connection() as conn:
            cursor = conn.cursor()
            cursor.execute("SELECT id, username, full_name, email, is_active, created_at, profile_image_path FROM users WHERE id = ?", (user_id,))
            row = cursor.fetchone()
            return self._get_user_from_row(row) if row else None

    def get_all(self) -> List[user_pb2.User]:
        with self._get_connection() as conn:
            cursor = conn.cursor()
            cursor.execute("SELECT id, username, full_name, email, is_active, created_at, profile_image_path FROM users")
            rows = cursor.fetchall()
            return [self._get_user_from_row(row) for row in rows]

    def update(self, user_id: int, full_name: str, email: str, is_active: bool, image_data: bytes) -> Optional[user_pb2.User]:
        params = [full_name, email, is_active]
        update_clauses = ["full_name = ?", "email = ?", "is_active = ?"]
        
        if image_data:
            new_image_path = self._save_image(image_data)
            update_clauses.append("profile_image_path = ?")
            params.append(new_image_path)

        params.append(user_id)
        
        with self._get_connection() as conn:
            cursor = conn.cursor()
            cursor.execute(f"UPDATE users SET {', '.join(update_clauses)} WHERE id = ?", tuple(params))
            conn.commit()
            return self.get_by_id(user_id) if cursor.rowcount > 0 else None

    def delete(self, user_id: int) -> bool:
        with self._get_connection() as conn:
            cursor = conn.cursor()
            cursor.execute("SELECT profile_image_path FROM users WHERE id = ?", (user_id,))
            row = cursor.fetchone()
            if row and row[0] and os.path.exists(row[0]):
                os.remove(row[0])

            cursor.execute("DELETE FROM users WHERE id = ?", (user_id,))
            conn.commit()
            return cursor.rowcount > 0