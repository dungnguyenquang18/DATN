namespace ART.BE.Shared.Exceptions
{
    public class MvcViewException : CustomException
    {
        public string? RedirectTo { get; set; }

        public MvcViewException(string userMsg, string devMsg, string? redirectTo) : base(userMsg, devMsg)
        {
            RedirectTo = redirectTo;
        }
    }
}
