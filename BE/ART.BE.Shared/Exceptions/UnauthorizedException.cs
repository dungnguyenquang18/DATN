using ART.BE.Shared.Exceptions;

namespace ART.BE.Shared.Exceptions
{
    public class UnauthorizedException : CustomException
    {
        public UnauthorizedException(string userMsg, string devMsg) : base(userMsg, devMsg) { }
    }
}
