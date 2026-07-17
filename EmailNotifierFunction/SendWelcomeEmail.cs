using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace EmailNotifierFunction;

public class SendWelcomeEmail
{
    private readonly ILogger<SendWelcomeEmail> _logger;

    public SendWelcomeEmail(ILogger<SendWelcomeEmail> logger)
    {
        _logger = logger;
    }

    [Function(nameof(SendWelcomeEmail))]
    public async Task Run([ServiceBusTrigger("send-registration-mail-queue", Connection = "ServiceBusConnection")] string message)
    {
        var registeredUser = JsonSerializer.Deserialize<UserRegisteredMessage>(message);
        if (registeredUser is null)
        {
            _logger.LogWarning("Received queue message that could not be deserialized: {Message}", message);
            return;
        }

        await Task.Delay(TimeSpan.FromSeconds(1));

        _logger.LogInformation(
            "Email sent to {Name} <{Email}> welcoming them (UserId: {UserId})",
            registeredUser.Name, registeredUser.Email, registeredUser.UserId);
    }
}

public record UserRegisteredMessage(Guid UserId, string Name, string Email);
