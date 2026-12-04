using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using PaymentApi.Api.Endpoints;
using PaymentApi.Application.Contracts;
using PaymentApi.Application.Options;
using PaymentApi.Application.Services;
using PaymentApi.Infrastructure.Gateways;
using PaymentApi.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.Configure<StripeOptions>(
    builder.Configuration.GetSection(StripeOptions.SectionName));

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IStripeGateway, StripeGateway>();
builder.Services.AddScoped<IPaymentService, PaymentService>();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.Migrate();
}

app.UseSwagger();
app.UseSwaggerUI();

app.MapPaymentEndpoints();
app.MapWebhookEndpoints();

app.Run();