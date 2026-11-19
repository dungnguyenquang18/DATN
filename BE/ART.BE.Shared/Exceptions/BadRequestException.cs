using ART.BE.Shared.Exceptions;

namespace ART.BE.Shared.Exceptions
{
    public class BadRequestException : CustomException
    {
        public BadRequestException(string userMsg, string devMsg) : base(userMsg, devMsg)
        {
        }
    }
}
