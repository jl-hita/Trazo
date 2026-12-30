using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Trazo.Infrastructure.Persistence;

#nullable disable

namespace Trazo.Infrastructure.Persistence.Migrations;

/// <summary>
/// The account's session version. One column with a default, so a previous version of the code ignores it and tokens issued
/// before it (version 0) keep working.
/// </summary>
[DbContext(typeof(TrazoDbContext))]
[Migration("20261230220000_SessionVersion")]
public sealed class SessionVersion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE users ADD COLUMN IF NOT EXISTS \"SessionVersion\" integer NOT NULL DEFAULT 0;");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE users DROP COLUMN IF EXISTS \"SessionVersion\";");
}
