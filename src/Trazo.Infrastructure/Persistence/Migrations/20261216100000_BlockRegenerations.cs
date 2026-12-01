using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// Where the trace of a partly regenerated block is kept. A new nullable column: no row is rewritten and a previous version still
/// running during a rolling deploy ignores it.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261216100000_BlockRegenerations")]
public sealed class BlockRegenerations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE training_mesocycles ADD COLUMN "RegenerationsJson" text NULL;
    """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE training_mesocycles DROP COLUMN "RegenerationsJson";
    """);
}
