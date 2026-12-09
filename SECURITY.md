# Chính sách bảo mật HRM-AI

## Phạm vi

Tài liệu áp dụng cho bản HRM-AI dùng **ASP.NET Core 10**, gồm HR API, Gateway YARP, frontend React và các điểm tích hợp FastAPI, PostgreSQL/Supabase, MinIO, RabbitMQ và SMTP. Khi báo cáo, hãy ghi nhánh hoặc mã commit đã kiểm tra. Dự án hiện chưa công bố lịch hỗ trợ bảo mật theo phiên bản phát hành.

## Báo cáo lỗ hổng

Gửi báo cáo riêng qua **Security and quality → Report a vulnerability** nếu nút này có trên GitHub của repo. Nếu repo chưa bật tính năng đó, dùng kênh liên hệ riêng của người duy trì. Khi chưa có thông tin liên hệ, mở Issue chỉ để hỏi kênh nhận báo cáo. Giữ chi tiết lỗ hổng và dữ liệu liên quan trong kênh riêng. [Hướng dẫn báo cáo riêng tư của GitHub](https://docs.github.com/en/code-security/how-tos/report-and-fix-vulnerabilities/report-privately)

Trong báo cáo, ghi commit, thành phần hoặc endpoint liên quan, môi trường thử, quyền tài khoản cần có, tác động quan sát được và một ví dụ tối thiểu đã ẩn dữ liệu nhạy cảm. Dùng instance và dữ liệu thử mà bạn được phép kiểm tra. Loại bỏ mật khẩu, JWT, connection string, ảnh khuôn mặt, hồ sơ ứng viên và dữ liệu lương khỏi log, ảnh chụp và tệp đính kèm.

## Secrets và cấu hình

| Phạm vi | Cấu hình nhạy cảm |
| --- | --- |
| HR API | `ConnectionStrings:HrmDatabase`, `Jwt:SigningKey`, `Minio:AccessKey`, `Minio:SecretKey`, `RabbitMq:Uri`, `SalaryMail:Username`, `SalaryMail:Password`, mật khẩu `AuthSeed:Passwords:*` |
| Gateway | `Jwt:SigningKey`, dùng cùng giá trị với HR API |
| FastAPI | `DATABASE_URL`, thông tin xác thực `MINIO_*` và `RABBITMQ_*` |

- Dùng .NET User Secrets cho môi trường `Development`. Lưu cấu hình Python local trong `AI-Service/.env` hoặc biến môi trường của tiến trình. Với bản triển khai, cấp giá trị từ hệ thống quản lý secrets tại thời điểm chạy. [User Secrets trong ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-10.0)
- Giữ secrets ngoài Git, Docker build context, image, log và cấu hình Vite. Biến `VITE_*` có thể xuất hiện trong bản build trình duyệt. `VITE_GATEWAY_URL` chỉ chứa địa chỉ Gateway. [Biến môi trường Vite](https://vite.dev/guide/env-and-mode)
- Nếu thông tin truy cập bị lộ, thu hồi hoặc xoay vòng giá trị bị lộ. Khi thay `Jwt:SigningKey`, cập nhật HR API và Gateway cùng đợt rồi đăng nhập lại.

## Xác thực và ranh giới mạng

- Dùng HTTPS ở điểm truy cập công khai và giới hạn `Cors:AllowedOrigins` theo origin frontend đã triển khai. Chỉ cấp quyền kết nối tới HR API, FastAPI, PostgreSQL, MinIO và RabbitMQ cho các dịch vụ cần dùng. Frontend gọi qua Gateway. [Cấu hình Gateway](api-gateway/appsettings.json)
- HR API kiểm tra JWT, trạng thái tài khoản, vai trò và quyền truy cập của endpoint. Trên luồng AI, Gateway xác minh phiên với HR API, loại các header nhận dạng từ client rồi đặt lại chúng trước khi chuyển tiếp. Chỉ cho phép Gateway hoặc kết nối nội bộ được kiểm soát truy cập các endpoint AI dựa trên những header này. [Xác thực HR](backend/backend-dotnet/Security/JwtAuthentication.cs) · [Xác minh phiên ở Gateway](api-gateway/Security/GatewayAuthentication.cs) · [Header chuyển tiếp](api-gateway/GatewayHeaders.cs)
- Dùng tài khoản mẫu và chế độ `Development` cho môi trường học tập. Các đường dẫn đăng nhập, ứng tuyển công khai, xem tệp có vé và health check có chính sách riêng. Phản hồi health check chỉ báo trạng thái dịch vụ hoặc kết nối PostgreSQL. [Route và chính sách Gateway](api-gateway/appsettings.json)

## PostgreSQL, tệp và dữ liệu khuôn mặt

- Giữ schema `hrm` và `ai` ngoài các schema công khai qua Supabase Data API. Dùng tài khoản quản trị để chạy migration. FastAPI kết nối bằng role `hrm_ai_service` với quyền đọc, thêm và cập nhật bảng vector trong `ai`. Dùng chứng chỉ CA phù hợp với `SSL Mode=VerifyFull` trong .NET và `sslmode=verify-full` trong Python. [Migration schema AI](AI-Service/sql/001_ai_schema.sql) · [Bảo vệ dữ liệu Supabase](https://supabase.com/docs/guides/database/secure-data) · [TLS cho PostgreSQL](https://supabase.com/docs/guides/platform/ssl-enforcement)
- Giữ các bucket MinIO ở chế độ riêng tư, đặc biệt tạo bucket ảnh khuôn mặt trước khi khởi động FastAPI. Kiểm tra quyền truy cập của bucket đã tồn tại. HR API bảo vệ liên kết xem tệp và ảnh khuôn mặt bằng vé hết hạn. Xử lý liên kết chứa vé như dữ liệu nhạy cảm và giữ key ring ASP.NET Core Data Protection trong kho bảo vệ khi triển khai nhiều instance. [Chuẩn bị bucket](README.md#3-bật-tệp-ai-hoặc-email-khi-cần) · [Vé xem tệp và ảnh](backend/backend-dotnet/Storage/FileLinks.cs)
- Giới hạn quyền truy cập ảnh, vector khuôn mặt, CV, dữ liệu lương và backup theo nhu cầu nghiệp vụ. Dùng dữ liệu giả khi học hoặc tái hiện lỗi.
