using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// A block remembers the engine configuration it was generated with. The column is nullable and nothing is filled in for the blocks that
/// already exist: they are found by the date they were generated, and say so. Purely additive, so a previous version still running during a
/// rolling deploy is not affected. Reverting drops the column.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261226110000_MesocycleEngineConfigId")]
public sealed class MesocycleEngineConfigId : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""ALTER TABLE training_mesocycles ADD COLUMN "EngineConfigId" integer NULL;""");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""ALTER TABLE training_mesocycles DROP COLUMN IF EXISTS "EngineConfigId";""");
}
