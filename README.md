# Hệ thống quản lý giải đấu Võ cổ truyền

![CI](https://github.com/ThanhLongLG/HeThongQuanLyGiaiDauVoCoTruyen/actions/workflows/ci.yml/badge.svg)

Đồ án chuyên ngành này xây dựng ứng dụng web giúp ban tổ chức quản lý giải đấu Võ cổ truyền từ lúc nhận đăng ký đến khi công bố kết quả. Vận động viên có thể đăng ký tham dự, thanh toán lệ phí và theo dõi lịch thi đấu.

## Tính năng chính

- Đăng ký giải và thanh toán lệ phí qua VNPay hoặc MoMo trong môi trường thử nghiệm (sandbox), hoặc qua cổng mô phỏng có sẵn để demo.
- Quản lý giải, tạo trận đấu, xem trước và xác nhận nhánh đấu (`Bracket`).
- Tra cứu lịch thi đấu, chấm điểm cho nội dung đối kháng và biểu diễn (`ChamDiem`).
- Khán giả xem điểm và đồng hồ trận đối kháng theo thời gian thực tại `/Live`, có bảng điểm toàn màn hình cho sàn đấu.
- Xem kết quả, theo dõi xếp hạng Elo và dự đoán thắng thua bằng AI (`Predict`).
- Quản lý người dùng, đăng tin tức và thống kê số người tham gia theo tháng.
- Trang công khai của từng giải (`/Tournament/Details/{id}`) có sơ đồ thi đấu và bảng xếp hạng Elo.

## Công nghệ

| Thành phần | Công nghệ |
| --- | --- |
| Ứng dụng web | ASP.NET Core 10 MVC, Razor Pages cho ASP.NET Core Identity |
| Dữ liệu | Entity Framework Core 10 và SQL Server |
| Điểm trực tiếp | ASP.NET Core SignalR |
| Dự đoán kết quả | ML.NET với mô hình hồi quy logistic (`LbfgsLogisticRegression`) |
| Thanh toán | VNPay và MoMo (sandbox) |
| Cập nhật trạng thái giải | `TournamentStatusBackgroundService` chạy nền bằng `BackgroundService` |

## Kiến trúc

```mermaid
flowchart TD
    browser[Trình duyệt] --> mvc["ASP.NET Core MVC · Controllers và Areas"]
    mvc --> services["Dịch vụ đăng ký, chia nhánh và xếp hạng Elo"]
    services --> ef[EF Core] --> db[(SQL Server)]
    mvc --> upload[ImageUploadService] --> images["wwwroot/images"]
    mvc --> predict[Dịch vụ dự đoán] --> pool[PredictionEnginePool]
    pool --> model["ML.NET · wwwroot/Models/match_predictor.zip"]
    mvc --> live["LiveScoreHub · SignalR"] --> browser
    mvc --> payment[Dịch vụ thanh toán] --> gateway["VNPay và MoMo · sandbox"]
    worker["TournamentStatusBackgroundService cập nhật trạng thái giải"] --> ef
```

## Điểm kỹ thuật nổi bật

- Máy chủ gán quyền khách hàng khi đăng ký. Chỉ quản trị viên và nhân viên được chấm điểm.
- `ImageUploadService` kiểm tra kích thước, phần mở rộng và chữ ký tệp. Tên ảnh do máy chủ tạo bằng GUID.
- `PredictionEnginePool` nạp mô hình một lần và cấp bộ dự đoán riêng cho các yêu cầu đồng thời.
- Các trang danh sách dùng truy vấn bất đồng bộ, phân trang và `AsNoTracking()` khi chỉ đọc dữ liệu.
- Ứng dụng nén phản hồi và lưu kết quả trang tin công khai trong 60 giây.
- `TournamentRegistrationService` xử lý đăng ký giải. `ScoreFormOptionsService` chuẩn bị các lựa chọn cho biểu mẫu chấm điểm.
- `LiveScoreHub` cho mọi người xem điểm nhưng chỉ trọng tài và quản trị viên được gửi. Điểm đang chấm nằm trong bộ nhớ của một máy chủ; cơ sở dữ liệu chỉ lưu kết quả cuối.
- `AddApplicationServices` tập trung phần đăng ký dịch vụ trong thư mục `Extensions/`.
- Bộ kiểm thử xUnit dùng `WebApplicationFactory`, EF Core InMemory và xác thực giả lập cho kiểm thử tích hợp. CI đo độ bao phủ mã.

## Ảnh chụp màn hình

TODO — Bổ sung ảnh lịch thi đấu tại `docs/screenshots/lich-thi-dau.png` và ảnh nhánh đấu tại `docs/screenshots/nhanh-dau.png`.

## Chạy bằng Docker

Cài Docker có hỗ trợ Compose. Từ thư mục gốc của kho mã, sao chép tệp cấu hình mẫu.

```sh
cp .env.example .env
```

Đổi `MSSQL_SA_PASSWORD` trong `.env`. Nếu cần tài khoản quản trị, điền cả `SEED_ADMIN_EMAIL` và `SEED_ADMIN_PASSWORD`. Chỉ dùng cấu hình này để chạy thử trên máy cá nhân.

```sh
docker compose up --build
```

Mở [http://localhost:8080](http://localhost:8080). Compose chờ SQL Server sẵn sàng rồi khởi động ứng dụng trong môi trường `Development`. Ứng dụng áp dụng migration trước khi tạo vai trò và tài khoản. Tùy chọn `Database:MigrateOnStartup` mặc định tắt và được bật trong Compose.

CI tạo image Docker trên Linux và kiểm tra nhanh các trang cùng tệp tĩnh của ứng dụng.

## Yêu cầu khi chạy trực tiếp

- .NET 10 SDK. Nếu dùng Visual Studio, cần bản 2026 (18.0) trở lên; Visual Studio 2022 không hỗ trợ `net10.0`.
- SQL Server hoặc SQL Server Express LocalDB với xác thực Windows.
- Công cụ `dotnet-ef` phiên bản 10.x tương thích với EF Core của dự án.
- Node.js 18 trở lên để chạy kiểm thử JavaScript.

## Cài đặt và chạy

### 1. Tải mã nguồn

```sh
git clone https://github.com/ThanhLongLG/HeThongQuanLyGiaiDauVoCoTruyen.git
cd HeThongQuanLyGiaiDauVoCoTruyen
```

Chạy các lệnh tiếp theo từ thư mục gốc của kho mã.

### 2. Cấu hình SQL Server

Trong [BaoCaoDACS/appsettings.json](BaoCaoDACS/appsettings.json), sửa `ConnectionStrings:QLTAPVO` để trỏ tới máy chủ và cơ sở dữ liệu của bạn. Ví dụ sau dùng LocalDB với tài khoản Windows hiện tại.

```json
{
  "ConnectionStrings": {
    "QLTAPVO": "Server=(localdb)\\MSSQLLocalDB;Database=BaoCaoDACCS2;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

### 3. Cấu hình thanh toán thử nghiệm

Môi trường `Development` bật sẵn cổng **Thanh toán mô phỏng** (`Payment:EnableMock`). Cổng này không cần khóa hay mạng và không tạo giao dịch thật: chọn thành công hoặc thất bại để xem trạng thái lệ phí thay đổi. Khoản trả theo cách này được ghi là "Đã thanh toán (mô phỏng)". Các môi trường khác tắt cổng này theo mặc định.

Chỉ cần làm bước dưới đây nếu muốn thử VNPay hoặc MoMo. Thay từng giá trị trong dấu ngoặc nhọn bằng thông tin sandbox tương ứng. Lưu các khóa bằng User Secrets của dự án web trong môi trường `Development`. Không ghi khóa vào `appsettings.json`.

```sh
dotnet user-secrets set "MomoAPI:SecretKey" "<MOMO_SECRET_KEY>" --project BaoCaoDACS
dotnet user-secrets set "MomoAPI:AccessKey" "<MOMO_ACCESS_KEY>" --project BaoCaoDACS
dotnet user-secrets set "Vnpay:TmnCode" "<VNPAY_TMN_CODE>" --project BaoCaoDACS
dotnet user-secrets set "Vnpay:HashSecret" "<VNPAY_HASH_SECRET>" --project BaoCaoDACS
```

### 4. Áp dụng migration và khởi động

```sh
dotnet ef database update --project BaoCaoDACS
dotnet run --project BaoCaoDACS
```

Mở địa chỉ ứng dụng hiển thị trong cửa sổ dòng lệnh.

Ứng dụng chỉ tạo tài khoản quản trị khi khởi động trong môi trường `Development` nếu bạn đã cấu hình cả email và mật khẩu, và email chưa được sử dụng. Thay hai giá trị giữ chỗ bên dưới rồi chạy các lệnh sau từ thư mục gốc của dự án trước khi khởi động lại ứng dụng.

```bash
dotnet user-secrets set "SeedAdmin:Email" "<ADMIN_EMAIL>" --project BaoCaoDACS
dotnet user-secrets set "SeedAdmin:Password" "<ADMIN_PASSWORD>" --project BaoCaoDACS
```

## Huấn luyện mô hình AI

Đặt `ConnectionStrings:QLTAPVO` trong [BaoCaoDACS.MLTrain/appsettings.json](BaoCaoDACS.MLTrain/appsettings.json) trỏ tới cơ sở dữ liệu có ít nhất **10 trận đấu hợp lệ**. Nếu thiếu dữ liệu, chương trình dừng trước khi huấn luyện.

```sh
dotnet run --project BaoCaoDACS.MLTrain
```

Chương trình ghi mô hình `match_predictor.zip` và báo cáo đánh giá `match_predictor.metrics.json` vào `BaoCaoDACS/wwwroot/Models/`. Khởi động lại ứng dụng web để nạp mô hình mới.

## Chạy kiểm thử

Chạy bộ kiểm thử xUnit, sau đó kiểm tra hành vi của thành phần chọn tùy chỉnh bằng Node.js.

```sh
dotnet test BaoCaoDACS.Tests
node BaoCaoDACS.Tests/custom-select.opt-in.test.js
```

## Cấu trúc thư mục

```text
BaoCaoDACS/               Ứng dụng web
├── Areas/
│   ├── Admin/            Quản trị giải đấu
│   └── Identity/         Tài khoản và xác thực
├── Controllers/          Xử lý yêu cầu
├── Extensions/           Đăng ký dịch vụ ứng dụng
├── Models/               Mô hình dữ liệu
├── Reponsitory/          Truy cập dữ liệu và xử lý nghiệp vụ
├── Services/             Dịch vụ ứng dụng
├── Libraries/            Thư viện tích hợp
├── Migrations/           Lịch sử thay đổi cơ sở dữ liệu
├── Views/                Giao diện Razor
└── wwwroot/              Tệp tĩnh và mô hình dự đoán
BaoCaoDACS.MLTrain/       Huấn luyện và đánh giá mô hình
BaoCaoDACS.Tests/         Kiểm thử C# và JavaScript
├── Unit/                 Kiểm thử đơn vị
└── Integration/          Kiểm thử tích hợp
```

## Đóng góp

Xem [hướng dẫn đóng góp](CONTRIBUTING.md) trước khi tạo nhánh và mở Pull Request.

## Bảo mật

Xem [báo cáo rà soát bảo mật](docs/security-audit.md). Ứng dụng vẫn ghi nhận đăng ký trước khi xác nhận thanh toán và chưa chặn người chưa trả phí thi đấu. Chỉ dùng tính năng này để demo.

Nếu phát hiện lỗ hổng, hãy [gửi báo cáo riêng tư](SECURITY.md).

## Tác giả

Thành viên nhóm: TODO
