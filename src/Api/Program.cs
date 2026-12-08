using Api.Contracts;
using Api.Endpoints;
using Api.Infrastructure;
using Core.Abstractions;
using Core.Services;
using Core.Storage;
using FluentValidation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();                       // формат помилок RFC 9457
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Singleton: один спільний набір даних на весь застосунок; InMemoryBookStore потокобезпечний (lock).
builder.Services.AddSingleton<IBookStore>(_ => new InMemoryBookStore());
builder.Services.AddSingleton<LendingService>(sp => new LendingService(sp.GetRequiredService<IBookStore>()));
builder.Services.AddSingleton<IValidator<SaveBookRequest>, SaveBookRequestValidator>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference();    // /scalar/v1
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapBooks();

app.Run();

public partial class Program { }   // для WebApplicationFactory<Program>
