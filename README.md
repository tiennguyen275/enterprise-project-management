# EPMS – Hệ thống quản lý dự án doanh nghiệp

EPMS giúp một nhóm lập kế hoạch, giao việc, theo dõi tiến độ và trao đổi trên cùng một nơi. Đây là đồ án tốt nghiệp ngành Hệ thống thông tin, xây dựng bằng ASP.NET Core (.NET 10), React 19 và SQL Server.

![Bảng Kanban của một dự án](docs/anh/bang-kanban.png)

## Chức năng chính

| Nhóm | Người dùng làm được gì |
| :--- | :--- |
| **Công việc** | Kéo thả thẻ Kanban, chia việc con, bình luận, đính kèm tệp, xem nhật ký thay đổi |
| **Tiến độ** | Đặt thứ tự phụ thuộc giữa các việc, xem biểu đồ Gantt và đường găng (CPM) |
| **Trao đổi** | Nhắn tin theo dự án, hỏi trợ lý AI bằng `@ai`, nhận thông báo tức thì |
| **Báo cáo** | Đánh giá sức khỏe dự án, lưu biên bản họp, xuất CSV hoặc in ra PDF |
| **Quản trị** | Mời thành viên, phân vai trò, khóa hoặc mở tài khoản |
| **Tìm kiếm** | Nhấn `Ctrl + K` để tìm dự án, công việc, nhân sự; gõ không dấu vẫn ra |

![Tiến độ và đường găng](docs/anh/duong-gang.png)

## Phân quyền

Quyền được kiểm tra ở API, không chỉ ẩn nút trên giao diện.

| Vai trò | Xem, bình luận | Sửa công việc, lập báo cáo | Quản lý dự án, thành viên | Quản lý tài khoản |
| :--- | :---: | :---: | :---: | :---: |
| Người xem | ✓ | | | |
| Thành viên | ✓ | ✓ | | |
| Chủ sở hữu, quản lý dự án | ✓ | ✓ | ✓ | |
| Quản trị viên hệ thống | ✓ | ✓ | ✓ | ✓ |

Ba vai trò đầu chỉ có hiệu lực trong dự án mà người đó tham gia. Quản trị viên hệ thống truy cập được mọi dự án.

## Kiến trúc

![Kiến trúc tổng quan](docs/so-do/01-kien-truc-tong-quan.png)

| Thư mục | Vai trò |
| :--- | :--- |
| `backend/EnterpriseProjectManagement.Domain` | Thực thể và enum, không phụ thuộc tầng nào |
| `backend/EnterpriseProjectManagement.Application` | Nghiệp vụ, chia theo từng chức năng |
| `backend/EnterpriseProjectManagement.Infrastructure` | EF Core, JWT, kết nối Gemini |
| `backend/EnterpriseProjectManagement.Api` | Controller, SignalR Hub, kiểm tra quyền |
| `backend/EnterpriseProjectManagement.Tests` | Kiểm thử tự động bằng xUnit |
| `frontend/src` | Giao diện React và SCSS |
| `docs` | Tài liệu và sơ đồ |

## Chạy thử

### Cách 1: Docker

Chỉ cần cài Docker:

```bash
docker compose up --build
```

Mở <http://localhost:3000>. Cơ sở dữ liệu lúc đầu trống, bạn đăng ký một tài khoản để bắt đầu.

### Cách 2: chạy trực tiếp

Cần có:

- .NET 10 SDK
- Node.js 22.12 trở lên (hoặc bản 20 từ 20.19)
- SQL Server ở địa chỉ `localhost`, đăng nhập bằng tài khoản Windows. Nếu dùng bản Express hoặc địa chỉ khác, xem phần cấu hình thêm bên dưới.

API tự tạo cơ sở dữ liệu `EnterpriseProjectDb` ở lần chạy đầu.

Cửa sổ thứ nhất chạy API tại <http://localhost:5164>:

```bash
dotnet run --project backend/EnterpriseProjectManagement.Api --launch-profile http
```

