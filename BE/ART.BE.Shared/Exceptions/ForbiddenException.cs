namespace ART.BE.Shared.Exceptions
{
    public class ForbiddenException : CustomException
    {
        public ForbiddenException(string userMsg, string devMsg) : base(userMsg, devMsg) { }
    }
}
