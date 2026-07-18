using System;
using System.Net.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using MassTransit;
using FinPulse.Core.Interfaces;
using FinPulse.Infrastructure.Cache;
using FinPulse.Infrastructure.Client;
using FinPulse.Infrastructure.Data;
using FinPulse.Infrastructure.Parser;
using FinPulse.Infrastructure.Sentiment;
using FinPulse.Worker.Consumers;
using FinPulse.Worker.Workers;

var builder = Host.CreateApplicationBuilder(args);

// Logger
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// Configuration
var configuration = builder.Configuration;
var dbConnectionString = configuration.GetConnectionString("DefaultConnection") 
    ?? "Host=localhost;Database=finpulse;Username=postgres;Password=password";
var redisConnectionString = configuration.GetValue<string>("Redis:ConnectionString") ?? "localhost:6379";
var useSqs = configuration.GetValue<bool>("UseSqs", false);

// DB Context
builder.Services.AddDbContext<FinPulseDbContext>(options =>
    options.UseNpgsql(dbConnectionString));

// Redis Connection
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var options = ConfigurationOptions.Parse(redisConnectionString);
    options.AbortOnConnectFail = false; // Prevents crash if Redis isn't up yet
    return ConnectionMultiplexer.Connect(options);
});

// Cache Service
builder.Services.AddSingleton<ICacheService, RedisCacheService>();

// HttpClient & API integrations
builder.Services.AddHttpClient();
builder.Services.AddSingleton<IAssetPriceClient, AssetPriceClient>();
builder.Services.AddSingleton<ISentimentAnalyzer, SentimentAnalyzer>();
builder.Services.AddSingleton<IRssParser, RssFeedParser>();

// MassTransit Config
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<PortfolioBalanceConsumer>();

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

// Background Services
builder.Services.AddHostedService<PriceIngestionWorker>();
builder.Services.AddHostedService<RssPollerWorker>();

var host = builder.Build();

// Run Database initialization helper
await DbInitializer.InitializeAsync(host.Services);

await host.RunAsync();
