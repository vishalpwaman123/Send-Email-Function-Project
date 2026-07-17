using System.Text.Json;
using Azure.Messaging.ServiceBus;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "UserApi", Version = "v1" });
});

// Register one client + one sender for the queue (both are thread-safe singletons)
builder.Services.AddSingleton(_ => new ServiceBusClient(
    builder.Configuration["ServiceBus:ConnectionString"]
));

builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<ServiceBusClient>().CreateSender("send-registration-mail-queue")
);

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

app.MapPost(
        "/api/users",
        async (
            RegisterUserRequest request,
            ServiceBusSender sender
        ) =>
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
            await sender.SendMessageAsync(new ServiceBusMessage(messageJson));

            return Results.Created($"/api/users/{user.Id}", user);
        }
    )
    .WithName("RegisterUser")
    .Produces<User>(StatusCodes.Status201Created)
    .Produces(StatusCodes.Status400BadRequest);

app.Run();

record RegisterUserRequest(string? Name, string? Email);

record User(Guid Id, string Name, string Email, DateTimeOffset CreatedAt);

record UserRegisteredMessage(Guid UserId, string Name, string Email);
