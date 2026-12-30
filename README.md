# Hệ thống quản lý giải đấu Võ cổ truyền

**Tiếng Việt** · [English](README.en.md)

![CI](https://github.com/ThanhLongLG/VTCSCore/actions/workflows/ci.yml/badge.svg)

Đồ án chuyên ngành này xây dựng ứng dụng web giúp ban tổ chức quản lý giải đấu Võ cổ truyền từ lúc nhận đăng ký đến khi công bố kết quả. Vận động viên có thể đăng ký tham dự, thanh toán lệ phí và theo dõi lịch thi đấu.

## Tính năng chính

- **Lập lịch toàn giải tự động** (`/Admin/Bracket/Plan`): chia nhóm theo tuổi và cân nặng, xếp hạt giống theo Elo, rồi xếp giờ, sân và trọng tài cho mọi trận trong một lần xem trước và xác nhận.
- **Tự dời lịch khi trận trễ:** sau mỗi kết quả, các trận bị ảnh hưởng được đẩy giờ và trang giải của khán giả tự cập nhật.
- **Dự báo khả năng vô địch** của từng vận động viên, tính lại sau mỗi trận.
- Đăng ký giải và thanh toán lệ phí qua VNPay hoặc MoMo trong môi trường thử nghiệm (sandbox), hoặc qua cổng mô phỏng có sẵn để demo.
- Quản lý giải, tạo trận đấu, xem trước và xác nhận nhánh đấu (`Bracket`).
- Tra cứu lịch thi đấu, chấm điểm cho nội dung đối kháng và biểu diễn (`ChamDiem`).
- Khán giả xem điểm và đồng hồ trận đối kháng theo thời gian thực tại `/Live`, có bảng điểm toàn màn hình cho sàn đấu.
- Xem kết quả, theo dõi xếp hạng Elo và dự đoán thắng thua bằng AI (`Predict`).
- Quản lý người dùng, đăng tin tức và thống kê số người tham gia theo tháng.
- Trang công khai của từng giải (`/Tournament/Details/{id}`) có sơ đồ thi đấu và bảng xếp hạng Elo.

## Vai trò người dùng

| Vai trò | Quyền chính |
| --- | --- |
| Khách chưa đăng nhập | Xem tin tức, lịch thi đấu, trang giải, điểm trực tiếp và dự đoán kết quả |
| Khách hàng (`Customer`) | Đăng ký giải, thanh toán lệ phí, xem hồ sơ của mình. Mọi tài khoản tự đăng ký đều nhận vai trò này |
| Nhân viên (`Employee`) | Chấm điểm |
| Quản trị viên (`Admin`) | Chấm điểm và dùng toàn bộ khu vực `/Admin` |

## Công nghệ

| Thành phần | Công nghệ |
| --- | --- |
| Ứng dụng web | ASP.NET Core 8 MVC, Razor Pages cho ASP.NET Core Identity |
| Dữ liệu | Entity Framework Core 9 và SQL Server |
| Điểm trực tiếp | ASP.NET Core SignalR |
| Dự đoán kết quả | ML.NET với mô hình hồi quy logistic (`LbfgsLogisticRegression`) |
| Thanh toán | VNPay và MoMo (sandbox) |
| Giao diện | Bootstrap 5, Bootstrap Icons, SweetAlert2 và Chart.js, lưu sẵn trong dự án |
| Kiểm thử và CI | xUnit, Node.js, GitHub Actions, Docker Compose |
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

## Thuật toán

| Bài toán | Cách giải | Mã nguồn |
| --- | --- | --- |
| Xếp hạt giống | Thứ tự hạt giống chuẩn theo Elo, suất miễn đấu dành cho hạt giống cao, đổi chỗ để tránh hai người cùng CLB gặp nhau ở vòng đầu | `BracketSeeding` |
| Xếp lịch nhiều sân | List scheduling ưu tiên đường găng (critical path), sau đó thử cải thiện bằng tìm kiếm cục bộ. Ràng buộc: sân, trọng tài, thời gian nghỉ, thứ tự vòng đấu và khung giờ trong ngày | `ScheduleOptimizer` |
| Dời lịch khi trễ | Right-shift: giữ nguyên sân, trọng tài và thứ tự trận, chỉ đẩy giờ những trận không thể bắt đầu đúng lịch | `ScheduleRepair` |
| Dự báo vô địch | Quy hoạch động trên cây nhánh đấu với xác suất thắng theo Elo. Kết quả chính xác, không cần mô phỏng ngẫu nhiên | `ChampionshipForecast` |

Kết quả đo trên máy phát triển với SQL Server LocalDB và dữ liệu mẫu:

- Giải 62 vận động viên (51 trận, 3 sân) kết thúc lúc 13:50, trong khi cận dưới lý thuyết là 13:40.
- Trên 9 giải giả lập (39–200 vận động viên, 2–6 sân), lịch ngắn hơn 23–44% so với xếp lần lượt từng nhánh trên mỗi sân. Mỗi lần xếp mất không quá 39 ms.
- Với 30 trận sắp diễn ra, trang lịch thi đấu giảm từ 63 xuống 4 truy vấn, thời gian phản hồi trung vị từ 26,2 ms xuống 9,0 ms.

Kiểm thử đối chiếu bộ xếp lịch và bộ dời lịch với 200 trường hợp ngẫu nhiên mỗi bộ, và đối chiếu dự báo với phép vét cạn mọi kết quả của nhánh 8 người.

Giới hạn: hồ sơ vận động viên chưa có giới tính nên ban tổ chức cần kiểm tra từng nhóm trước khi xác nhận. Việc dời lịch chỉ áp dụng cho trận do chức năng lập lịch toàn giải tạo ra, trong cùng ngày và cùng giải.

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

## Cách dùng AI khi phát triển

Dự án có dùng AI để viết mã, theo một quy trình do tôi kiểm soát chứ không để AI tự làm tùy ý. Tôi quyết định ý tưởng, phạm vi và cách chia việc, rồi giao từng việc nhỏ cho công cụ AI qua [codex-bridge](https://github.com/ThanhLongLG/MCP_BRIDGE), một MCP server tôi phát triển trong dự án riêng.

1. **Thiết kế và phân việc:** tôi nêu ý tưởng và yêu cầu. Claude Code giúp viết thành kế hoạch gồm mục tiêu, các tệp liên quan và cách kiểm tra.
2. **Thực hiện:** Codex hoặc Gemini làm từng việc theo kế hoạch.
3. **Kiểm tra:** bộ kiểm thử chạy sau khi sửa mã. Với việc giao theo nhóm, một tác nhân AI khác rà soát thay đổi và có thể yêu cầu sửa lại.
4. **Hợp nhất:** thay đổi vào `main` qua Pull Request có CI. Tôi là người quyết định merge.

Mỗi việc có mục tiêu và phạm vi riêng, nên khi đổi ý tưởng cho trang web, tôi chỉ cần sửa kế hoạch và làm lại phần liên quan. Ví dụ, chức năng lập lịch toàn giải được chia thành các việc: xếp hạt giống, xếp lịch, giao diện, dời lịch và dự báo vô địch.

Commit có Claude tham gia được ghi `Co-Authored-By`.

## Ảnh chụp màn hình

Dữ liệu trong ảnh là dữ liệu mẫu.

**Sơ đồ thi đấu và khả năng vô địch, vừa tự dời lịch sau một trận trễ**

![Sơ đồ thi đấu và khả năng vô địch](docs/screenshots/nhanh-dau.png)

**Lịch dự kiến theo từng sân khi lập lịch toàn giải**

![Lịch dự kiến theo từng sân](docs/screenshots/lap-lich.png)

**Lịch thi đấu công khai**

![Lịch thi đấu](docs/screenshots/lich-thi-dau.png)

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

- .NET 8 SDK.
- SQL Server hoặc SQL Server Express LocalDB với xác thực Windows.
- Công cụ `dotnet-ef` phiên bản 9.x tương thích với EF Core của dự án.
- Node.js 18 trở lên để chạy kiểm thử JavaScript.

## Cài đặt và chạy

### 1. Tải mã nguồn

```sh
git clone https://github.com/ThanhLongLG/VTCSCore.git
cd VTCSCore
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

Nếu chưa có `dotnet-ef`, cài bằng `dotnet tool install --global dotnet-ef --version 9.*`. Mở địa chỉ ứng dụng hiển thị trong cửa sổ dòng lệnh.

Ứng dụng chỉ tạo tài khoản quản trị khi khởi động trong môi trường `Development` nếu bạn đã cấu hình cả email và mật khẩu, và email chưa được sử dụng. Thay hai giá trị giữ chỗ bên dưới rồi chạy các lệnh sau từ thư mục gốc của dự án trước khi khởi động lại ứng dụng.

```bash
dotnet user-secrets set "SeedAdmin:Email" "<ADMIN_EMAIL>" --project BaoCaoDACS
dotnet user-secrets set "SeedAdmin:Password" "<ADMIN_PASSWORD>" --project BaoCaoDACS
```

### 5. Nạp dữ liệu mẫu (tùy chọn)

Sau khi áp dụng migration, chạy lệnh sau với tên cơ sở dữ liệu thử nghiệm của bạn. Tệp tạo một giải bắt đầu hôm nay với 62 vận động viên.

```sh
sqlcmd -S "(localdb)\MSSQLLocalDB" -d BaoCaoDACCS2 -f 65001 -i docs/demo-data.sql
```

Đăng nhập bằng tài khoản quản trị, mở **Sơ đồ thi đấu → Lập lịch toàn giải**, chọn "Giải Võ cổ truyền mở rộng", nhập tên sân và trọng tài rồi bấm **Xem trước**.

## Huấn luyện mô hình AI

Đặt `ConnectionStrings:QLTAPVO` trong [BaoCaoDACS.MLTrain/appsettings.json](BaoCaoDACS.MLTrain/appsettings.json) trỏ tới cơ sở dữ liệu có ít nhất **10 trận đấu hợp lệ**. Nếu thiếu dữ liệu, chương trình dừng trước khi huấn luyện.

```sh
dotnet run --project BaoCaoDACS.MLTrain
```

Chương trình ghi mô hình `match_predictor.zip` và báo cáo đánh giá `match_predictor.metrics.json` vào `BaoCaoDACS/wwwroot/Models/`. Khởi động lại ứng dụng web để nạp mô hình mới.

Mô hình đi kèm được huấn luyện từ 64 trận. Khi huấn luyện thử với 51 trận đầu và đánh giá trên 13 trận sau cùng, độ chính xác là 61,5% và AUC là 0,74. Tập dữ liệu này còn nhỏ nên kết quả dự đoán chỉ để tham khảo.

## Chạy kiểm thử

Chạy bộ kiểm thử xUnit, sau đó dùng Node.js kiểm tra thành phần chọn tùy chỉnh và hàm chống chèn mã HTML.

```sh
dotnet test BaoCaoDACS.Tests
node BaoCaoDACS.Tests/custom-select.opt-in.test.js
node BaoCaoDACS.Tests/escape-html.test.js
```

CI chạy các lệnh trên cho mỗi Pull Request vào `main`.

## Cấu trúc thư mục

```text
BaoCaoDACS/               Ứng dụng web
├── Areas/
│   ├── Admin/            Quản trị giải đấu
│   └── Identity/         Tài khoản và xác thực
├── Controllers/          Xử lý yêu cầu
├── Extensions/           Đăng ký dịch vụ ứng dụng
├── Hubs/                 Kết nối SignalR cho điểm trực tiếp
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
docs/                     Ảnh chụp, dữ liệu mẫu, quy ước giao diện và báo cáo bảo mật
scripts/                  Kiểm tra nhanh image Docker trong CI
```

## Đóng góp

Xem [hướng dẫn đóng góp](CONTRIBUTING.md) trước khi tạo nhánh và mở Pull Request. Khi sửa giao diện, xem thêm [quy ước giao diện](docs/ui-guide.md).

## Bảo mật

Xem [báo cáo rà soát bảo mật](docs/security-audit.md). Ứng dụng vẫn ghi nhận đăng ký trước khi xác nhận thanh toán và chưa chặn người chưa trả phí thi đấu. Chỉ dùng tính năng này để demo.

Nếu phát hiện lỗ hổng, hãy [gửi báo cáo riêng tư](SECURITY.md).

## Tác giả

[ThanhLongLG](https://github.com/ThanhLongLG) và [những người đóng góp](https://github.com/ThanhLongLG/VTCSCore/graphs/contributors).
