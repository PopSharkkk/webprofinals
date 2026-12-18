# TeamUp

A teammate finder for students looking for partners in hackathons, Gemastik, PKM, or course projects based on skills and open roles.

Built with ASP.NET Core MVC for EF234301 Web Programming (D) Finals, Informatics, Institut Teknologi Sepuluh Nopember.

- **Live Website:** [https://teamup.flyasp.net/](https://teamup.flyasp.net/)
- **Documents:** [Final Exam Report (`docs/Report.pdf`)](docs/Report.pdf) · [Academic Integrity Declaration (`docs/Declaration.pdf`)](docs/Declaration.pdf)

## Team

| NRP        | Name                           | Focus    | GitHub                                                       |
| ---------- | ------------------------------ | -------- | ------------------------------------------------------------ |
| 5025251024 | Rinaltra Nabasa Simanungkalit  | Frontend | [PopSharkkk](https://github.com/PopSharkkk)                  |
| 5025251098 | Wistara Banyu Kayana           | Backend  | [wistarabanyukayana](https://github.com/wistarabanyukayana) |

## Tech stack

| Layer    | Technology                                    | Version |
| -------- | --------------------------------------------- | ------- |
| Runtime  | .NET / ASP.NET Core MVC (Razor Views)         | 10      |
| Auth     | ASP.NET Core Identity (cookie authentication) | 10      |
| Database | SQLite via Entity Framework Core              | 10      |
| Styling  | Tailwind CSS                                  | 4       |
| Tests    | xUnit + `WebApplicationFactory`               | 2.9     |

## Database design

The data models and generated SQLite DDL are in [`docs/`](docs):

- Conceptual data model: [`docs/CDM.png`](docs/CDM.png)
- Physical data model: [`docs/PDM.png`](docs/PDM.png)
- DDL: [`docs/TeamUp_PDM_create.sql`](docs/TeamUp_PDM_create.sql)

| Table              | Holds                                                         |
| ------------------ | ------------------------------------------------------------- |
| `users`            | Accounts: username, email, password hash, last login          |
| `student_profiles` | Student info: full name, NRP, major, batch, bio, links        |
| `skills`           | Reusable skill tags (`engineering`, `design`, `data_ai`, etc.) |
| `student_skills`   | Skills per student with proficiency level                     |
| `project_posts`    | Competition/project posts (hackathon, Gemastik, PKM, course)  |
| `open_roles`       | Role slots per post with required slot count and status       |
| `role_skills`      | Required skill tags per open role                             |
| `join_requests`    | Applications to an open role (`pending`, `accepted`, etc.)    |
| `bookmarks`        | Saved posts per user                                          |

### Conceptual Data Model (CDM)

![Conceptual Data Model](docs/CDM.png)

### Physical Data Model (PDM)

![Physical Data Model](docs/PDM.png)

## Running locally

With Docker:

```bash
git clone https://github.com/PopSharkkk/webprofinals.git
cd webprofinals
docker compose up --build
```

Open http://localhost:8080. The SQLite file is stored in the `teamup-data` volume.

Without Docker (needs .NET 10 SDK and Node 24):

```bash
npm ci
npm run build:css
dotnet run --project src/TeamUp.Web
```

For frontend work with CSS live reload, run `npm run watch:css` in one terminal and `dotnet watch --project src/TeamUp.Web` in another.

Set `DB_PATH` to change where the SQLite database file is stored (defaults to `data/teamup.db`).

## Checks and tests

```bash
scripts/ci.sh                       # format check, CSS build, compile, xUnit tests
scripts/smoke.sh http://localhost:8080
```

GitHub Actions runs `scripts/ci.sh` on every push to `main` and on every pull request.

## Deployment

Live at **[https://teamup.flyasp.net/](https://teamup.flyasp.net/)** — hosted on MonsterASP.NET (.NET 10 on IIS, persistent SQLite storage). See [`docs/DEPLOYMENT.md`](docs/DEPLOYMENT.md) for build, publish, and HTTPS setup steps.

## Project structure

```text
src/TeamUp.Web/
  Domain/           [Backend]  EF Core entities matching the PDM schema
  Data/             [Backend]  AppDbContext, SQLite config, seeder
  Services/         [Backend]  Business rules, validation, ownership checks
  Controllers/      [Backend]  HTTP controllers
  ViewModels/       [Contract] Shared models passed from Controllers to Views
  Views/            [Frontend] Razor pages and reusable partials
  Styles/           [Frontend] Tailwind CSS v4 source
  wwwroot/          [Frontend] Static assets (compiled app.css is gitignored)
tests/              [Backend]  xUnit integration and unit tests
scripts/            CI and smoke test scripts
docs/               Architecture notes, plan, and data models
```
