namespace TeamTasks.Api.Domain;

public enum ErrorKind
{
    Invalid,
    Unauthenticated,
    Forbidden,
    NotFound,
    Conflict
}

/// <summary>
/// İsteğin bilinen bir nedenle reddedildiğini anlatır. HTTP kodunu bilmez;
/// koda çevirme işi <c>AppExceptionHandler</c>'dadır.
/// </summary>
public class AppException(ErrorKind kind, string code, string message) : Exception(message)
{
    public ErrorKind Kind { get; } = kind;

    /// <summary>İstemcinin metne bakmadan ayırt edebileceği sabit hata adı.</summary>
    public string Code { get; } = code;
}
