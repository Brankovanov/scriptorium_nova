namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class WorldConcurrencyException : DomainException
{
    public WorldConcurrencyException() : base("This world changed while your request was being processed. Reload the page and try again.")
    {
    }
}
