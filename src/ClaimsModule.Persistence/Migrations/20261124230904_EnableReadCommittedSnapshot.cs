using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClaimsModule.Persistence.Migrations
{
    /// <summary>
    /// Turns on READ_COMMITTED_SNAPSHOT, so reads don't block writes (decisions.md T6). Already on in Azure SQL;
    /// set explicitly for SQL Server.
    /// </summary>
    /// <remarks>
    /// Hand-written and kept in its own migration: ALTER DATABASE can't run inside a transaction, so if this step
    /// fails it can only leave this one-step migration unapplied, never InitialCreate half applied (decisions.md D23).
    /// </remarks>
    public partial class EnableReadCommittedSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF (SELECT [is_read_committed_snapshot_on] FROM sys.databases WHERE [name] = DB_NAME()) = 0
                    ALTER DATABASE CURRENT SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
                """,
                suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally left on: the app relies on it and it is Azure SQL's default (decisions.md D20).
        }
    }
}
