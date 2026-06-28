using LlmNUnitStudy.Api.Gateways.Notifications;
using LlmNUnitStudy.Api.Gateways.Orders;
using LlmNUnitStudy.Api.Gateways.Payments;
using LlmNUnitStudy.Api.Resilience;
using LlmNUnitStudy.Api.Services.CircuitBreaker;
using LlmNUnitStudy.Api.Services.FallbackTimeout;
using LlmNUnitStudy.Api.Services.Retry;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ICircuitBreakerStateHolder, CircuitBreakerStateHolder>();
builder.Services.AddResiliencePipelines();

builder.Services.AddScoped<IOrderGateway, DefaultOrderGateway>();
builder.Services.AddScoped<IPaymentGateway, DefaultPaymentGateway>();
builder.Services.AddScoped<INotificationGateway, DefaultNotificationGateway>();

builder.Services.AddScoped<IRetryService, RetryService>();
builder.Services.AddScoped<IFallbackTimeoutService, FallbackTimeoutService>();
builder.Services.AddScoped<ICircuitBreakerService, CircuitBreakerService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
