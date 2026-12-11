# HRM-AI

HRM-AI quản lý phòng ban, nhân viên, hợp đồng, tuyển dụng, lịch làm việc, chấm công và tính lương. Đây là bản chuyển backend nghiệp vụ sang **ASP.NET Core 10, EF Core và PostgreSQL trên Supabase**. Giao diện React dùng một Gateway YARP để gọi HR API và dịch vụ AI.

## Kiến trúc

| Thành phần | Thư mục | Cổng local | Trách nhiệm |
| --- | --- | --- | --- |
| React, TypeScript và Vite | `frontend/` | `5173` | Giao diện nhân sự, chấm công và lương |
| ASP.NET Core và YARP | `api-gateway/` | `9000` | Định tuyến `/api/v1/hr/…` đến HR API và `/api/v1/ai/…` đến FastAPI |
| ASP.NET Core, EF Core và Npgsql | `backend/` | `5108` | JWT, phân quyền Admin/HR/Manager/Employee, nghiệp vụ HR và EF migrations cho schema `hrm` |
| Python và FastAPI | `AI-Service/` | `8000` | Đăng ký khuôn mặt và xác minh chấm công qua camera |

HR API đi theo luồng **Controller → Service → Repository → EF Core → PostgreSQL**. Service xử lý quy tắc nghiệp vụ và chọn phạm vi transaction. Repository thực thi truy vấn. Unit of work và các repository trong cùng request hoặc lượt xử lý nền dùng chung một `HrmDbContext`. [Đăng ký repository](backend/backend-dotnet/Repositories/RepositoryRegistration.cs) · [Unit of work](backend/backend-dotnet/Repositories/HrmUnitOfWork.cs)

FastAPI dùng **RetinaFace** để phát hiện khuôn mặt, **ArcFace** để tạo vector 512 chiều và **Silent-Face-Anti-Spoofing** để kiểm tra giả mạo khi chấm công. Model chạy trong dịch vụ Python và không yêu cầu API key AI bên ngoài. RabbitMQ chuyển sự kiện giữa FastAPI và HR API. MinIO lưu tệp và ảnh. Email lương đi qua outbox PostgreSQL rồi được gửi bằng SMTP khi bật cấu hình. [Mã nhận diện](AI-Service/app/services/face_recognition.py) · [Mã chống giả mạo](AI-Service/app/services/anti_spoof.py)

HR API có tác vụ đánh dấu vắng theo giờ Việt Nam, ghi người tạo và người sửa cho dữ liệu nghiệp vụ mới, và hỗ trợ lọc hồ sơ khuôn mặt bằng `isActive` và `modelVersion`. [Tác vụ chấm công](backend/backend-dotnet/Services/AttendanceAbsenceWorker.cs) · [Audit người thao tác](backend/backend-dotnet/Data/HrmDbContext.cs) · [Tìm kiếm khuôn mặt](backend/backend-dotnet/Services/FaceRegistrationService.cs)

## Chạy local

Cần .NET 10 SDK, Node.js với npm và một database PostgreSQL dành cho phát triển. Dùng Rider để chạy cấu hình Compound có sẵn. Python, RabbitMQ, MinIO và SMTP được cấu hình khi cần thử các tính năng tương ứng.

### 1. Cấu hình và khởi động .NET

Trong Rider, mở [solution HR API + Gateway](backend/backend-dotnet.slnx) từ thư mục `backend/`. Lưu cấu hình trong **.NET User Secrets** của đúng project.

| Project | Cấu hình |
| --- | --- |
| HR API | `ConnectionStrings:HrmDatabase`, `Jwt:SigningKey` |
| Gateway | Cùng `Jwt:SigningKey` với HR API |
| Cả hai | Nếu đặt riêng `Jwt:Issuer` hoặc `Jwt:Audience`, dùng cùng giá trị ở hai project |

