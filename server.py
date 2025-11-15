import grpc
from concurrent import futures
import sqlite3
import re
import os
import logging
from dotenv import load_dotenv

from generated import user_pb2, user_pb2_grpc
from repository import UserRepository
import database

load_dotenv()
PORT = os.getenv("GRPC_PORT", "50051")
DATABASE_NAME = os.getenv("DATABASE_NAME", "users.db")

logging.basicConfig(level=logging.INFO, format='%(asctime)s - %(levelname)s - %(message)s')

def is_valid_email(email):
    return re.match(r"[^@]+@[^@]+\.[^@]+", email)

class UserServiceServicer(user_pb2_grpc.UserServiceServicer):
    def __init__(self):
        self.repo = UserRepository(db_name=DATABASE_NAME)

    def CreateUser(self, request, context):
        logging.info(f"CreateUser request for username: {request.username}")
        if not all([request.username.strip(), request.password, request.full_name.strip(), request.email.strip()]):
            context.set_code(grpc.StatusCode.INVALID_ARGUMENT)
            context.set_details("Username, password, full name, and email are required.")
            return user_pb2.UserResponse()
        
        try:
            user = self.repo.create(request.username, request.password, request.full_name, request.email, request.profile_image)
            logging.info(f"User created with ID: {user.id}")
            return user_pb2.UserResponse(user=user)
        except sqlite3.IntegrityError as e:
            msg = f"A user with this username or email already exists."
            logging.warning(msg)
            context.set_code(grpc.StatusCode.ALREADY_EXISTS)
            context.set_details(msg)
            return user_pb2.UserResponse()

    def GetUser(self, request, context):
        logging.info(f"GetUser request for ID: {request.id}")
        user = self.repo.get_by_id(request.id)
        if user:
            return user_pb2.UserResponse(user=user)
        else:
            context.set_code(grpc.StatusCode.NOT_FOUND)
            context.set_details(f"User with ID {request.id} not found.")
            return user_pb2.UserResponse()

    def GetAllUsers(self, request, context):
        logging.info("GetAllUsers request.")
        users = self.repo.get_all()
        return user_pb2.UserListResponse(users=users)

    def UpdateUser(self, request, context):
        logging.info(f"UpdateUser request for ID: {request.id}")
        if not all([request.full_name.strip(), request.email.strip()]):
            context.set_code(grpc.StatusCode.INVALID_ARGUMENT)
            context.set_details("Full name and email cannot be empty.")
            return user_pb2.UserResponse()
        try:
            updated_user = self.repo.update(request.id, request.full_name, request.email, request.is_active, request.profile_image)
            if updated_user:
                return user_pb2.UserResponse(user=updated_user)
            else:
                context.set_code(grpc.StatusCode.NOT_FOUND)
                context.set_details(f"User with ID {request.id} not found for update.")
                return user_pb2.UserResponse()
        except sqlite3.IntegrityError:
            context.set_code(grpc.StatusCode.ALREADY_EXISTS)
            context.set_details("Update failed: Another user with this email already exists.")
            return user_pb2.UserResponse()

    def DeleteUser(self, request, context):
        logging.info(f"DeleteUser request for ID: {request.id}")
        if self.repo.delete(request.id):
            return user_pb2.SuccessResponse(success=True, message="User deleted successfully.")
        else:
            context.set_code(grpc.StatusCode.NOT_FOUND)
            context.set_details(f"User with ID {request.id} not found for deletion.")
            return user_pb2.SuccessResponse(success=False, message="User not found.")

def serve():
    database.init_db()
    server = grpc.server(futures.ThreadPoolExecutor(max_workers=10))
    user_pb2_grpc.add_UserServiceServicer_to_server(UserServiceServicer(), server)
    server.add_insecure_port(f'[::]:{PORT}')
    logging.info(f"Server starting on port {PORT}...")
    server.start()
    server.wait_for_termination()

if __name__ == '__main__':
    serve()