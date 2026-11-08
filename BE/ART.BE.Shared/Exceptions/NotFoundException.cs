using ART.BE.Shared.Exceptions;

namespace ART.BE.Shared.Exceptions
{
    public class NotFoundException : CustomException
    {
        public NotFoundException(string userMsg, string devMsg) : base(userMsg, devMsg) { }
    }
}
