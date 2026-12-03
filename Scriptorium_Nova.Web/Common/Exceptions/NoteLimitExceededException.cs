namespace Scriptorium_Nova.Web.Common.Exceptions;

public class NoteLimitExceededException : DomainException
{
    public NoteLimitExceededException(int maximum)
        : base($"An entry can have at most {maximum} notes.")
    {
    }
}
