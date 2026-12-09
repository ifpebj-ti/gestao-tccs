using System.Text.Json;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;
using gestaotcc.WebApi.Logs;

namespace gestaotcc.Test.Logs;

public class SimpleJsonLogFormatterTests
{
    [Fact]
    public void Format_IncludesMessageAndConfiguredProperties()
    {
        var logEvent = CreateLogEvent(
            new LogEventProperty("Application", new ScalarValue("Gradus Flow")),
            new LogEventProperty("env", new ScalarValue("test")));
        using var output = new StringWriter();

        new SimpleJsonLogFormatter().Format(logEvent, output);

        using var json = JsonDocument.Parse(output.ToString());
        var root = json.RootElement;
        Assert.Equal("Information", root.GetProperty("Level").GetString());
        Assert.Equal("Sistema iniciado", root.GetProperty("Message").GetString());
        Assert.Equal("Gradus Flow", root.GetProperty("Application").GetString());
        Assert.Equal("test", root.GetProperty("Environment").GetString());
        Assert.True(DateTimeOffset.TryParse(root.GetProperty("Timestamp").GetString(), out _));
    }

    [Fact]
    public void Format_UsesNullForPropertiesThatAreNotPresent()
    {
        var logEvent = CreateLogEvent();
        using var output = new StringWriter();

        new SimpleJsonLogFormatter().Format(logEvent, output);

        using var json = JsonDocument.Parse(output.ToString());
        var root = json.RootElement;
        Assert.Equal(JsonValueKind.Null, root.GetProperty("Application").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("Environment").ValueKind);
    }

    private static LogEvent CreateLogEvent(params LogEventProperty[] properties)
    {
        var messageTemplate = new MessageTemplateParser().Parse("Sistema iniciado");
        return new LogEvent(
            new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero),
            LogEventLevel.Information,
            exception: null,
            messageTemplate,
            properties);
    }
}
