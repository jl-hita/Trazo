using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// Where the sealed values of a contribution set or a priority model were read from and how they were checked (a JSON text outside the
/// hash of the content). Purely additive and nullable: nothing existing is touched, and a previous version of the code ignores the column.
/// There is no way back by design: dropping the column would delete the provenance of sealed content, so a reversal is done by deploying
/// the previous code, which leaves the column unused.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261226120000_EngineConfigProvenance")]
public sealed class EngineConfigProvenance : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE engine_contribution_sets ADD COLUMN "ProvenanceJson" text NULL;
            ALTER TABLE engine_priority_models ADD COLUMN "ProvenanceJson" text NULL;
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Intentionally empty: see the summary. The column stays; the previous code does not read it.
    }
}
