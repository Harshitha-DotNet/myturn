// Development with one command: SQL Server in Docker, the API, the Angular app, and a dashboard with logs and traces.
var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("sql-server")
    .WithImageTag("2025-latest") // the first version with a vector type
    .WithDataVolume("myturn-dev-sql")
    .AddDatabase("Sql", "MyTurn");

// Runs once, then stops: gets the model, creates the tables, adds the demo data.
var setup = builder.AddDotnetProject("setup", "../MyTurn.Api/MyTurn.Api.csproj")
    .WithReference(sql).WaitFor(sql)
    .WithArgs("setup");

var api = builder.AddDotnetProject("api", "../MyTurn.Api/MyTurn.Api.csproj")
    .WithReference(sql)
    .WaitForCompletion(setup);

builder.AddJavaScriptApp("web", "../../web", "start")
    .WithHttpEndpoint(targetPort: 4200, port: 4200, isProxied: false)
    .WaitFor(api);

builder.Build().Run();
