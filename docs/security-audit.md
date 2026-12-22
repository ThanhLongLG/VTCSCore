# Rà soát bảo mật

Báo cáo tổng hợp tám phát hiện từ lần rà soát mã nguồn. Mức độ phản ánh rủi ro trước khi sửa. Các đường dẫn mã nguồn tính từ `BaoCaoDACS/`, đường dẫn kiểm thử tính từ `BaoCaoDACS.Tests/`.

## vuln-0001 — Microsoft.Build 17.8.3 (CVE-2025-55247)

**Mức độ cao (High).** Danh sách phụ thuộc từng chứa phiên bản Microsoft.Build bị ảnh hưởng. Rủi ro phát sinh khi quá trình dựng dự án xử lý đầu vào không đáng tin cậy bằng phiên bản này. Chưa xác nhận được cách khai thác qua ứng dụng web.

Đã loại bỏ phiên bản bị ảnh hưởng khỏi cây phụ thuộc. Có thể đối chiếu khai báo trong `BaoCaoDACS.csproj` với danh sách gói sau khi khôi phục trong `obj/project.assets.json`.

## vuln-0002 — SQLitePCLRaw.lib.e_sqlite3 2.1.6 (CVE-2025-6965)

**Mức độ cao (High).** Gói này chứa thư viện SQLite có lỗi làm hỏng bộ nhớ. Dữ liệu đầu vào có thể kích hoạt lỗi nếu ứng dụng xử lý dữ liệu đó bằng thành phần SQLite bị ảnh hưởng. Ứng dụng web dùng SQL Server.

Đã loại bỏ phiên bản bị ảnh hưởng khỏi cây phụ thuộc. Các tệp liên quan gồm `BaoCaoDACS.csproj` và `obj/project.assets.json`.

## vuln-0003 — Tự chọn quyền khi đăng ký

**Mức độ nghiêm trọng (Critical).** Máy chủ từng tin vào vai trò do biểu mẫu gửi lên. Người đăng ký có thể tự cấp quyền quản trị hoặc nhân viên.

Đã bỏ lựa chọn vai trò trong `Areas/Identity/Pages/Account/Register.cshtml`. Máy chủ luôn gán `SD.Role_Customer` trong `Areas/Identity/Pages/Account/Register.cshtml.cs`.

Kiểm thử `Registration_does_not_offer_role_selection` trong `Integration/EndpointTests.cs` kiểm tra biểu mẫu không còn hiện lựa chọn vai trò.

## vuln-0004 — Tài khoản quản trị mặc định

**Mức độ nghiêm trọng (Critical).** Ứng dụng từng tạo quản trị viên với thông tin đăng nhập cố định. Người biết mật khẩu có thể đăng nhập trên các bản cài đặt còn giữ tài khoản này.

Đã xóa thông tin đăng nhập khỏi `Program.cs`. Ứng dụng chỉ tạo quản trị viên trong môi trường `Development` khi có cả `SeedAdmin:Email` và `SeedAdmin:Password`, đồng thời email chưa được sử dụng. Với cơ sở dữ liệu cũ, cần vô hiệu hóa tài khoản mặc định hoặc đổi mật khẩu.

## vuln-0005 — Ghi tệp khi tải ảnh giải đấu

**Mức độ trung bình (Medium).** Chức năng thêm giải từng dùng tên tệp do người dùng cung cấp và chưa kiểm tra nội dung ảnh. Tên tệp có thể làm thay đổi đường dẫn ghi hoặc ghi đè tệp có sẵn.

`Areas/Admin/Controllers/GiaiDauController.cs` dùng `Services/ImageUploadService.cs` để giới hạn ảnh ở 5 MiB, kiểm tra phần mở rộng và các byte đầu tệp. Dịch vụ tạo tên mới bằng GUID.

