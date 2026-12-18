using System.Security.Cryptography;

namespace Scriptorium_Nova.Web.Common;

public static class WorldShareToken
{
    public static string Generate()
    {
        string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        return token.TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
