using GuitarTeacher.Depot;

// Lot 21: the depot of the contributor sessions. Behind caddy (/contrib/*), itself behind HAProxy (TLS).
var builder = WebApplication.CreateBuilder(args);
var options = DepotOptions.FromEnvironment();
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = options.MaxUploadBytes);
var app = builder.Build();
DepotEndpoints.Map(app, options, TimeProvider.System);
app.Run();
