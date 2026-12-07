using System.Net;
using System.Net.Mail;
using System.Security.Authentication;
using gestaotcc.Application.Gateways;
using gestaotcc.Domain.Dtos.Email;
using gestaotcc.Domain.Errors;
using gestaotcc.Domain.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Scriban;

namespace gestaotcc.Infra.Gateways;

public class EmailGateway(IConfiguration configuration, ILogger<EmailGateway> logger) : IEmailGateway
{
    public async Task<ResultPattern<bool>> Send(SendEmailDTO emailDto)
    {

        try
        {
            var client = InitializeClient();

            var body = CreateTemplate(emailDto);
            emailDto.EmailBody = body;

            var message = CreateMessage(emailDto);

            await client.SendMailAsync(message).ConfigureAwait(false);
        }
        catch (SmtpException ex)
        {
            logger.LogError("Falha SMTP ao enviar e-mail. Tipo de exceção: {ExceptionType}.", ex.GetType().Name);
            return ResultPattern<bool>.FailureResult("Falha no envio do e-mail.", 500);
        }
        catch (AuthenticationException ex)
        {
            logger.LogError("Falha de autenticação SMTP ao enviar e-mail. Tipo de exceção: {ExceptionType}.", ex.GetType().Name);
            return ResultPattern<bool>.FailureResult("Falha no envio do e-mail.", 500);
        }
        catch (Exception ex)
        {
            logger.LogError("Falha inesperada ao enviar e-mail. Tipo de exceção: {ExceptionType}.", ex.GetType().Name);
            return ResultPattern<bool>.FailureResult("Falha no envio do e-mail.", 500);
        }

        return ResultPattern<bool>.SuccessResult();
    }

    private SmtpClient InitializeClient()
    {
        var mailSettings = configuration.GetSection("MailSettings");
        var host = mailSettings.GetValue<string>("Host");
        var port = mailSettings.GetValue<int>("Port");
        var username = mailSettings.GetValue<string>("UserName");
        var password = mailSettings.GetValue<string>("Password");
        
        var client = new SmtpClient(host, port);

        client.EnableSsl = port != 1025;
        //desativado por enquanto 
        //client.EnableSsl = true;
        //client.UseDefaultCredentials = false;
        //client.Credentials = new NetworkCredential(username, password);

        if (!string.IsNullOrEmpty(username) && !string.IsNullOrEmpty(password))
        {
            client.UseDefaultCredentials = false;
            client.Credentials = new NetworkCredential(username, password);
        }
        else
        {
            client.UseDefaultCredentials = true;
        }
        
        return client;
    }
    
    private MailMessage CreateMessage(SendEmailDTO data)
    {
        var mailSettings = configuration.GetSection("MailSettings");
        var emailId = mailSettings.GetValue<string>("EmailId");
        
        MailMessage mailMessage = new MailMessage();
        mailMessage.From = new MailAddress(emailId!);
        mailMessage.To.Add(data.Recipient);
        mailMessage.Subject = data.Subject;
        mailMessage.IsBodyHtml = true;
        mailMessage.Body = data.EmailBody;
        
        if (!string.IsNullOrWhiteSpace(data.CalendarIcsContent))
        {
            var htmlView = AlternateView.CreateAlternateViewFromString(data.EmailBody, new System.Net.Mime.ContentType("text/html; charset=UTF-8"));
            mailMessage.AlternateViews.Add(htmlView);

            var calendarContentType = new System.Net.Mime.ContentType("text/calendar; method=REQUEST; charset=UTF-8");
            calendarContentType.Parameters.Add("component", "VEVENT");
            var calendarView = AlternateView.CreateAlternateViewFromString(data.CalendarIcsContent, calendarContentType);
            calendarView.TransferEncoding = System.Net.Mime.TransferEncoding.SevenBit;
            mailMessage.AlternateViews.Add(calendarView);

            var icsBytes = System.Text.Encoding.UTF8.GetBytes(data.CalendarIcsContent);
            var attachment = new Attachment(new MemoryStream(icsBytes), "convite-defesa.ics", "text/calendar; method=REQUEST; name=\"convite-defesa.ics\"");
            mailMessage.Attachments.Add(attachment);
        }
        
        if (data.Attachments != null && data.Attachments.Any())
        {
            foreach (var attachment in data.Attachments)
            {
                mailMessage.Attachments.Add(new Attachment(new MemoryStream(attachment.FileBytes), attachment.FileName, attachment.ContentType));
            }
        }

        return mailMessage;
    }

