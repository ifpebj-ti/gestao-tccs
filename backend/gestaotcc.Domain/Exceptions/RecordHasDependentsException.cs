namespace gestaotcc.Domain.Exceptions;

public sealed class RecordHasDependentsException(string message, Exception? innerException = null)
    : Exception(message, innerException);
