using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable
namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// The preview of a frequency proposal outgrew its 4000 characters and registering a workout failed. It and the reason become
/// text, which in PostgreSQL rewrites no row; a previous version still running during a rolling deploy writes them as before.
/// Going down, what no longer fits is cut: a long preview reads as "no preview".
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261215100000_FrequencyProposalTextColumns")]
public sealed class FrequencyProposalTextColumns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE frequency_proposals ALTER COLUMN "Reason" TYPE text, ALTER COLUMN "PreviewJson" TYPE text;
    """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        UPDATE frequency_proposals SET "PreviewJson" = 'null' WHERE length("PreviewJson") > 4000;
        ALTER TABLE frequency_proposals
            ALTER COLUMN "Reason" TYPE character varying(900) USING left("Reason", 900),
            ALTER COLUMN "PreviewJson" TYPE character varying(4000);
    """);
}
