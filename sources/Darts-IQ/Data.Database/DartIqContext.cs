using Microsoft.EntityFrameworkCore;

namespace Data.Database
{
    public class DartIqContext: DbContext
    {
        public DartIqContext(DbContextOptions<DartIqContext> dbContextOptions): base(dbContextOptions)
        {
            
        }
    }
}
