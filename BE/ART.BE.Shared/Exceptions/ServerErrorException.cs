using ART.BE.Shared.Exceptions;

namespace ART.BE.Shared.Exceptions
{
    public class ServerErrorException : CustomException
    {
        public ServerErrorException(string userMsg, string devMsg) : base(userMsg, devMsg) { }
    }
}
