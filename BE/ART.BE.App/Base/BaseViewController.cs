using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Base
{
    public abstract class BaseViewController : Controller
    {
        protected readonly ILogger _logger;

        public BaseViewController(ILoggerFactory loggerFactory)
        {
            _logger = loggerFactory.CreateLogger(GetType());
        }
    }
}
