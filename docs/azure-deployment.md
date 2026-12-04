# Deploying to Azure (free tier)

Architecture: **Azure App Service** (Linux, F1) hosts the API + SPA, **Azure SQL Database** (free offer) stores data, **GitHub Actions** deploys on every merge to `main`.

> Commands use the Azure CLI (`az login` first). Replace the `<...>` values. Names for the SQL server and web app must be globally unique. Flag names can change between CLI versions - check `az <command> --help` if one is rejected.

## 1. Create the resources

```bash
RG=rg-eventmgmt
LOC=centralindia

az group create -n $RG -l $LOC

# Azure SQL (server + free-tier database)
az sql server create -g $RG -n <sqlserver-name> -l $LOC -u sqladmin -p '<StrongPassword!123>'
az sql db create -g $RG -s <sqlserver-name> -n EventManagementDb --use-free-limit --free-limit-exhaustion-behavior AutoPause
az sql server firewall-rule create -g $RG -s <sqlserver-name> -n AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0

# App Service (free F1 plan, Linux, .NET 8)
az appservice plan create -g $RG -n plan-eventmgmt --sku F1 --is-linux
az webapp create -g $RG -p plan-eventmgmt -n <webapp-name> --runtime "DOTNETCORE:8.0"
```

If your subscription does not offer the free SQL database, use the cheapest Basic/Serverless tier instead and delete it after the evaluation.

## 2. Configure the app (no secrets in source control)

```bash
az webapp config appsettings set -g $RG -n <webapp-name> --settings \
  ASPNETCORE_ENVIRONMENT=Production \
  "ConnectionStrings__DefaultConnection=Server=tcp:<sqlserver-name>.database.windows.net,1433;Database=EventManagementDb;User ID=sqladmin;Password=<StrongPassword!123>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;" \
  "Jwt__Key=<random 48+ character string>" \
  "Seed__AdminEmail=<your admin email>" \
  "Seed__AdminPassword=<strong admin password>" \
  Seed__DemoData=true \
  Swagger__Enabled=true
```

* `Seed__DemoData=true` creates the demo organiser/participant and sample events (turn it off for real use).
* Optional: `APPLICATIONINSIGHTS_CONNECTION_STRING` for Application Insights.
* Better: store the connection string and JWT key in **Key Vault** and reference them as App Settings (`@Microsoft.KeyVault(SecretUri=...)`) with the web app's managed identity.
* In the portal: **App Service > Monitoring > Health check** -> path `/health`.

## 3. Commit the EF Core migration (once)

```bash
dotnet tool restore
dotnet ef migrations add InitialCreate -p src/EventManagement.Infrastructure -s src/EventManagement.Api -o Persistence/Migrations
git add . && git commit -m "feat(data): initial EF Core migration"
```

The app applies pending migrations on startup, so the first deployment creates the schema in Azure SQL.

## 4. Connect GitHub Actions

1. Download the publish profile: portal -> your web app -> **Get publish profile** (or `az webapp deployment list-publishing-profiles -g $RG -n <webapp-name> --xml`).
2. GitHub repo -> **Settings > Secrets and variables > Actions**
   * **Secret** `AZURE_WEBAPP_PUBLISH_PROFILE` = the full XML.
   * **Variable** `AZURE_WEBAPP_NAME` = `<webapp-name>`.
3. (Optional) **Settings > Environments > production**: add required reviewers for deployment protection.
4. Merge to `main` -> *Deploy to Azure* runs build, tests, and deploys. The URL appears on the environment: `https://<webapp-name>.azurewebsites.net`.

## 5. Verify

* `https://<webapp-name>.azurewebsites.net/health` -> `Healthy`
* Sign in with the admin account you configured.
* Take screenshots for the submission: resource group, App Service, SQL database, a green Actions run, the live site.

## Staging slots (optional, "good to have")

Slots need a Standard (S1) plan or higher - the free F1 plan has none. With S1: `az webapp deployment slot create -g $RG -n <webapp-name> --slot staging`, deploy to the slot from the workflow, then `az webapp deployment slot swap`.

## Notes

* F1 apps sleep after inactivity and have CPU quotas - the first request can be slow. Perfectly fine for a demo.
* Pick **one** deployment path and document it (this repo uses GitHub Actions + publish profile).
