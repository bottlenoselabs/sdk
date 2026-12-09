using MyWebApp.Shared;

var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, SharedJsonContext.Default));

var webAppOrigin = builder.Configuration["WebAppOrigin"] ?? throw new InvalidOperationException("Set WebAppOrigin in appsettings.json.");
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(webAppOrigin).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();
app.MapGet("/api/greeting", () => new Greeting("Hello from MyWebApp.Api."));
app.Run();
