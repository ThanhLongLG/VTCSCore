# Hướng dẫn đóng góp

## Quy trình làm việc

Giữ nhánh `main` luôn ở trạng thái có thể biên dịch và chạy được. Không đẩy thay đổi trực tiếp lên `main`.

1. Cập nhật `main` và tạo nhánh riêng theo mục đích thay đổi.
2. Chia công việc thành các commit nhỏ. Mỗi commit giải quyết một việc và có thể kiểm tra độc lập.
3. Chạy các bước kiểm tra bên dưới, sau đó đẩy nhánh của bạn lên GitHub.
4. Mở Pull Request (PR) vào `main`. Mô tả cách kiểm tra, liên kết issue liên quan và đính kèm ảnh nếu thay đổi giao diện.

| Tiền tố nhánh | Mục đích | Ví dụ |
| --- | --- | --- |
| `feat/` | Thêm tính năng | `feat/xem-truoc-nhanh-dau` |
| `fix/` | Sửa lỗi | `fix/ghi-diem-trung` |
| `chore/` | Bảo trì dự án | `chore/cap-nhat-ef` |
| `docs/` | Cập nhật tài liệu | `docs/huan-luyen-ai` |

## Thông điệp commit

Dùng Conventional Commits theo mẫu `loại(phạm vi): mô tả ngắn`. Có thể bỏ phần phạm vi.

```text
feat(bracket): thêm bước xem trước nhánh đấu
fix(chamdiem): ngăn ghi kết quả hai lần cho cùng một trận
style(css): căn lại thụt lề trong tệp giao diện nhánh đấu
chore: cập nhật phiên bản công cụ EF Core
docs: hướng dẫn cấu hình thanh toán thử nghiệm
refactor: tách phần định dạng hạng cân khỏi dịch vụ tạo nhánh
test: kiểm tra trường hợp nhánh đấu có số vận động viên lẻ
```

Kiểm tra danh sách tệp trước khi commit. Loại bỏ thư mục `bin/`, `obj/`, `publish/` và mọi khóa bí mật. Xem [hướng dẫn cấu hình User Secrets](README.md#3-cấu-hình-thanh-toán-thử-nghiệm).

## Quy ước viết mã

- Tuân thủ [`.editorconfig`](.editorconfig).
- Dùng `async/await` cho các thao tác truy vấn và ghi dữ liệu bằng EF Core.
- Nhận dữ liệu biểu mẫu qua ViewModel chỉ chứa các trường được phép sửa. Tránh liên kết trực tiếp biểu mẫu với entity.
- Thêm `[ValidateAntiForgeryToken]` cho action POST xử lý biểu mẫu.
- Dùng `textContent` để hiển thị văn bản do người dùng nhập. Không đưa dữ liệu này vào `innerHTML`.

## Thay đổi cơ sở dữ liệu

Khi thay đổi lược đồ, thay `TenMigration` bằng tên mô tả thay đổi và chạy từ thư mục gốc.

```sh
dotnet ef migrations add TenMigration --project BaoCaoDACS
```

Đọc lại `Up()` và `Down()`, sau đó thử áp dụng trên cơ sở dữ liệu phát triển.

```sh
dotnet ef database update --project BaoCaoDACS
```

Commit cùng lúc tệp migration `.cs`, tệp `.Designer.cs` tương ứng và `AppDbContextModelSnapshot.cs` trong `BaoCaoDACS/Migrations/`.

## Kiểm tra trước khi mở PR

Chạy lần lượt các lệnh sau từ thư mục gốc.

```sh
dotnet build BaoCaoDACS.sln
dotnet run --project BaoCaoDACS.Tests
node BaoCaoDACS.Tests/custom-select.opt-in.test.js
```

Có thể kiểm tra thêm định dạng mã bằng `dotnet format --verify-no-changes`.