Trong Supabase, mở **Connect** để lấy thông số PostgreSQL. Dùng **Direct connection** khi mạng hỗ trợ hoặc **Session pooler** cổng `5432` khi máy chỉ kết nối được qua IPv4. Lưu chuỗi theo định dạng Npgsql bên dưới và điền đường dẫn chứng chỉ CA đã tải về. [Kết nối PostgreSQL trên Supabase](https://supabase.com/docs/guides/database/connecting-to-postgres) · [Xác minh TLS](https://supabase.com/docs/guides/platform/ssl-enforcement)

```text
Host=<host>;Port=5432;Database=<database>;Username=<username>;Password=<password>;SSL Mode=VerifyFull;Root Certificate=<path-to-ca>
```

Khóa JWT là chuỗi Base64 của ít nhất 32 byte ngẫu nhiên. Để đăng nhập thử trên database mới, đặt mật khẩu riêng dài từ 12 ký tự cho `AuthSeed:Passwords:demo-admin`, `AuthSeed:Passwords:demo-hr`, `AuthSeed:Passwords:demo-manager` và `AuthSeed:Passwords:demo-employee` trong User Secrets của HR API. Dùng lại thông tin đăng nhập đã cấu hình nếu các tài khoản mẫu đã tồn tại. [Cấu hình JWT](backend/backend-dotnet/Security/JwtSettings.cs) · [Tạo tài khoản mẫu](backend/backend-dotnet/Data/DemoAccounts.cs)

Từ gốc repo, chạy trong PowerShell:

```powershell
Set-Location backend
dotnet tool restore
dotnet ef database update --project ./backend-dotnet/backend-dotnet.csproj -- --environment Development
# Chỉ chạy dòng sau khi cần tạo tài khoản mẫu trong môi trường Development
dotnet run --project ./backend-dotnet/backend-dotnet.csproj --launch-profile http -- --seed-auth-users
```

Trong Rider, chọn **HR API + Gateway** rồi bấm **Run**. Có thể kiểm tra từng dịch vụ bằng các request có sẵn trong [`gateway.http`](api-gateway/gateway.http).

| Đường dẫn qua Gateway | Kết quả mong đợi |
| --- | --- |
| [`/health`](http://localhost:9000/health) | `200` khi Gateway phản hồi |
| [`/api/v1/hr/health/live`](http://localhost:9000/api/v1/hr/health/live) | `200 Healthy` khi HR API phản hồi |
| [`/api/v1/hr/health/ready`](http://localhost:9000/api/v1/hr/health/ready) | `200 Healthy` khi PostgreSQL trả lời, `503 Unhealthy` khi kiểm tra kết nối thất bại |

### 2. Chạy frontend

Từ gốc repo ở terminal mới:

```powershell
Set-Location frontend
npm ci
npm run dev
```

Mở [trang đăng nhập](http://localhost:5173/login). Nếu đã tạo tài khoản mẫu, dùng `demo-admin@example.invalid` và mật khẩu đã cấu hình. React mặc định gọi `http://localhost:9000`. Khi đổi địa chỉ Gateway, đặt `VITE_GATEWAY_URL` rồi chạy lại Vite hoặc build lại frontend. Khi đổi origin của frontend, cập nhật `Cors:AllowedOrigins`. [Cấu hình YARP](api-gateway/appsettings.json)

### 3. Bật tệp, AI hoặc email khi cần

- **Tệp và CV:** Chạy MinIO và cấu hình HR API với `Minio:Endpoint`, `Minio:AccessKey` và `Minio:SecretKey`. Nếu đổi địa chỉ Gateway, cập nhật `Files:PublicApiBaseUrl` để trình duyệt mở được liên kết xem tệp. [Cấu hình MinIO](backend/backend-dotnet/Storage/MinioObjectStore.cs) · [Liên kết tệp](backend/backend-dotnet/Storage/FileLinks.cs)
- **Đăng ký khuôn mặt và chấm công bằng camera:** Bật `RabbitMq:Enabled` và đặt `RabbitMq:Uri` trong HR API. Cấu hình FastAPI trỏ đến cùng RabbitMQ và MinIO theo [mẫu cấu hình FastAPI](AI-Service/.env.example). Dùng bucket riêng tư `hrm-faces`. Nếu đổi tên bucket, đặt `Minio:FaceBucket` bên HR cho khớp.
- **Gửi email lương:** Đặt `SalaryMail:Enabled` thành `true` và cấu hình `SalaryMail:Host`, `SalaryMail:Port`, `SalaryMail:Security`, `SalaryMail:FromAddress` cùng thông tin xác thực SMTP nếu cần. [Cấu hình email](backend/backend-dotnet/Messaging/SalaryEmailWorker.cs)

Trước khi chạy FastAPI lần đầu, tạo bucket ảnh riêng tư bằng lệnh sau từ gốc repo:

```powershell
dotnet run --project backend/backend-dotnet/backend-dotnet.csproj --launch-profile http -- --prepare-face-bucket
```

Trên dự án Supabase dùng cho HR API, dùng tài khoản quản trị chạy các [migration AI](AI-Service/sql) theo thứ tự để tạo schema `ai` và role `hrm_ai_service`. Dùng `\password hrm_ai_service` trong `psql` để đặt mật khẩu riêng, rồi chạy `ALTER ROLE hrm_ai_service LOGIN;`. Điền `DATABASE_URL` cho role này trong `AI-Service/.env`, dùng Shared Pooler ở chế độ Session với TLS `verify-full` và tệp CA. HR tiếp tục quản lý schema `hrm` bằng EF Core. [Cấu hình kết nối Supabase](https://supabase.com/docs/guides/database/connecting-to-postgres) · [Chính sách quản lý secrets](SECURITY.md#secrets-và-cấu-hình)

Từ gốc repo, cài dependency và chạy FastAPI sau khi đã điền cấu hình local.

```powershell
Set-Location AI-Service
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
.\.venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000
```

Thử [health của FastAPI](http://localhost:8000/health) trên máy local. Các module nghiệp vụ HR như Phòng ban, Nhân viên và Tính lương chạy được khi FastAPI tắt.

## Gateway bằng Docker

Build image từ gốc repo vì Gateway dùng chung `JwtSettings.cs` với HR API. Cấp khóa JWT khi chạy container. [Dockerfile](api-gateway/Dockerfile)

```powershell
docker build -f api-gateway/Dockerfile -t hrm-gateway:local .
```

Với Docker Desktop và HR API chạy trên máy chủ, cấu hình HR API lắng nghe ở địa chỉ container truy cập được, ví dụ program arguments `--urls http://0.0.0.0:5108` trong profile thử nghiệm. Khi thử luồng AI, FastAPI cũng cần lắng nghe ở địa chỉ nội bộ mà container truy cập được. Đặt biến `Jwt__SigningKey` trong terminal bằng cùng giá trị của HR API. Cấu hình `Jwt__Issuer` và `Jwt__Audience` tương ứng nếu dùng giá trị tùy chỉnh. Ví dụ publish cổng `19000` để thử song song với Gateway trong Rider. [Kết nối host từ Docker Desktop](https://docs.docker.com/desktop/features/networking/#i-want-to-connect-from-a-container-to-a-service-on-the-host)

```powershell
$env:Jwt__SigningKey = Read-Host 'Nhập JWT signing key của HR API' -MaskInput
docker run --rm -p 127.0.0.1:19000:9000 `
  -e Jwt__SigningKey `
  -e Jwt__Issuer `
  -e Jwt__Audience `
  -e ReverseProxy__Clusters__hr__Destinations__primary__Address=http://host.docker.internal:5108/ `
  -e ReverseProxy__Clusters__ai__Destinations__primary__Address=http://host.docker.internal:8000/ `
  hrm-gateway:local
```

Kiểm tra readiness tại `/api/v1/hr/health/ready` qua cổng `19000`. Nếu container thay Gateway đang chạy trong Rider, giải phóng cổng `9000` rồi publish `127.0.0.1:9000:9000` để frontend giữ địa chỉ hiện tại. Sau khi dừng container, xóa biến tạm bằng `Remove-Item Env:Jwt__SigningKey`. [Readiness qua container](http://localhost:19000/api/v1/hr/health/ready)

## Đóng góp và bảo mật

Mở Issue hoặc Pull Request cho lỗi thông thường. Báo cáo lỗ hổng qua kênh riêng theo [SECURITY.md](SECURITY.md). Bản hướng dẫn thực hành theo từng lớp trong workspace học tập nằm tại `backend/LEARNING.md`.