Kiểm thử `Validate_and_save_png` trong `Unit/UploadTests.cs` kiểm tra việc từ chối ảnh giả và lưu ảnh hợp lệ đúng thư mục dù tên gốc chứa đường dẫn.

## vuln-0006 — Thiếu kiểm tra quyền chấm điểm

**Mức độ cao (High).** Trước đây, tài khoản thường đã đăng nhập có thể gửi kết quả trận đấu, làm thay đổi nhánh đấu và xếp hạng.

Trong `Controllers/ChamDiemController.cs`, chỉ quản trị viên và nhân viên được mở trang chấm điểm, gửi kết quả đối kháng hoặc điểm biểu diễn. Hai chức năng tra cứu `GetMatch` và `GetMatchParticipants` vẫn chỉ yêu cầu đăng nhập.

Các kiểm thử `Customer_cannot_open_scoring`, `Customer_cannot_submit_result` và `Employee_can_open_scoring` trong `Integration/EndpointTests.cs` kiểm tra quyền của khách hàng và nhân viên.

## vuln-0007 — Ghi nhận đăng ký trước khi xác nhận thanh toán

**Mức độ trung bình (Medium).** **Chưa xử lý — chức năng thanh toán chỉ dùng cho demo**

Luồng `PostParticipant` trong `Controllers/HomeController.cs` ghi nhận người tham gia trước khi cổng thanh toán xác nhận giao dịch. Nếu người dùng dừng ở bước thanh toán, đăng ký giải có thu phí vẫn tồn tại. Phần lưu đăng ký nằm trong `Services/TournamentRegistrationService.cs`.

Trạng thái lệ phí nay hiển thị cho vận động viên và quản trị viên. Máy chủ kiểm tra chữ ký, số tiền và trạng thái giao dịch của cả hai cổng trước khi ghi nhận. Kết quả VNPay hiện chỉ được ghi khi trình duyệt quay lại trang web, vì IPN cần địa chỉ công khai. Người đóng trình duyệt sớm có thể đã trả tiền mà chưa được ghi nhận.

Cổng mô phỏng (`Payment:EnableMock`) cho phép đánh dấu đã trả mà không mất tiền. Không bật tùy chọn này khi triển khai thật.

Đề xuất lưu đăng ký ở trạng thái chờ và bổ sung IPN của VNPay. Chỉ xác nhận tham gia khi thanh toán thành công. Mỗi giao dịch chỉ được ghi nhận một lần kể cả khi cổng gửi lại thông báo.

## vuln-0008 — Kết hợp lỗi đăng ký và tải ảnh

**Mức độ cao (High).** Hai lỗi vuln-0003 và vuln-0005 từng cho phép người ngoài tự cấp quyền quản trị rồi dùng chức năng thêm giải để ghi tệp vào thư mục công khai.

Đã chặn việc tự cấp quyền trong `Areas/Identity/Pages/Account/Register.cshtml.cs` và kiểm soát tệp tải lên trong `Areas/Admin/Controllers/GiaiDauController.cs` cùng `Services/ImageUploadService.cs`.

`Integration/EndpointTests.cs` và `Unit/UploadTests.cs` kiểm tra riêng biểu mẫu đăng ký và dịch vụ tải ảnh. Chưa có kiểm thử toàn bộ chuỗi này.

## vuln-0009 — Chèn mã qua tên võ sinh (stored XSS)

**Mức độ cao (High).** Họ tên và câu lạc bộ do người đăng ký tự nhập từng được ghép thẳng vào HTML ở bảng kết quả trang chủ, trang chấm điểm và gợi ý đối thủ của quản trị viên. Người đăng ký có thể chạy mã trong phiên đăng nhập của trọng tài hoặc quản trị viên.

Các trang này nay dùng `escapeHtml` trong `wwwroot/js/ui-feedback.js` hoặc `textContent`. `BaoCaoDACS.Tests/escape-html.test.js` kiểm tra các mẫu HTML của trang chấm điểm.
