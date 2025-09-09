using Microsoft.AspNetCore.Identity.UI.Services;
using System.Threading.Tasks;

namespace Auth.API.Services.Classes
{
    public class DummyEmailSender : IEmailSender
    {
        public Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            // Просто логируем, что письмо было бы отправлено
            // В реальном приложении здесь был бы код отправки email
            System.Console.WriteLine($"Email to {email}, subject: {subject}\n{htmlMessage}");
            return Task.CompletedTask;
        }
    }
}
