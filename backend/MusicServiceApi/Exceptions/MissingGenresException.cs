namespace MusicServiceApi.Exceptions;

public class MissingGenresException : Exception
{
    public MissingGenresException() { }

    public MissingGenresException(string message) : base(message) { }

    public MissingGenresException(string message, Exception inner) : base(message, inner) { }
}
