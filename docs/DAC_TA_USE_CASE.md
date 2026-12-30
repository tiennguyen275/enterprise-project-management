# Đặc tả use case

Tài liệu mô tả 9 use case trong [hình tổng quan](so-do/09-use-case-tong-quan.png). Mỗi use case ghi tác nhân thấp nhất được dùng; các tác nhân phía trên kế thừa quyền đó.

![Use case tổng quan](so-do/09-use-case-tong-quan.png)

## Tác nhân

| Tác nhân | Trong hệ thống là ai |
| :--- | :--- |
| Người dùng | Người có tài khoản đang hoạt động |
| Người xem | Thành viên dự án có vai trò `Viewer` |
| Thành viên | Thành viên dự án có vai trò `Member` |
| Quản lý dự án | Thành viên dự án có vai trò `Owner` hoặc `ProjectManager` |
| Quản trị viên | Tài khoản có `SystemRole` là `Admin`, truy cập được mọi dự án |

**Quy tắc chung cho UC03 đến UC08:** người dùng phải đăng nhập và có đủ quyền trong dự án. Chưa đăng nhập, API trả 401; không đủ quyền trả 403; không tìm thấy dữ liệu trả 404.

## Danh sách

| Mã | Use case | Tác nhân |
| :--- | :--- | :--- |
| [UC01](#uc01-đăng-nhập-quản-lý-hồ-sơ) | Đăng nhập, quản lý hồ sơ | Người dùng |
| [UC02](#uc02-tạo-dự-án-mới) | Tạo dự án mới | Người dùng |
| [UC03](#uc03-xem-dự-án-tiến-độ-báo-cáo) | Xem dự án, tiến độ, báo cáo | Người xem |
| [UC04](#uc04-bình-luận-và-trao-đổi) | Bình luận và trao đổi | Người xem |
| [UC05](#uc05-hỏi-trợ-lý-ai) | Hỏi trợ lý AI | Người xem |
| [UC06](#uc06-quản-lý-công-việc) | Quản lý công việc | Thành viên |
| [UC07](#uc07-lập-báo-cáo-và-biên-bản-họp) | Lập báo cáo và biên bản họp | Thành viên |
| [UC08](#uc08-quản-lý-dự-án-và-thành-viên) | Quản lý dự án và thành viên | Quản lý dự án |
| [UC09](#uc09-phân-quyền-và-khóa-tài-khoản) | Phân quyền và khóa tài khoản | Quản trị viên |

## UC01. Đăng nhập, quản lý hồ sơ

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Vào hệ thống bằng email, mật khẩu và cập nhật thông tin cá nhân |
| Tiền điều kiện | Đã có tài khoản. Người chưa có thì đăng ký bằng họ tên, email và mật khẩu |
| Luồng chính | 1. Người dùng nhập email và mật khẩu.<br>2. Hệ thống tìm tài khoản, so mật khẩu bằng BCrypt và kiểm tra tài khoản có bị khóa không.<br>3. Hệ thống cấp JWT có hạn 7 ngày và mở trang Dự án.<br>4. Khi cần, người dùng mở Hồ sơ để đổi họ tên hoặc ảnh đại diện. |
| Ngoại lệ | 2a. Sai email hoặc mật khẩu: báo "Email hoặc mật khẩu không chính xác."<br>2b. Tài khoản bị khóa: báo "Tài khoản đã bị tạm khóa."<br>4a. Họ tên trống hoặc dài quá 100 ký tự: không lưu và báo lỗi. |
| Hậu điều kiện | Trình duyệt giữ JWT để gọi các API khác |
| API chính | `POST /api/auth/login`, `POST /api/auth/register`, `PUT /api/users/me` |
| Hình liên quan | [Tuần tự đăng nhập](so-do/07-tuan-tu-dang-nhap.png) |

Đăng nhập Google và quên mật khẩu bằng OTP là phần mô phỏng cho demo, chỉ bật ở môi trường Development.

## UC02. Tạo dự án mới

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Mở một không gian làm việc mới cho nhóm |
| Tiền điều kiện | Đã đăng nhập |
| Luồng chính | 1. Người dùng nhập tên, mã dự án và mô tả.<br>2. Hệ thống kiểm tra tên và mã.<br>3. Hệ thống lưu dự án ở trạng thái đang hoạt động, lấy ngày tạo làm ngày bắt đầu, đặt người tạo làm chủ sở hữu.<br>4. Hệ thống ghi nhật ký tạo dự án. |
| Ngoại lệ | 2a. Tên hoặc mã trống hay quá dài: báo lỗi.<br>2b. Mã đã tồn tại, kể cả ở dự án đã xóa: yêu cầu chọn mã khác. |
| Hậu điều kiện | Có dự án mới với một thành viên là chủ sở hữu |
| API chính | `POST /api/projects` |

## UC03. Xem dự án, tiến độ, báo cáo

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Theo dõi tình hình dự án |
| Tiền điều kiện | Là thành viên dự án hoặc quản trị viên |
| Luồng chính | 1. Người dùng chọn một dự án trong danh sách.<br>2. Hệ thống kiểm tra quyền và hiện bảng Kanban.<br>3. Người dùng mở tab tiến độ, hệ thống tính lịch và đường găng.<br>4. Người dùng xem báo cáo sức khỏe, biên bản họp hoặc báo cáo phân bổ. |
| Ngoại lệ | 2a. Không thuộc dự án: API từ chối với mã 403.<br>3a. Dự án chưa có công việc: thời lượng bằng 0 và không có đường găng. |
| Hậu điều kiện | Dữ liệu không thay đổi |
| API chính | `GET /api/projects/{id}`, `GET /api/tasks/project/{projectId}`, `GET /api/projects/{projectId}/schedule`, `GET /api/status-reports/project/{projectId}` |

## UC04. Bình luận và trao đổi

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Thảo luận trên một công việc hoặc trong phòng trao đổi của dự án |
| Tiền điều kiện | Là thành viên dự án hoặc quản trị viên |
| Luồng chính | 1. Người dùng nhập bình luận trên công việc, hoặc nhập tin nhắn ở tab Trao đổi.<br>2. Hệ thống kiểm tra quyền và nội dung, rồi lưu lại.<br>3. Hệ thống phát sự kiện qua SignalR để các màn hình đang mở dự án tự cập nhật.<br>4. Với bình luận, hệ thống ghi nhật ký và gửi thông báo cho người đang phụ trách công việc. |
| Ngoại lệ | 2a. Nội dung trống: không lưu và báo lỗi.<br>4a. Người bình luận cũng là người phụ trách, hoặc công việc chưa có người phụ trách: không gửi thông báo. |
| Hậu điều kiện | Bình luận hoặc tin nhắn được lưu |
| API chính | `POST /api/tasks/{id}/comments`, `POST /api/projects/{projectId}/messages` |

## UC05. Hỏi trợ lý AI

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Nhờ Gemini tóm tắt tiến độ, phân tích rủi ro của dự án |
| Tiền điều kiện | Là thành viên dự án hoặc quản trị viên |
| Luồng chính | 1. Người dùng gửi tin nhắn có `@ai` ở tab Trao đổi.<br>2. Hệ thống lưu câu hỏi và đếm số công việc: tổng, đã xong, đang làm, quá hạn.<br>3. Hệ thống gửi câu hỏi kèm số liệu cho Gemini.<br>4. Hệ thống lưu câu trả lời và hiện cho cả nhóm. |
| Ngoại lệ | 3a. Thiếu khóa, hết hạn mức hoặc mất kết nối: trợ lý trả lời bằng nội dung mẫu, mở đầu bằng "(Chế độ AI Heuristic Nội bộ)" và không dựa trên số liệu dự án. Câu hỏi vẫn được lưu. |
| Hậu điều kiện | Phòng trao đổi có thêm câu hỏi và câu trả lời |
| API chính | `POST /api/projects/{projectId}/messages`, `POST /api/ai/projects/{projectId}/insight` |

Gợi ý việc con và mô tả công việc cũng dùng Gemini nhưng cần quyền Thành viên. Gợi ý người nhận việc tính theo khối lượng đang mở, không gọi Gemini.

## UC06. Quản lý công việc

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Tạo, giao, cập nhật, xóa công việc và thiết lập thứ tự phụ thuộc |
| Tiền điều kiện | Có vai trò Thành viên trở lên trong dự án, hoặc là quản trị viên |
| Luồng chính | 1. Thành viên nhập tiêu đề, độ ưu tiên, hạn, số giờ ước lượng và người thực hiện.<br>2. Hệ thống kiểm tra quyền và dữ liệu.<br>3. Hệ thống sinh mã công việc, lưu ở trạng thái Cần làm và ghi nhật ký.<br>4. Hệ thống gửi thông báo cho người được giao.<br>5. Người thực hiện kéo thẻ qua các cột Đang làm, Chờ duyệt, Hoàn thành.<br>6. Hệ thống lưu trạng thái, ghi nhật ký và cập nhật các màn hình đang mở. |
| Luồng thay thế | 1a. Tạo việc con trong một công việc. Việc con không chứa thêm việc con.<br>5a. Đính kèm tệp tối đa 10 MB, thuộc các định dạng được phép.<br>5b. Thêm ràng buộc "việc trước, việc sau" để tính đường găng. |
| Ngoại lệ | 2a. Tiêu đề trống hoặc số giờ âm: báo lỗi.<br>2b. Người được giao không thuộc dự án, hoặc là người xem: từ chối.<br>4a. Tự giao cho mình: không gửi thông báo.<br>5c. Ràng buộc tạo thành vòng lặp: từ chối.<br>6a. Lưu thất bại: thẻ trở về cột cũ và báo lỗi. |
| Hậu điều kiện | Công việc được cập nhật. Tạo, sửa, đổi trạng thái công việc và xóa việc con có ghi nhật ký; xóa công việc chính và thay đổi ràng buộc thì không |
| API chính | `POST /api/tasks`, `PUT /api/tasks/{id}`, `PATCH /api/tasks/{id}/status`, `POST /api/projects/{projectId}/dependencies` |
| Hình liên quan | [BPMN giao việc](so-do/10-bpmn-giao-viec.png), [Tuần tự kéo thẻ](so-do/08-tuan-tu-keo-the.png) |

## UC07. Lập báo cáo và biên bản họp

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Chốt tình hình dự án theo kỳ và lưu lại nội dung cuộc họp |
| Tiền điều kiện | Có vai trò Thành viên trở lên trong dự án, hoặc là quản trị viên |
| Luồng chính | 1. Thành viên mở tab Báo cáo sức khỏe.<br>2. Hệ thống tính số liệu và đề xuất mức: Đúng tiến độ, Có rủi ro hoặc Chậm tiến độ.<br>3. Thành viên nhập tiêu đề, kỳ báo cáo, kết quả đạt được, kế hoạch và rủi ro. Mức sức khỏe có thể sửa lại.<br>4. Hệ thống kiểm tra nội dung và kỳ báo cáo.<br>5. Hệ thống lưu báo cáo kèm số liệu tại thời điểm đó. |
| Luồng thay thế | 1a. Lập biên bản: mở tab Biên bản cuộc họp, nhập tiêu đề, ngày họp, người dự, nội dung và việc cần làm, rồi lưu. |
| Ngoại lệ | 4a. Thiếu tiêu đề hoặc kết quả đạt được: báo lỗi.<br>4b. Ngày kết thúc trước ngày bắt đầu: báo lỗi.<br>4c. Có công việc được tạo ngoài kỳ báo cáo: cảnh báo, người lập xác nhận thì mới lưu. |
| Hậu điều kiện | Có báo cáo hoặc biên bản mới. Số liệu trong báo cáo không đổi khi công việc thay đổi về sau |
| API chính | `POST /api/status-reports`, `POST /api/meetingnotes` |
| Hình liên quan | [BPMN báo cáo sức khỏe](so-do/11-bpmn-bao-cao-tien-do.png) |

## UC08. Quản lý dự án và thành viên

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Sửa thông tin dự án, mời người, đổi vai trò, gỡ thành viên |
| Tiền điều kiện | Là chủ sở hữu, quản lý dự án hoặc quản trị viên |
| Luồng chính | 1. Quản lý mở danh sách thành viên, nhập email và chọn vai trò.<br>2. Hệ thống kiểm tra quyền, email và vai trò.<br>3. Hệ thống thêm thành viên, ghi nhật ký và gửi thông báo cho người được mời.<br>4. Màn hình của các thành viên đang mở dự án tự cập nhật. |
| Luồng thay thế | 1a. Đổi vai trò của một thành viên.<br>1b. Gỡ một thành viên khỏi dự án.<br>1c. Sửa thông tin hoặc xóa dự án. Dự án bị xóa chỉ được đánh dấu xóa. |
| Ngoại lệ | 2a. Email chưa có tài khoản, hoặc đã ở trong dự án: báo lỗi.<br>1a1. Đổi thành người xem khi còn công việc chưa xong: yêu cầu giao lại trước.<br>1a2. Đổi vai trò hoặc gỡ chủ sở hữu: từ chối.<br>1c1. Ngày kết thúc trước ngày bắt đầu: báo lỗi. |
| Hậu điều kiện | Danh sách thành viên hoặc thông tin dự án được cập nhật |
| API chính | `PUT /api/projects/{id}`, `DELETE /api/projects/{id}`, `POST /api/projects/{id}/members`, `PATCH /api/projects/{id}/members/{memberUserId}/role`, `DELETE /api/projects/{id}/members/{memberUserId}` |

## UC09. Phân quyền và khóa tài khoản

| Mục | Nội dung |
| :--- | :--- |
| Mục đích | Cấp hoặc hạ quyền quản trị, khóa hoặc mở tài khoản |
| Tiền điều kiện | Là quản trị viên đang hoạt động |
| Luồng chính | 1. Quản trị viên mở trang Nhân sự.<br>2. Quản trị viên chọn một người, rồi đổi quyền hoặc khóa, mở tài khoản.<br>3. Hệ thống kiểm tra quyền của người thao tác.<br>4. Hệ thống lưu thay đổi và cập nhật danh sách. |
| Ngoại lệ | 3a. Người thao tác không phải quản trị viên: API trả 403.<br>3b. Tự hạ quyền hoặc tự khóa chính mình: từ chối. |
| Hậu điều kiện | Tài khoản bị khóa không đăng nhập được và không truy cập được dự án |
| API chính | `PATCH /api/users/{id}/role`, `PATCH /api/users/{id}/status` |
