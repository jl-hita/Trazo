using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// Whether the break of somebody who comes back to training was long (three months or more). It changes how light the preparation of an
/// experienced lifter is. Purely additive: one NOT NULL column with a constant default, which PostgreSQL adds without rewriting the table.
/// Every plan that exists keeps false, which is what it was generated with (the preparation of those plans is already stored in its sessions).
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261218100000_PreparationLongBreak")]
public sealed class PreparationLongBreak : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE training_plans ADD COLUMN IF NOT EXISTS "LongBreak" boolean NOT NULL DEFAULT FALSE;
        """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE training_plans DROP COLUMN IF EXISTS "LongBreak";
        """);
    }
}
