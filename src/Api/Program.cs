using Api.Data;
using Api.DTOs;
using Api.Middleware;
using Api.Validators;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();

// Configure Database - Build connection string from environment variables or appsettings.json
var postgresHost = Environment.GetEnvironmentVariable("POSTGRES_HOST");
var postgresPort = Environment.GetEnvironmentVariable("POSTGRES_PORT") ?? "5432";
var postgresDb = Environment.GetEnvironmentVariable("POSTGRES_DB");
var postgresUser = Environment.GetEnvironmentVariable("POSTGRES_USER");
var postgresPassword = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD");

string connectionString;
if (!string.IsNullOrEmpty(postgresHost) && !string.IsNullOrEmpty(postgresDb) && 
    !string.IsNullOrEmpty(postgresUser) && !string.IsNullOrEmpty(postgresPassword))
{
    // Use environment variables (Docker)
    connectionString = $"Host={postgresHost};Port={postgresPort};Database={postgresDb};Username={postgresUser};Password={postgresPassword}";
}
else
{
    // Fallback to appsettings.json (local development)
    connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Host=localhost;Port=5432;Database=supportdesk;Username=postgres;Password=postgres";
}

builder.Services.AddDbContext<SupportDeskDbContext>(options =>
    options.UseNpgsql(connectionString));

// Configure FluentValidation
builder.Services.AddScoped<IValidator<CreateTicketRequest>, CreateTicketRequestValidator>();
builder.Services.AddScoped<IValidator<UpdateTicketStatusRequest>, UpdateTicketStatusRequestValidator>();
builder.Services.AddScoped<IValidator<AgentTurnRequest>, AgentTurnRequestValidator>();

// Configure HttpClient for Agent service calls
builder.Services.AddHttpClient();

// Configure Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "AI Support Desk API",
        Version = "v1",
        Description = "ASP.NET Core API for AI-powered support ticket system"
    });

    // Add API Key authentication to Swagger
    c.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "API Key authentication using X-Api-Key header",
        Name = "X-Api-Key",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "ApiKeyScheme"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Configure Health Checks
builder.Services.AddHealthChecks();

// Configure CORS (allow all for PoC)
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// Run database migrations automatically
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<SupportDeskDbContext>();
        var logger = services.GetRequiredService<ILogger<Program>>();
        
        logger.LogInformation("Running database migrations...");
        context.Database.Migrate();
        logger.LogInformation("Database migrations completed successfully");
        
        // Seed demo data if database is empty
        if (!context.Users.Any())
        {
            logger.LogInformation("Seeding demo user...");
            context.Users.Add(new Api.Entities.User
            {
                Id = Guid.Parse("550e8400-e29b-41d4-a716-446655440001"),
                Name = "Demo User",
                Email = "demo@example.com",
                Role = "User",
                CreatedAt = DateTime.UtcNow
            });
            context.SaveChanges();
            logger.LogInformation("Demo user seeded successfully");
        }
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while migrating the database");
        throw;
    }
}

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "AI Support Desk API v1");
        c.RoutePrefix = string.Empty; // Serve Swagger UI at root
    });
}

app.UseCors();

// Add API Key authentication middleware
app.UseMiddleware<ApiKeyAuthenticationMiddleware>();

app.UseAuthorization();

app.MapControllers();

// Map health check endpoint
app.MapHealthChecks("/health");

app.Run();
