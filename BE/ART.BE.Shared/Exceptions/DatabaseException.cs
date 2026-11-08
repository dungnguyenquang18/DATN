using ART.BE.Shared.Exceptions;

namespace ART.BE.Shared.Exceptions
{
    public class DatabaseException : CustomException
    {
        public DatabaseException(string userMsg, string devMsg) : base(userMsg, devMsg) { }
    }
}