    private string CreateTemplate(SendEmailDTO data)
    {
        if (data.TypeTemplate == "RAW")
        {
            return data.EmailBody;
        }

        var corsSettings = configuration.GetSection("CORS_SETTINGS");
        var urlfront = corsSettings.GetValue<string>("URL_FRONT");
        
        data.Variables["urlfront"] = urlfront ?? string.Empty;
        
        var emailBody = GetFileTemplate(data.TypeTemplate);
        var template = Template.Parse(emailBody);

        var directory = Directory.GetCurrentDirectory();

        return template.Render(data.Variables);
    }

    private string GetFileTemplate(string typeTemplate)
    {
        var directory = Directory.GetCurrentDirectory();
        var filePath = typeTemplate == "PROPOSAL-DECLINED"
            ? Path.Combine(directory, "Templates", "proposal-declined-template.html")
            : typeTemplate == "PROPOSAL-PARTICIPANT"
            ? Path.Combine(directory, "Templates", "proposal-participant-template.html")
            : typeTemplate == "CREATE-USER"
            ? Path.Combine(directory, "Templates", "create-user-template.html")
            : typeTemplate == "AUTO-REGISTER-USER" ? Path.Combine(directory, "Templates", "auto-register-user-template.html")
            : typeTemplate == "RESEND-INVITE-TCC" ? Path.Combine(directory, "Templates", "resend-invite-tcc-template.html")
            : typeTemplate == "ADD-USER-TCC" ? Path.Combine(directory, "Templates", "add-user-tcc-template.html")
            : typeTemplate == "INVITE-USER" ? Path.Combine(directory, "Templates", "invite-tcc-template.html")
            : typeTemplate == "LINK-BANKING-USER" ? Path.Combine(directory, "Templates", "link-banking-user-template.html")
            : typeTemplate == "SEND-PENDING-SIGNATURE" ? Path.Combine(directory, "Templates", "send-pending-signature-template.html")
            : typeTemplate == "SCHEDULE-TCC" ? Path.Combine(directory, "Templates", "schedule-tcc-template.html")
            : typeTemplate == "SCHEDULE-TCC-STUDENT" ? Path.Combine(directory, "Templates", "schedule-tcc-student-template.html")
            : typeTemplate == "SCHEDULE-TCC-ADVISOR" ? Path.Combine(directory, "Templates", "schedule-tcc-advisor-template.html")
            : typeTemplate == "SCHEDULE-TCC-PARTICIPANT" ? Path.Combine(directory, "Templates", "schedule-tcc-participant-template.html")
            : typeTemplate == "BANKING-INVITE" ? Path.Combine(directory, "Templates", "banking-invite-template.html")
            : typeTemplate == "BANKING-REMINDER" ? Path.Combine(directory, "Templates", "banking-reminder-template.html")
            : typeTemplate == "BANKING-INTERNAL-REMINDER" ? Path.Combine(directory, "Templates", "banking-internal-reminder-template.html")
            : typeTemplate == "BANKING-EVALUATION" ? Path.Combine(directory, "Templates", "banking-evaluation-template.html")
            : typeTemplate == "BANKING-INTERNAL-SCHEDULE" ? Path.Combine(directory, "Templates", "banking-internal-schedule-template.html")
            : typeTemplate == "BANKING-INTERNAL-EVALUATION" ? Path.Combine(directory, "Templates", "banking-internal-evaluation-template.html")
            : typeTemplate == "UPDATE-PASSWORD" ? Path.Combine(directory, "Templates", "update-password-template.html")
            : typeTemplate == "SCHEDULE-ALLOWED" ? Path.Combine(directory, "Templates", "schedule-allowed-template.html")
            : typeTemplate == "FINAL-SUBMISSION-NOTICE" ? Path.Combine(directory, "Templates", "final-submission-notice-template.html")
            : typeTemplate == "FORWARD-LIBRARY" ? Path.Combine(directory, "Templates", "forward-library-template.html")
            : typeTemplate == "TCC-COMPLETED" ? Path.Combine(directory, "Templates", "tcc-completed-template.html")
            : typeTemplate == "ADVISOR-CHANGE-COORDINATION" ? Path.Combine(directory, "Templates", "advisor-change-coordination-template.html")
            : typeTemplate == "ADVISOR-CHANGE-APPROVED" ? Path.Combine(directory, "Templates", "advisor-change-approved-template.html")
            : typeTemplate == "ADVISOR-CHANGE-REJECTED" ? Path.Combine(directory, "Templates", "advisor-change-rejected-template.html")
            : throw new ArgumentException($"Template type {typeTemplate} not found.");
        return File.ReadAllText(filePath);
    }
}
