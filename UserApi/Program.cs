using System.Text.Json;
using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "UserApi", Version = "v1" });
});

builder.Services.AddSingleton(_ =>
{
    var connectionString = builder.Configuration["QueueStorage:ConnectionString"] ?? "UseDevelopmentStorage=true";
    // Pin the API version to the newest one the local Azurite build supports; the SDK otherwise
    // negotiates a version Azurite rejects. Base64 matches the Functions queue trigger's default encoding.
    var options = new QueueClientOptions(QueueClientOptions.ServiceVersion.V2025_11_05)
    {
        MessageEncoding = QueueMessageEncoding.Base64
    };
    var client = new QueueClient(connectionString, "user-registered-queue", options);
    client.CreateIfNotExists();
    return client;
});

var users = new List<User>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "UserApi v1");
    });
}

app.UseHttpsRedirection();

app.MapPost("/api/users", async (RegisterUserRequest request, QueueClient queueClient) =>
{
    var name = request.Name?.Trim();
    var email = request.Email?.Trim();

    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(email))
    {
        return Results.BadRequest(new { error = "Name and Email are required" });
    }

    if (!email.Contains('@'))
    {
        return Results.BadRequest(new { error = "Invalid email format" });
    }

    var user = new User(Guid.NewGuid(), name, email, DateTimeOffset.UtcNow);
    users.Add(user);

    var message = new UserRegisteredMessage(user.Id, user.Name, user.Email);
    var messageJson = JsonSerializer.Serialize(message);
    await queueClient.SendMessageAsync(messageJson);

    return Results.Created($"/api/users/{user.Id}", user);
})
.WithName("RegisterUser")
.Produces<User>(StatusCodes.Status201Created)
.Produces(StatusCodes.Status400BadRequest);

app.Run();

record RegisterUserRequest(string? Name, string? Email);

record User(Guid Id, string Name, string Email, DateTimeOffset CreatedAt);

record UserRegisteredMessage(Guid UserId, string Name, string Email);
