using ART.BE.BL.IdentityContext.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ART.BE.DL
{
    public class DbChecker
    {
        private readonly AppDbContext _context;
        private readonly ILogger<DbChecker> _logger;

        public DbChecker(
            AppDbContext context,
            ILogger<DbChecker> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task InitAsync()
        {
            try
            {
                _logger.LogInformation("Đang tiến hành migrating ...");
                await _context.Database.MigrateAsync();
                _logger.LogInformation("Migration hợp lệ!");
            }
            catch (Exception ex)
            {
                _logger.LogError("Migration thất bại: " + ex.Message);
                throw;
            }
        }
    }
}
