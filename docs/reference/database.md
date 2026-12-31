# Database: change what an app stores

Each app has its own database on the same PostgreSQL server. For another app, use its folder, such as
`--project src/Recipes`.

    dotnet tool restore
    dotnet ef migrations add <Name> --project src/LoginServer --output-dir Data/Migrations

Set `ASPNETCORE_ENVIRONMENT=Development` first. Development applies migrations at startup; elsewhere, apply them when
deploying.
