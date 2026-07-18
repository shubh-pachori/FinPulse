using System;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using StackExchange.Redis;
using MassTransit;
using FinPulse.Core.Interfaces;
using FinPulse.Infrastructure.Cache;
using FinPulse.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

// Configuration
var configuration = builder.Configuration;
var dbConnectionString = configuration.GetConnectionString("DefaultConnection") 
    ?? "Host=localhost;Database=finpulse;Username=postgres;Password=password";
var redisConnectionString = configuration.GetValue<string>("Redis:ConnectionString") ?? "localhost:6379";
var useSqs = configuration.GetValue<bool>("UseSqs", false);

// Add services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Swagger with JWT support
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "FinPulse API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// DB Context
builder.Services.AddDbContext<FinPulseDbContext>(options =>
    options.UseNpgsql(dbConnectionString));

// Redis ConnectionMultiplexer
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var options = ConfigurationOptions.Parse(redisConnectionString);
    options.AbortOnConnectFail = false; // Don't crash if Redis is starting up
    return ConnectionMultiplexer.Connect(options);
});

// Cache Service
builder.Services.AddSingleton<ICacheService, RedisCacheService>();

// MassTransit config
builder.Services.AddMassTransit(x =>
{
    if (useSqs)
    {
        x.UsingAmazonSqs((context, cfg) =>
        {
            cfg.Host("us-east-1", h =>
            {
                var sqsServiceUrl = configuration.GetValue<string>("AWS:SqsServiceUrl") ?? "http://localhost:4566";
                h.Config(new Amazon.SQS.AmazonSQSConfig { ServiceURL = sqsServiceUrl });
                h.Config(new Amazon.SimpleNotificationService.AmazonSimpleNotificationServiceConfig { ServiceURL = sqsServiceUrl });
                h.AccessKey(configuration.GetValue<string>("AWS:AccessKey") ?? "test");
                h.SecretKey(configuration.GetValue<string>("AWS:SecretKey") ?? "test");
            });
            cfg.ConfigureEndpoints(context);
        });
    }
    else
    {
        x.UsingInMemory((context, cfg) =>
        {
            cfg.ConfigureEndpoints(context);
        });
    }
});

// JWT Authentication
var secretKey = configuration.GetValue<string>("Jwt:Secret") ?? "FinPulseSuperSecretKey2026!ForTestingOnly";
var key = Encoding.ASCII.GetBytes(secretKey);
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = configuration.GetValue<string>("Jwt:Issuer") ?? "FinPulseApi",
        ValidateAudience = true,
        ValidAudience = configuration.GetValue<string>("Jwt:Audience") ?? "FinPulseClient",
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Initialize database schema
await DbInitializer.InitializeAsync(app.Services);

app.Run();
