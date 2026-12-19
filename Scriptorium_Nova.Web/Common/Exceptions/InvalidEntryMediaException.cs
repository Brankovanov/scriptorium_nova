namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class InvalidEntryMediaException : DomainException
{
    public InvalidEntryMediaException(string message)
        : base(message)
    {
    }
}
