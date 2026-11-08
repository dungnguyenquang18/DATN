using DotNetEnv;
using ART.BE.Shared.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ART.BE.DL
{
    public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext(string[] args)
        {
            Env.TraversePath().Load();
            var optionBuilder = new DbContextOptionsBuilder<AppDbContext>();
            optionBuilder.UseNpgsql(EnvUtil.Get(EnvNames.BASE_POSTGRES_CONNECTION_STRING));
            return new AppDbContext(optionBuilder.Options);
        }
    }
}