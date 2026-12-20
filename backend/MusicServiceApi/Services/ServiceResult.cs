using MusicServiceApi.Enums;

namespace MusicServiceApi.Services;

public record ServiceResult
{
    public bool IsSuccess { get; }
    public ErrorType? ErrorCode { get; }
    public string? ErrorMsg { get; }

    private protected ServiceResult(bool isSuccess, ErrorType? errCode, string? errorMsg)
    {
        IsSuccess = isSuccess;
        ErrorCode = errCode;
        ErrorMsg = errorMsg;
    }

    // Static Factory Methods - do tworzenia obiektu ServiceResult w prawidłowy sposób
    public static ServiceResult Success()
    {
        return new(true, null, null);
    }

    public static ServiceResult Failure(ErrorType errCode, string msg)
    {
        return new(false, errCode, msg);
    }
}

public record ServiceResult<T> : ServiceResult
{
    public T? Data { get; }

    private protected ServiceResult(bool isSuccess, T? data, ErrorType? errCode, string? errorMsg) : base(isSuccess, errCode, errorMsg)
    {
        Data = data;
    }

    // Static Factory Methods - do tworzenia obiektu ServiceResult w prawidłowy sposób
    public static ServiceResult<T> Success(T data)
    {
        return new(true, data, null, null); // dla typów generycznych wpisuje się defualt jako pustą wartość
    }

    public new static ServiceResult<T> Failure(ErrorType errCode, string msg)
    {
        return new(false, default, errCode, msg); // default <= 0 if int, null if str, false if bool, etc.
    }
}
