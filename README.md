# ArkaPro.Financial.Api

The financial service for client companies: receivables and payables (titles, installments, partial settlements), cash movements, accounts, categories, counterparties (suppliers) and the financial dashboard.

- .NET 10, four layers (Domain, Application, Infrastructure, Api). Own database `ARKAPRO_FINANCIAL`. Port 5180 locally, 8080 in the container.
- **Internal network only.** The browser reaches it through the BFF (`/api/financial/**`), which attaches the RS256 token from the Auth service. arkapro-api sends approved budgets to it.
- **Module `module.financial`:** a resource of type *Module* in the panel, off by default. Turn it on per plan or per client.
  - **Off:** only the management screens and routes are blocked (403 `module_disabled`). Approved budgets are still recorded.
  - **Panel down:** the last known value applies, cached in Redis for 60 s and stored in the `MODULO_EMPRESA` table. A company that was never looked up stays blocked.

## Approved budget → receivable

arkapro-api marks the budget in the `FINANCEIRO_SINCRONIZACAO` queue in the same transaction as the change. A job (every 10 s, retrying with backoff up to 6 h) sends the current state to `POST internal/budgets/sync`.

| Budget payment terms | Installments |
|---|---|
| `Percentage` p | Down payment of p% on approval + the rest at +30 days (100 or empty = paid in full) |
| `Installments` n | n installments every 30 days, the first on approval |
| `DownPayment` v | Down payment v on approval + the rest at +30 days |

- **Budget edited after approval:** paid and partially paid installments stay as they are. Open installments are recalculated to the new balance.
- **Budget deleted:** the open balance is canceled. Amounts already paid stay.
- **Existing approved budgets:** the arkapro-api `FilaFinanceiro` migration queues them, and they come in as open receivables.
- **Idempotent:** one title per budget (`UK_TITULO_EMPRESA_ORIGEM_CD_ORIGEM`). Resending the same version does nothing.

## Routes

| Route | Who calls it | What it does |
|---|---|---|
| `GET api/financial/module` | front (BFF) | Whether the module is on for the company (never blocked) |
| `GET api/financial/summary?year=&month=` | front | Dashboard: totals, cash flow for the month, upcoming due dates, accounts |
| `GET/POST/PUT/DELETE api/financial/accounts`, `categories`, `counterparties` | front | Records (DELETE = deactivate) |
| `GET/POST/PUT api/financial/titles`, `{id}/cancel`, `{id}/settle`, `{id}/installments/{iid}/due-date` | front | Receivables and payables |
| `GET/POST/PUT api/financial/movements`, `{id}/reverse` | front | Cash movements |
| `POST internal/budgets/sync` | arkapro-api (`X-Api-Key`) | Creates, updates or cancels a budget's title |
| `DELETE internal/businesses/{id}` | arkapro-api (`X-Api-Key`) | Deletes all of a company's financial data (company purge) |
| `GET /health`, `/health/details` | monitoring | Database, Redis, panel and app |

- **Every `api/financial` route:**
  - requires the Auth token (`sub`, `business_id`) and the `X-Operational-Unit-Id` header;
  - checks with arkapro-api (`internal/financial/...`, cached for 10 min) that the unit and the client belong to the company.
- **Error format:** `{type,title,status}`.

## Variables (`.env.financial`)

```env
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__arkapro_financial=Host=ep-patient-art-amjvwt3m.c-5.us-east-1.aws.neon.tech;Port=5432;Database=ARKAPRO_FINANCIAL;Username=neondb_owner;Password=npg_AXleEdIc8TU0;SSL Mode=Require;Trust Server Certificate=true
Database__MigrateOnStartup=true

# Tokens from the Auth service (same Issuer/Audience as the Auth service)
Auth__JwksUrl=http://arkapro-auth-api:8080/.well-known/jwks.json
Auth__Issuer=arkapro-auth
Auth__Audience=arkapro-app

# Module in the panel
Module__Key=module.financial
Module__AllowWithoutManager=false
Manager__BaseUrl=http://arkapro-manager-api:8080
# = Internal__ApiKey do .env.manager
Manager__ApiKey=8ead8144f6c5cc9a846d6bc88ffaedf20f8042de3ee43015976bc78a77021013

# arkapro-api, to validate units and clients (= Financial__InboundApiKey in .env.prod)
App__BaseUrl=http://arkapro-backend:8080
App__ApiKey=2c723dc3f263a31044765f4fa9a25acb3aaeb751cea52082428dbc7f048167b6

# Who can call the internal routes (= Financial__ApiKey in .env.prod)
Clients__0__Name=arkapro-api
Clients__0__ApiKey=c2664be094b0a3f94ab881195ed6c3d6e3616ac62cc67dbb2c6e3179e287ad49

Redis__ConnectionString=arkapro-redis:6379,password=e4fce860352f771bc3c03621403c7f9d0ab30345c4e8bd7ba23db9131fa642c6,abortConnect=false
Redis__KeyPrefix=arka:financial
```

**Additions to the other services:**

```env
# .env.prod (arkapro-api)
Financial__BaseUrl=http://arkapro-financial-api:8080
Financial__ApiKey=c2664be094b0a3f94ab881195ed6c3d6e3616ac62cc67dbb2c6e3179e287ad49
Financial__InboundApiKey=2c723dc3f263a31044765f4fa9a25acb3aaeb751cea52082428dbc7f048167b6

# .env.bff (ArkaPro.App.Bff)
Financial__BaseUrl=http://arkapro-financial-api:8080
```

With `Financial__BaseUrl` empty, the BFF does not create the `/api/financial` route, and arkapro-api keeps the budgets in its queue until the service exists.

## Deployment (already in `docker/vps/docker-compose.yml` and `publicar.sh`)

1. **Database:** create `ARKAPRO_FINANCIAL` on Neon. The service runs the `Inicial` migration on startup.
2. **Publish:** `./publicar.sh <version>` builds `guuhti/arkapro-financial-api`.
3. **VPS:**
   - create `.env.financial`;
   - add the lines above to `.env.prod` and `.env.bff`;
   - run `./atualizar.sh <version>`.
4. **Migrations on startup:**
   - **arkapro-api** `FilaFinanceiro`: creates the queue and queues the budgets already approved.
   - **manager-api** `TipoRecurso`: adds `RECURSO.TIPO` and the `module.financial` resource (off).
5. **Panel:** turn on **Financeiro** (resource of type Module) for the plan or the client. The menu item shows up in the app within 5 min, or right away after logging in again.

```bash
docker logs arkapro-financial-api --tail 50
curl -s http://arkapro-financial-api:8080/health/details   # from inside the internal network
```

## Local development

```bash
dotnet build ArkaPro.Financial.slnx
dotnet run --project ArkaPro.Financial.Api          # http://localhost:5180
dotnet ef migrations add <Name> -p ArkaPro.Financial.Infrastructure -s ArkaPro.Financial.Api -o Persistence/Migrations
```

`appsettings.Development.json` already has local keys that match arkapro-api, and `Module__AllowWithoutManager=true`, so the module is on when no panel is running.
