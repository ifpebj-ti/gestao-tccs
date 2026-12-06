namespace gestaotcc.WebApi.InputModel;

public record DownloadDocumentHtmlInputModel(long TccId, long DocumentId, string? StudentId,
    string? HtmlContent = null, string[]? Fields = null,
    string? ScheduleDate = null, string? ScheduleTime = null, string? ScheduleLocation = null);
