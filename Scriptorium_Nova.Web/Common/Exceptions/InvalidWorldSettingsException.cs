namespace Scriptorium_Nova.Web.Common.Exceptions;

public sealed class InvalidWorldSettingsException : DomainException
{
    public InvalidWorldSettingsException(string message) : base(message)
    {
    }
}
