# Traditional Martial Arts Tournament Management System

[Tiếng Việt](README.md) · **English**

![CI](https://github.com/ThanhLongLG/VTCSCore/actions/workflows/ci.yml/badge.svg)

This specialized course project is a web application that helps organizers run Vietnamese traditional martial arts (Võ cổ truyền) tournaments, from registration to published results. Athletes can register, pay the entry fee and follow the match schedule. The user interface is in Vietnamese.

## Main features

- **Automatic scheduling for a whole tournament** (`/Admin/Bracket/Plan`): groups athletes by age and weight, seeds them by Elo, then assigns times, courts and referees to every match in a single preview-and-confirm step.
- **Automatic rescheduling when a match runs late:** after each result, affected matches are pushed back and the public tournament page updates by itself.
- **Championship forecast** for each athlete, recalculated after every match.
- Tournament registration and fee payment through VNPay or MoMo in their sandbox environments, or through a built-in mock gateway for demos.
- Tournament management, match creation, and bracket preview and confirmation (`Bracket`).
- Match schedule lookup, and scoring for combat and performance events (`ChamDiem`).
- Real-time scores and match clock for combat matches at `/Live`, with a full-screen scoreboard for the arena.
- Results, Elo rankings and AI win/loss predictions (`Predict`).
- User management, news publishing and monthly participation statistics.
- A public page for each tournament (`/Tournament/Details/{id}`) with its bracket and Elo rankings.

## User roles

| Role | Main permissions |
| --- | --- |
| Guest (not signed in) | View news, schedules, tournament pages, live scores and match predictions |
| `Customer` | Register for tournaments, pay fees and view their own profile. Every self-registered account gets this role |
| `Employee` | Score matches |
| `Admin` | Score matches and use the whole `/Admin` area |

## Technology

| Component | Technology |
| --- | --- |
| Web application | ASP.NET Core 8 MVC, with Razor Pages for ASP.NET Core Identity |
| Data | Entity Framework Core 9 and SQL Server |
| Live scores | ASP.NET Core SignalR |
| Match prediction | ML.NET with a logistic regression model (`LbfgsLogisticRegression`) |
| Payments | VNPay and MoMo (sandbox) |
| User interface | Bootstrap 5, Bootstrap Icons, SweetAlert2 and Chart.js, all bundled with the project |
| Testing and CI | xUnit, Node.js, GitHub Actions, Docker Compose |
| Tournament status updates | `TournamentStatusBackgroundService`, a `BackgroundService` running in the background |

## Architecture

```mermaid
flowchart TD
    browser[Browser] --> mvc["ASP.NET Core MVC · Controllers and Areas"]
    mvc --> services["Registration, bracket and Elo ranking services"]
    services --> ef[EF Core] --> db[(SQL Server)]
    mvc --> upload[ImageUploadService] --> images["wwwroot/images"]
    mvc --> predict[Prediction service] --> pool[PredictionEnginePool]
    pool --> model["ML.NET · wwwroot/Models/match_predictor.zip"]
    mvc --> live["LiveScoreHub · SignalR"] --> browser
    mvc --> payment[Payment services] --> gateway["VNPay and MoMo · sandbox"]
    worker["TournamentStatusBackgroundService updates tournament status"] --> ef
```

## Algorithms

| Problem | Approach | Source |
| --- | --- | --- |
| Seeding | Standard seed order by Elo, byes for the top seeds, and swaps to keep athletes from the same club apart in the first round | `BracketSeeding` |
| Multi-court scheduling | List scheduling that prioritizes the critical path, followed by local search to improve the result. Constraints: courts, referees, rest time, round order and daily hours | `ScheduleOptimizer` |
| Rescheduling after delays | Right-shift: courts, referees and match order stay the same, and only matches that can no longer start on time are moved | `ScheduleRepair` |
| Championship forecast | Dynamic programming over the bracket tree with Elo win probabilities. The result is exact and needs no random simulation | `ChampionshipForecast` |

Measured on the development machine with SQL Server LocalDB and sample data:

- A tournament with 62 athletes (51 matches, 3 courts) finishes at 13:50, against a theoretical lower bound of 13:40.
- Across 9 simulated tournaments (39–200 athletes, 2–6 courts), schedules are 23–44% shorter than running the brackets one after another on each court. Each scheduling run takes at most 39 ms.
- With 30 upcoming matches, the schedule page went from 63 queries to 4, and its median response time from 26.2 ms to 9.0 ms.

The tests check the scheduler and the rescheduler against 200 random cases each, and compare the forecast with an exhaustive enumeration of every outcome of an 8-athlete bracket.

Limitations: athlete profiles do not record gender yet, so organizers need to review each group before confirming. Rescheduling only applies to matches created by the whole-tournament scheduler, within the same day and the same tournament.

## Technical highlights

- The server assigns the customer role at registration. Only administrators and employees can score matches.
- `ImageUploadService` checks file size, extension and signature. The server generates image names from GUIDs.
- `PredictionEnginePool` loads the model once and provides separate prediction engines for concurrent requests.
- List pages use asynchronous queries, pagination and `AsNoTracking()` for read-only data.
- The application compresses responses and caches public news pages for 60 seconds.
- `TournamentRegistrationService` handles tournament registration. `ScoreFormOptionsService` prepares the options for the scoring form.
- `LiveScoreHub` lets anyone watch scores, but only referees and administrators can send them. Scores in progress live in the memory of a single server; the database stores only the final result.
- `AddApplicationServices` keeps service registration in one place, in the `Extensions/` folder.
- The xUnit suite uses `WebApplicationFactory`, EF Core InMemory and fake authentication for integration tests. CI measures code coverage.

## How AI was used in development

AI wrote code in this project, within a process that I control rather than being left to work freely. I decide the ideas, the scope and how the work is divided, then hand each small task to AI tools through [codex-bridge](https://github.com/ThanhLongLG/MCP_BRIDGE), an MCP server I develop as a separate project.

1. **Design and task breakdown:** I provide the idea and requirements. Claude Code helps turn them into a plan with a goal, the files involved and a way to check the result.
2. **Implementation:** Codex or Gemini carries out each task according to the plan.
3. **Verification:** the test suite runs after code changes. For tasks handed to a team of agents, a different AI agent reviews the changes and can request fixes.
4. **Merging:** changes reach `main` through pull requests with CI. I make the decision to merge.

Each task has its own goal and scope, so when I change an idea for the website, I only need to revise the plan and redo the related part. For example, the whole-tournament scheduler was split into seeding, scheduling, user interface, rescheduling and championship forecast tasks.

Commits that Claude contributed to are marked `Co-Authored-By`.

## Screenshots

The screenshots show sample data.

**Bracket and championship chances, just after a late match triggered rescheduling**

![Bracket and championship chances](docs/screenshots/nhanh-dau.png)

**Proposed schedule for each court when planning a whole tournament**

![Proposed schedule for each court](docs/screenshots/lap-lich.png)

**Public match schedule**

![Match schedule](docs/screenshots/lich-thi-dau.png)

## Run with Docker

Install Docker with Compose support. From the repository root, copy the sample configuration file.

```sh
cp .env.example .env
```

Change `MSSQL_SA_PASSWORD` in `.env`. If you need an administrator account, fill in both `SEED_ADMIN_EMAIL` and `SEED_ADMIN_PASSWORD`. Use this configuration only for trying the application on your own machine.

```sh
docker compose up --build
```

Open [http://localhost:8080](http://localhost:8080). Compose waits for SQL Server to be ready, then starts the application in the `Development` environment. The application applies migrations before creating roles and accounts. The `Database:MigrateOnStartup` option is off by default and turned on in Compose.

CI builds the Docker image on Linux and runs a quick check of the application's pages and static files.

## Requirements for running directly

- .NET 8 SDK.
- SQL Server or SQL Server Express LocalDB with Windows authentication.
- The `dotnet-ef` tool, version 9.x, compatible with the project's EF Core version.
- Node.js 18 or later to run the JavaScript tests.

## Installation

### 1. Get the source code

```sh
git clone https://github.com/ThanhLongLG/VTCSCore.git
cd VTCSCore
```

Run the following commands from the repository root.

### 2. Configure SQL Server

In [BaoCaoDACS/appsettings.json](BaoCaoDACS/appsettings.json), change `ConnectionStrings:QLTAPVO` to point to your server and database. This example uses LocalDB with the current Windows account.

```json
{
  "ConnectionStrings": {
    "QLTAPVO": "Server=(localdb)\\MSSQLLocalDB;Database=BaoCaoDACCS2;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

### 3. Configure test payments

The `Development` environment enables a **mock payment** gateway (`Payment:EnableMock`), shown in the interface as "Thanh toán mô phỏng". It needs no keys or network access and creates no real transactions: choose success or failure to see the fee status change. Payments made this way are recorded as "Đã thanh toán (mô phỏng)", meaning "Paid (mock)". Other environments disable this gateway by default.

You only need the step below to try VNPay or MoMo. Replace each value in angle brackets with your own sandbox credentials. Store the keys in the web project's User Secrets for the `Development` environment. Do not put them in `appsettings.json`.

```sh
dotnet user-secrets set "MomoAPI:SecretKey" "<MOMO_SECRET_KEY>" --project BaoCaoDACS
dotnet user-secrets set "MomoAPI:AccessKey" "<MOMO_ACCESS_KEY>" --project BaoCaoDACS
dotnet user-secrets set "Vnpay:TmnCode" "<VNPAY_TMN_CODE>" --project BaoCaoDACS
dotnet user-secrets set "Vnpay:HashSecret" "<VNPAY_HASH_SECRET>" --project BaoCaoDACS
```

### 4. Apply migrations and start

```sh
dotnet ef database update --project BaoCaoDACS
dotnet run --project BaoCaoDACS
```

If you do not have `dotnet-ef`, install it with `dotnet tool install --global dotnet-ef --version 9.*`. Open the application address shown in the terminal.

The application creates an administrator account at startup only in the `Development` environment, when both an email and a password are configured and the email is not already in use. Replace the two placeholders below and run these commands from the repository root before restarting the application.

```bash
dotnet user-secrets set "SeedAdmin:Email" "<ADMIN_EMAIL>" --project BaoCaoDACS
dotnet user-secrets set "SeedAdmin:Password" "<ADMIN_PASSWORD>" --project BaoCaoDACS
```

### 5. Load sample data (optional)

After applying the migrations, run this command with the name of your test database. The script creates a tournament that starts today with 62 athletes.

```sh
sqlcmd -S "(localdb)\MSSQLLocalDB" -d BaoCaoDACCS2 -f 65001 -i docs/demo-data.sql
```

Sign in as an administrator, open **Sơ đồ thi đấu → Lập lịch toàn giải** (Bracket → Schedule whole tournament), select "Giải Võ cổ truyền mở rộng", enter the court and referee names, then click **Xem trước** (Preview).

## Train the AI model

Set `ConnectionStrings:QLTAPVO` in [BaoCaoDACS.MLTrain/appsettings.json](BaoCaoDACS.MLTrain/appsettings.json) to a database with at least **10 valid matches**. With less data, the program stops before training.

```sh
dotnet run --project BaoCaoDACS.MLTrain
```

The program writes the model `match_predictor.zip` and the evaluation report `match_predictor.metrics.json` to `BaoCaoDACS/wwwroot/Models/`. Restart the web application to load the new model.

The included model was trained on 64 matches. In an evaluation that trained on the first 51 matches and tested on the last 13, accuracy was 61.5% and AUC was 0.74. This dataset is still small, so treat the predictions as a rough guide only.

## Run the tests

Run the xUnit suite, then use Node.js to check the custom select component and the HTML-escaping function.

```sh
dotnet test BaoCaoDACS.Tests
node BaoCaoDACS.Tests/custom-select.opt-in.test.js
node BaoCaoDACS.Tests/escape-html.test.js
```

CI runs these tests for every pull request to `main`.

## Folder structure

```text
BaoCaoDACS/               Web application
├── Areas/
│   ├── Admin/            Tournament administration
│   └── Identity/         Accounts and authentication
├── Controllers/          Request handling
├── Extensions/           Application service registration
├── Hubs/                 SignalR connections for live scores
├── Models/               Data models
├── Reponsitory/          Data access and business logic
├── Services/             Application services
├── Libraries/            Integration libraries
├── Migrations/           Database change history
├── Views/                Razor views
└── wwwroot/              Static files and the prediction model
BaoCaoDACS.MLTrain/       Model training and evaluation
BaoCaoDACS.Tests/         C# and JavaScript tests
├── Unit/                 Unit tests
└── Integration/          Integration tests
docs/                     Screenshots, sample data, UI guide and security report
scripts/                  Quick check of the Docker image in CI
```

## Contributing

Read the [contributing guide](CONTRIBUTING.md) (in Vietnamese) before creating a branch and opening a pull request. For interface changes, also see the [UI guide](docs/ui-guide.md).

## Security

See the [security review report](docs/security-audit.md) (in Vietnamese). The application still records registrations before payment is confirmed and does not stop athletes with unpaid fees from competing. Use this feature for demos only.

If you find a vulnerability, please [report it privately](SECURITY.md) (instructions in Vietnamese).

## Author

[ThanhLongLG](https://github.com/ThanhLongLG) and [contributors](https://github.com/ThanhLongLG/VTCSCore/graphs/contributors).
