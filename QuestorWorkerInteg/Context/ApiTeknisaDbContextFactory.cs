using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using QuestorWorkerInteg.Context;
using System;
using System.IO;

namespace QuestorWorkerInteg.Context
{
    public class ApiTeknisaDbContextFactory : IDesignTimeDbContextFactory<ApiTeknisaDbContext>
    {
        public ApiTeknisaDbContext CreateDbContext(string[] args)
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json")
                .AddJsonFile("appsettings.Local.json", optional: true)
                .AddEnvironmentVariables()
                .Build();

            var connectionString = configuration.GetConnectionString("DefaultConnection");
            var optionsBuilder = new DbContextOptionsBuilder<ApiTeknisaDbContext>();
            optionsBuilder.UseMySql(
                connectionString,
                new MySqlServerVersion(new Version(8, 0, 36)));

            return new ApiTeknisaDbContext(optionsBuilder.Options);
        }
    }
}
