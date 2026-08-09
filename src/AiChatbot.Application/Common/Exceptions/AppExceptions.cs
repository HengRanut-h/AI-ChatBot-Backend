namespace AiChatbot.Application.Common.Exceptions;

public class NotFoundException(string message) : Exception(message);
public class ConflictException(string message) : Exception(message);
public class ForbiddenException(string message) : Exception(message);
public class UnauthorizedException(string message) : Exception(message);
public class FileUploadException(string message) : Exception(message);
public class ModelNotAvailableException(string message) : Exception(message);
public class ModelGenerationException(string message, Exception? inner = null) : Exception(message, inner);
public class TrainingException(string message, Exception? inner = null) : Exception(message, inner);
public class DocumentProcessingException(string message, Exception? inner = null) : Exception(message, inner);
