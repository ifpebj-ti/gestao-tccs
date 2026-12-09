using gestaotcc.WebApi.Logs;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace gestaotcc.Test.Integration;

public class SensitiveDataLogEnricherTests
{
    [Fact]
    public void Enricher_RedactsPersonalAndSecretStructuredProperties()
    {
        var sink = new CollectingSink();
        using var logger = new LoggerConfiguration()
            .Enrich.With<SensitiveDataLogEnricher>()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Information(
            "E-mail {UserEmail}, CPF {Cpf}, SIAPE {EmployeeSiape}, telefone {PhoneNumber}, " +
            "token {AccessToken}, nome {StudentName}, usuário {UserId} e documento {DocumentContent}",
            "aluna@example.test", "123.456.789-09", "1234567", "(81) 91234-5678", "secret-token",
            "Nome da Aluna", 42, "conteúdo confidencial do documento");

        var rendered = Assert.Single(sink.Events).RenderMessage();

        Assert.DoesNotContain("aluna@example.test", rendered);
        Assert.DoesNotContain("123.456.789-09", rendered);
        Assert.DoesNotContain("1234567", rendered);
        Assert.DoesNotContain("(81) 91234-5678", rendered);
        Assert.DoesNotContain("secret-token", rendered);
        Assert.DoesNotContain("Nome da Aluna", rendered);
        Assert.DoesNotContain("conteúdo confidencial", rendered);
        Assert.Equal(8, rendered.Split("[REDACTED]").Length - 1);
    }

    [Fact]
    public void Enricher_ScrubsPiiEmbeddedInOtherStringPropertiesAndNestedObjects()
    {
        var sink = new CollectingSink();
        using var logger = new LoggerConfiguration()
            .Enrich.With<SensitiveDataLogEnricher>()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Information("Payload {Payload}; nested {@Profile}",
            "contato aluno@example.test, CPF 12345678909, Bearer abc.def-123",
            new { Phone = "(81) 3333-4444", Registration = "20261234" });

        var rendered = Assert.Single(sink.Events).RenderMessage();

        Assert.DoesNotContain("aluno@example.test", rendered);
        Assert.DoesNotContain("12345678909", rendered);
        Assert.DoesNotContain("abc.def-123", rendered);
        Assert.DoesNotContain("(81) 3333-4444", rendered);
        Assert.DoesNotContain("20261234", rendered);
    }

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