Cửa sổ thứ hai chạy giao diện tại <http://localhost:5173>:

```bash
cd frontend
npm ci
npm run dev
```

Docker và cách chạy trực tiếp cùng dùng cổng 5164, nên chỉ chạy một cách mỗi lúc.

<details>
<summary><b>Cấu hình thêm: SQL Server, khóa JWT, trợ lý AI, tài khoản quản trị</b></summary>

**SQL Server Express hoặc địa chỉ khác.** Thay phần `Server` cho đúng máy của bạn:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\SQLEXPRESS;Database=EnterpriseProjectDb;Trusted_Connection=True;TrustServerCertificate=True;" --project backend/EnterpriseProjectManagement.Api
```

**Khóa JWT.** Ở môi trường Development, API tự tạo khóa tạm nếu chưa có, và người dùng phải đăng nhập lại mỗi khi API khởi động lại. Để giữ phiên đăng nhập, đặt khóa riêng dài ít nhất 32 byte:

```bash
dotnet user-secrets set "JwtSettings:Secret" "<chuỗi ngẫu nhiên từ 32 ký tự>" --project backend/EnterpriseProjectManagement.Api
```

Với Docker, chép `.env.example` thành `.env` rồi điền `JWT_SECRET`. Ở môi trường khác Development, API không khởi động nếu thiếu biến `JwtSettings__Secret`.

**Trợ lý AI.** Lệnh dưới đây chỉ dùng cho cách 2; bản Docker hiện chưa nhận khóa Gemini. Khi không có khóa, trợ lý trả lời bằng nội dung mẫu, các chức năng khác vẫn chạy bình thường.

```bash
dotnet user-secrets set "Gemini:ApiKey" "<khóa Gemini>" --project backend/EnterpriseProjectManagement.Api
```

**Tài khoản quản trị.** Tài khoản mới đăng ký là người dùng thường. Để có quản trị viên đầu tiên, chạy câu lệnh này trong SQL Server rồi đăng nhập lại. Với Docker, kết nối tới `localhost,14333` bằng tài khoản `sa`, mật khẩu xem trong `docker-compose.yml`.

```sql
UPDATE EnterpriseProjectDb.dbo.Users SET SystemRole = 1 WHERE Email = '<email đã đăng ký>';
```

**Phần mô phỏng.** Đăng nhập Google và quên mật khẩu bằng OTP chỉ mô phỏng cho demo, và bị tắt ngoài môi trường Development.

</details>

<details>
<summary><b>Tài khoản trong bộ dữ liệu demo</b></summary>

Các tài khoản này chỉ có trong bộ dữ liệu demo của tác giả, không có sẵn trong cơ sở dữ liệu mới tạo. Mật khẩu chung: `Demo@2026`.

| Họ tên | Email | Công việc |
| :--- | :--- | :--- |
| Trần Minh Quân | `quan.pm@epms-demo.vn` | Quản lý dự án |
| Nguyễn Thảo Vy | `vy.ba@epms-demo.vn` | Phân tích nghiệp vụ |
| Lê Hoàng Nam | `nam.be@epms-demo.vn` | Lập trình backend |
| Phạm Thu Hà | `ha.fe@epms-demo.vn` | Lập trình frontend |
| Đỗ Gia Bảo | `bao.qa@epms-demo.vn` | Kiểm thử |

</details>

## Kiểm thử

```bash
dotnet test backend/EnterpriseProjectManagement.Tests
npm --prefix frontend run lint
npm --prefix frontend run build
```

## Tài liệu

- [Sơ đồ](docs/so-do/README.md): kiến trúc, ERD, use case, tuần tự, BPMN, DFD
- [Đặc tả use case](docs/DAC_TA_USE_CASE.md)
- [Kiến trúc và mẫu thiết kế](docs/ARCHITECTURE_AND_DESIGN_PATTERNS.md)
- [Kịch bản demo](docs/THESIS_DEMO_SCRIPT.md)
