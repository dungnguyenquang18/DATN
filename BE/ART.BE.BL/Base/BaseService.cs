using ART.BE.BL.SystemContext.Services;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.Base
{
    public abstract class BaseService
    {
        protected readonly ILogger _logger;
        

        protected BaseService(
            ILoggerFactory loggerFactory)
        {
            _logger = loggerFactory.CreateLogger(GetType());
        }
    }
}
