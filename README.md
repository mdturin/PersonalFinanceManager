# PersonalFinanceManager

[![CI](https://github.com/mdturin/PersonalFinanceManager/actions/workflows/ci.yml/badge.svg)](https://github.com/mdturin/PersonalFinanceManager/actions/workflows/ci.yml)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

A personal finance API in ASP.NET Core 8. It tracks accounts, transactions, categories, budgets and alerts per user, and serves the numbers behind a dashboard. The Angular front end lives in [PersonalFinanceManager.Dashboard](https://github.com/mdturin/PersonalFinanceManager.Dashboard).

## What it does

- **Auth:** registration and login with ASP.NET Core Identity, JWT access tokens, refresh tokens, password change and reset.
- **Money:** accounts, transactions (income, expense, transfer), categories, budgets and budget alerts, all scoped to the signed-in user.
- **Dashboard:** total balance, income, expense and saving; top expense categories; expense trend by month; income vs. expense for the year.
- **API docs:** Swagger UI with a Bearer token button.

## Architecture

Clean architecture in four projects. Dependencies point inwards.

```
PersonalFinanceManager.API             Controllers, DI setup, Swagger, auth middleware
        │
        ▼
PersonalFinanceManager.Application     Services (Auth, Token, Dashboard, …), DTOs, interfaces
        │
        ▼
PersonalFinanceManager.Infrastructure  EF Core DbContext (SQLite), migrations, LiteDB config store
        │
        ▼
PersonalFinanceManager.Core            Entities, enums, settings. No dependencies.
```

| Layer | Stack |
|---|---|
| Web | ASP.NET Core 8, Swashbuckle |
| Auth | ASP.NET Core Identity, JWT bearer |
| Data | EF Core 8 with SQLite; LiteDB for app config |
| Tests | xUnit, EF Core on in-memory SQLite |

## Run it locally

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
# 1. The JWT signing key is not in the repo. Set one for your machine:
dotnet user-secrets set "JwtSettings:SecretKey" "$(openssl rand -base64 48)" --project src/PersonalFinanceManager.API

# 2. Create the SQLite database:
dotnet tool install --global dotnet-ef   # once
dotnet ef database update --project src/PersonalFinanceManager.Infrastructure --startup-project src/PersonalFinanceManager.API

# 3. Run the API (Swagger at http://localhost:5000/swagger):
dotnet run --project src/PersonalFinanceManager.API
```

The API refuses to start if the JWT key is missing. Outside Development (for example in Docker), pass the key as an environment variable:

```bash
docker compose build
docker run -p 8080:8080 -e JwtSettings__SecretKey="<a long random key>" personalfinancemanager
```

## Tests

```bash
dotnet test
```

The tests cover token generation and validation (claims, expiry, a token signed with a different key is rejected) and the dashboard queries, run against a real SQLite database in memory so the LINQ is translated to SQL the same way as in the API. GitHub Actions runs build and tests on every push and pull request.

## License

[MIT](LICENSE)
