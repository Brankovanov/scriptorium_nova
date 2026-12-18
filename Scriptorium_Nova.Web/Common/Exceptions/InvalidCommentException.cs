namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class InvalidCommentException : DomainException
{
    public InvalidCommentException() : base("Please enter a comment within the allowed length.")
    {
    }
}
