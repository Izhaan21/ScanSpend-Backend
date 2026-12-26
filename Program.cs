using Microsoft.EntityFrameworkCore;
using ExpenseTrackerAPI.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.OpenApi;

using ExpenseTrackerAPI.Controllers;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// ✅ Step 1: Register AppDbContext with MySQL
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// ✅ Step 2: Configure JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT Key is missing.");
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var principal = context.Principal;
            var stamp = principal?.FindFirstValue("pwd_ver");
            if (stamp is null || !int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            {
                context.Fail("Sign in again.");
                return;
            }
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var hash = await db.Users.AsNoTracking().Where(u => u.Id == id)
                .Select(u => u.PasswordHash).SingleOrDefaultAsync(context.HttpContext.RequestAborted);
            if (hash is null || stamp != SessionStamp.For(jwtKey, hash)) context.Fail("Sign in again.");
        }
    };
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
    };
});

// ✅ Step 3: Add Controllers support
builder.Services.AddControllers();
builder.Services.AddHttpClient("receipts", c => c.Timeout = TimeSpan.FromSeconds(45))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

// Match the Flutter web development server. Use --web-port=64220.
const string flutterWeb = "ScanSpendWeb";
builder.Services.AddCors(options => options.AddPolicy(flutterWeb, policy =>
    policy.WithOrigins("http://localhost:64220")
          .WithMethods("GET", "POST", "PUT", "DELETE")
          .WithHeaders("Content-Type", "Authorization")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<RecoveryWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<RecoveryWorker>());
builder.Services.AddHttpClient("recovery", client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

// ✅ Step 4: Configure Swagger Gen with JWT Security Definition
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Expense Tracker API",
        Version = "v1",
        Description = "A secure REST API for tracking expenses built with ASP.NET Core & MySQL."
    });

    // Define the Bearer Auth Scheme
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token."
    });

    // Apply Bearer Auth globally to all endpoints in Swagger
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var app = builder.Build();

// ✅ Register Global Exception Handling Middleware FIRST
app.UseMiddleware<ExpenseTrackerAPI.Middleware.ExceptionHandlingMiddleware>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Expense Tracker API v1");
    });
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseCors(flutterWeb);

// ✅ Step 5: Use Authentication before Authorization
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
