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

Thông điệp commit, tiêu đề PR, mô tả PR và bình luận trên PR đều phải viết bằng tiếng Anh.

Giới hạn dòng tiêu đề commit ở 72 ký tự, kể cả tiền tố. Sau dấu hai chấm, bắt đầu phần mô tả bằng động từ ở dạng mệnh lệnh, viết thường chữ cái đầu và không đặt dấu chấm cuối dòng. Có thể thêm phần thân để giải thích lý do thay đổi.

```text
feat(bracket): add bracket preview step
fix(chamdiem): prevent saving a match result twice
style(css): fix indentation in bracket stylesheet
chore: update EF Core tooling version
docs: document sandbox payment configuration
refactor: extract weight-class formatting from bracket service
test: cover brackets with an odd number of fighters
```

Không nên dùng `message`, `sửa lỗi`, `bản sửa đổi`.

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
