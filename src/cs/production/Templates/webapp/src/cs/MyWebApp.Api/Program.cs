using MyWebApp.Contracts;

// The slim builder, minimal APIs and source-generated JSON are what work with NativeAOT (used for Release)
var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ContractsJsonContext.Default));

// The web app is served from another address, so the browser needs permission to call this API from there
var webAppOrigin = builder.Configuration["WebAppOrigin"] ?? throw new InvalidOperationException("Set WebAppOrigin in appsettings.json.");
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(webAppOrigin).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();
app.MapGet("/api/greeting", () => new Greeting("Hello from MyWebApp.Api."));
app.Run();
