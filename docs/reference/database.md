# Database: change what an app stores

Each app has its own database on the same PostgreSQL server. Set `ASPNETCORE_ENVIRONMENT=Development` first. Then, for the
login server:

    dotnet tool restore
    dotnet ef migrations add <Name> --project src/LoginServer --output-dir Data/Migrations

For another app's database, use its folder, such as `--project src/Recipes`.

Development applies migrations at startup; elsewhere, apply them when deploying.
