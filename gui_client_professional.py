import customtkinter as ctk
from tkinter import messagebox, filedialog
import grpc
import os
import io
import datetime
from dotenv import load_dotenv
from PIL import Image

from generated import user_pb2, user_pb2_grpc

# --- الإعدادات ---
load_dotenv()
PORT = os.getenv("GRPC_PORT", "50051")
SERVER_ADDRESS = f"localhost:{PORT}"
THUMBNAIL_SIZE = (150, 150)

# --- إعداد المظهر ---
ctk.set_appearance_mode("dark")
ctk.set_default_color_theme("blue")

class ProfessionalApp(ctk.CTk):
    def __init__(self):
        super().__init__()

        self.title("لوحة تحكم المستخدمين الإحترافية")
        self.geometry("1100x720")

        self.channel = grpc.insecure_channel(SERVER_ADDRESS)
        self.stub = user_pb2_grpc.UserServiceStub(self.channel)
        
        self.selected_user = None
        self.image_data = None
        
        # ## تعديل لدعم العربية: تبديل أوزان الأعمدة ##
        self.grid_columnconfigure(0, weight=1) # النموذج يأخذ المساحة الأكبر
        self.grid_columnconfigure(1, weight=0) # الشريط الجانبي يأخذ مساحة ثابتة
        self.grid_rowconfigure(0, weight=1)

        self.create_widgets()
        self.refresh_user_list()

    def create_widgets(self):
        # ## تعديل لدعم العربية: وضع الشريط الجانبي في العمود 1 (على اليسار) ##
        sidebar_frame = ctk.CTkFrame(self, width=250, corner_radius=0)
        sidebar_frame.grid(row=0, column=1, rowspan=4, sticky="nsew")
        sidebar_frame.grid_rowconfigure(1, weight=1)
        
        logo_label = ctk.CTkLabel(sidebar_frame, text="قائمة المستخدمين", font=ctk.CTkFont(size=20, weight="bold"))
        logo_label.grid(row=0, column=0, padx=20, pady=(20, 10))
        
        self.user_list_frame = ctk.CTkScrollableFrame(sidebar_frame, label_text="")
        self.user_list_frame.grid(row=1, column=0, padx=10, pady=10, sticky="nsew")
        
        refresh_button = ctk.CTkButton(sidebar_frame, text="🔄 تحديث القائمة", command=self.refresh_user_list)
        refresh_button.grid(row=2, column=0, padx=20, pady=10)

        # ## تعديل لدعم العربية: وضع النموذج في العمود 0 (على اليمين) ##
        form_frame = ctk.CTkFrame(self, fg_color="transparent")
        form_frame.grid(row=0, column=0, padx=20, pady=20, sticky="nsew")
        form_frame.grid_columnconfigure(0, weight=1)

        image_frame = ctk.CTkFrame(form_frame)
        image_frame.grid(row=0, column=0, columnspan=2, pady=10, sticky="n")
        self.image_label = ctk.CTkLabel(image_frame, text="", corner_radius=10)
        self.display_image(None)
        self.image_label.pack(padx=10, pady=10)
        browse_button = ctk.CTkButton(image_frame, text="اختر صورة...", command=self.browse_image, width=150)
        browse_button.pack(padx=10, pady=(0, 10))

        fields_frame = ctk.CTkFrame(form_frame)
        fields_frame.grid(row=1, column=0, columnspan=2, pady=10, sticky="ew")
        # ## تعديل لدعم العربية: تبديل أعمدة الحقول والنصوص ##
        fields_frame.grid_columnconfigure(0, weight=1) # الحقل يأخذ المساحة الأكبر
        fields_frame.grid_columnconfigure(1, weight=0) # النص يأخذ مساحة ثابتة

        # ## إصلاح حقل ID: إضافة حقل ID إلى القاموس ##
        fields = {
            "id": ("ID (للقراءة فقط):", "readonly"), 
            "username": ("اسم المستخدم:", "normal"),
            "password": ("كلمة المرور:", "normal"), 
            "full_name": ("الاسم الكامل:", "normal"),
            "email": ("البريد الإلكتروني:", "normal")
        }
        
        for i, (key, (label_text, state)) in enumerate(fields.items()):
            label = ctk.CTkLabel(fields_frame, text=label_text, anchor="e")
            # ## تعديل لدعم العربية: وضع النص في العمود 1 (على اليمين) ##
            label.grid(row=i, column=1, padx=10, pady=10, sticky="ew")
            
            entry = ctk.CTkEntry(fields_frame, state=state, width=300, justify='right') # محاذاة النص لليمين
            if key == "password": entry.configure(show="*")
            # ## تعديل لدعم العربية: وضع الحقل في العمود 0 (على اليسار) ##
            entry.grid(row=i, column=0, padx=10, pady=10, sticky="ew")
            setattr(self, f"{key}_entry", entry)
        
        self.active_var = ctk.BooleanVar()
        self.active_check = ctk.CTkCheckBox(fields_frame, text="الحساب نشط", variable=self.active_var, onvalue=True, offvalue=False)
        self.active_check.grid(row=len(fields), column=0, padx=10, pady=10, sticky="e")

        button_frame = ctk.CTkFrame(form_frame, fg_color="transparent")
        button_frame.grid(row=2, column=0, columnspan=2, pady=20)
        
        # الأزرار (يمكن ترتيبها كما تريد)
        self.clear_button = ctk.CTkButton(button_frame, text="مسح الحقول", command=self.clear_form, fg_color="grey")
        self.clear_button.grid(row=0, column=0, padx=10)
        self.delete_button = ctk.CTkButton(button_frame, text="حذف المستخدم المحدد", command=self.delete_user, fg_color="#D32F2F", hover_color="#B71C1C")
        self.delete_button.grid(row=0, column=1, padx=10)
        self.update_button = ctk.CTkButton(button_frame, text="تحديث المستخدم المحدد", command=self.update_user)
        self.update_button.grid(row=0, column=2, padx=10)
        self.add_button = ctk.CTkButton(button_frame, text="إضافة مستخدم جديد", command=self.add_user)
        self.add_button.grid(row=0, column=3, padx=10)

    def refresh_user_list(self):
        try:
            for widget in self.user_list_frame.winfo_children():
                widget.destroy()
            response = self.stub.GetAllUsers(user_pb2.GetAllUsersRequest())
            for user in response.users:
                status_color = "green" if user.is_active else "red"
                user_entry_text = f"{user.username}\n({user.full_name})"
                user_button = ctk.CTkButton(
                    self.user_list_frame, text=user_entry_text,
                    fg_color=status_color, command=lambda u=user: self.select_user(u)
                )
                user_button.pack(fill="x", padx=5, pady=5)
        except grpc.RpcError as e:
            messagebox.showerror("خطأ في الاتصال", f"لا يمكن جلب قائمة المستخدمين:\n{e.details()}")

    def select_user(self, user):
        self.selected_user = user
        self.clear_form(clear_selection=False)
        
        # ## إصلاح حقل ID: تعبئة الحقل بالبيانات ##
        self.id_entry.insert(0, str(user.id))
        
        self.username_entry.insert(0, user.username)
        self.password_entry.insert(0, "********")
        self.password_entry.configure(state="disabled")
        self.full_name_entry.insert(0, user.full_name)
        self.email_entry.insert(0, user.email)
        self.active_var.set(user.is_active)
        self.display_image(user.profile_image)

    def clear_form(self, clear_selection=True):
        if clear_selection: self.selected_user = None
        for entry in [self.id_entry, self.username_entry, self.password_entry, self.full_name_entry, self.email_entry]:
            entry.configure(state="normal")
            entry.delete(0, "end")
        self.id_entry.configure(state="readonly")
        self.password_entry.configure(show="*")
        self.active_var.set(False)
        self.image_data = None
        self.display_image(None)

    def display_image(self, image_data):
        try:
            img = Image.open(io.BytesIO(image_data)) if image_data else Image.new('RGB', THUMBNAIL_SIZE, '#333333')
            photo_image = ctk.CTkImage(light_image=img, dark_image=img, size=THUMBNAIL_SIZE)
            self.image_label.configure(image=photo_image)
        except Exception as e: print(f"Error displaying image: {e}")
    
    # --- باقي الدوال (add_user, update_user, etc.) لم تتغير ---
    def browse_image(self):
        filepath = filedialog.askopenfilename(filetypes=[("Image Files", "*.png *.jpg *.jpeg")])
        if not filepath: return
        with open(filepath, "rb") as f: self.image_data = f.read()
        self.display_image(self.image_data)

    def add_user(self):
        try:
            request = user_pb2.CreateUserRequest(
                username=self.username_entry.get(), password=self.password_entry.get(),
                full_name=self.full_name_entry.get(), email=self.email_entry.get(),
                profile_image=self.image_data or b""
            )
            self.stub.CreateUser(request)
            messagebox.showinfo("نجاح", "تمت إضافة المستخدم بنجاح.")
            self.clear_form(); self.refresh_user_list()
        except grpc.RpcError as e: messagebox.showerror("خطأ", f"فشلت عملية الإضافة:\n{e.details()}")

    def update_user(self):
        if not self.selected_user: return messagebox.showwarning("تنبيه", "الرجاء تحديد مستخدم من القائمة أولاً.")
        try:
            request = user_pb2.UpdateUserRequest(
                id=self.selected_user.id, full_name=self.full_name_entry.get(),
                email=self.email_entry.get(), is_active=self.active_var.get(),
                profile_image=self.image_data or b""
            )
            self.stub.UpdateUser(request)
            messagebox.showinfo("نجاح", "تم تحديث البيانات بنجاح.")
            self.clear_form(); self.refresh_user_list()
        except grpc.RpcError as e: messagebox.showerror("خطأ", f"فشل التحديث:\n{e.details()}")

    def delete_user(self):
        if not self.selected_user: return messagebox.showwarning("تنبيه", "الرجاء تحديد مستخدم من القائمة أولاً.")
        if messagebox.askyesno("تأكيد الحذف", f"هل أنت متأكد من حذف المستخدم '{self.selected_user.username}'؟"):
            try:
                self.stub.DeleteUser(user_pb2.DeleteUserRequest(id=self.selected_user.id))
                messagebox.showinfo("نجاح", "تم حذف المستخدم.")
                self.clear_form(); self.refresh_user_list()
            except grpc.RpcError as e: messagebox.showerror("خطأ", f"فشل الحذف:\n{e.details()}")


if __name__ == "__main__":
    app = ProfessionalApp()
    app.mainloop()