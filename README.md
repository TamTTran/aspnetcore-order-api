# Order API — ASP.NET Core 8 sample

A small but production-shaped REST API for sales orders: catalogue pricing, **credit-limit (receivables) control**, order lifecycle, JWT with roles, and a Dapper-based sales report.
It shows how I structure backend work for clients: clear layers, validation, consistent errors, tests, Docker and CI.

![.NET 8](https://img.shields.io/badge/.NET-8-512BD4) ![EF Core](https://img.shields.io/badge/EF%20Core-8-blue) ![Docker](https://img.shields.io/badge/Docker-ready-2496ED)

## Features

| Area | What's inside |
|---|---|
| API | ASP.NET Core 8 Web API, controllers, Swagger/OpenAPI with JWT "Authorize" button |
| Data | EF Core 8 (SQL Server) for writes, **Dapper** for the read-side report, seeded demo data |
| Business rules | Prices always taken from the catalogue (never from the client); credit limit checked against open confirmed orders; status transitions guarded |
| Security | JWT bearer auth, role-based endpoints (`Sales`, `Admin`) |
| Errors | Domain errors mapped to RFC 7807 `ProblemDetails` (422 / 404 / 500) |
| Ops | `/health` endpoint (incl. DB check), multi-stage Dockerfile, docker-compose with SQL Server |
| CI/CD | Azure DevOps YAML pipeline (build → test → image) and GitHub Actions |
| Tests | xUnit tests for the order service (pricing, credit limit, lifecycle, paging) |

## Run it

**Zero setup (in-memory DB):**
```bash
dotnet run --project src/OrderApi
# open http://localhost:5000/swagger (port shown in the console)
```

**With SQL Server (Docker):**
```bash
docker compose up --build
# open http://localhost:8080/swagger
```

**Tests:**
```bash
dotnet test
```

## Try it in Swagger

1. `POST /api/auth/login` with `{ "username": "admin", "password": "admin123" }` → copy `accessToken`
2. Click **Authorize** and paste the token
3. `POST /api/orders`
   ```json
   { "customerId": 2, "lines": [ { "productId": 2, "quantity": 30 } ] }
   ```
4. `POST /api/orders/{id}/confirm`, then create another big order for customer 2 → **422 Credit limit exceeded**
5. `GET /api/reports/daily-sales` (Admin) → daily revenue via Dapper

## Endpoints

| Method | Route | Role |
|---|---|---|
| POST | `/api/auth/login` | anonymous |
| GET | `/api/orders?customerId=&page=&pageSize=` | any user |
| GET | `/api/orders/{id}` | any user |
| POST | `/api/orders` | any user |
| POST | `/api/orders/{id}/confirm` | any user |
| POST | `/api/orders/{id}/cancel` | Admin |
| GET | `/api/reports/daily-sales?from=&to=` | Admin |
| GET | `/health` | anonymous |

## Project layout

```
src/OrderApi
 ├─ Controllers/   thin HTTP layer
 ├─ Services/      business rules (OrderService), Dapper report, JWT issuing
 ├─ Data/          EF Core DbContext + seed data
 ├─ Models/        entities
 └─ Dtos/          request/response contracts with validation
tests/OrderApi.Tests   xUnit tests (EF Core in-memory)
```

## Notes

- Demo users and the JWT key live in `appsettings.json` for convenience only. In real projects they come from a secret store / identity provider.
- `EnsureCreated()` is used to keep the demo zero-setup; real projects use EF Core migrations.

---

Need something like this built, extended or fixed? I do ASP.NET Core / .NET backend work: bug fixes, REST APIs, SQL Server / Oracle query tuning and integrations.
